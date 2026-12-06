using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MudPlay.Game.Map;
using MudPlay.Game.Quests;
using MudPlay.Game.Quests.Runner;
using Xunit;
using static MudPlay.Tests.QuestRunWorld;

namespace MudPlay.Tests;

// The ways a quest run finds for itself on the real walker, quest graph and item indexes
// (QuestRunWorld): which of several lines to one flag value is this character's, where
// an item no line of the quest hands over comes from, and how a walk with no way as
// things stand is given one.
public sealed class QuestRunnerWaysTests : IDisposable
{
    private readonly QuestRunWorld _w = new();

    public void Dispose() => _w.Dispose();

    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(2);

    private const string ToTheBishop = "hand over 1 golden chalice: ask bishop return (1/20)";
    private const string ToTheThief = "hand over 1 golden chalice: ask greasy thief return (1/21)";

    // ----- Several lines to one value ------------------------------------------------

    // Four lines set the chalice's flag to 2: two NPCs, each with a line for a character
    // without the flag and one for it at 1. The lines of one NPC are one way; the two
    // NPCs hand over different things, so which is the player's to say.
    [Fact]
    public async Task TwoHandInsWithDifferentRewards_AreThePlayersToPick_AndTheRunTakesThePickedOne()
    {
        _w.Carry("golden chalice");

        QuestRunPreview preview = await _w.Runner.PreviewAsync(ChaliceFlag, 0);

        Assert.True(preview.CanStart, preview.CannotStartReason);
        QuestRunChoice choice = Assert.Single(preview.Choices);
        Assert.Equal(2, choice.Value);
        Assert.Null(choice.Picked);
        Assert.Equal(new[] { ToTheBishop + ": gives white gloves", ToTheThief + ": gives black potion" },
            choice.Options.Select(o => o.Label).Order());
        Assert.Equal("the step to 2 can be done 2 ways that hand over different things: pick one before Start, or the run pauses there and asks",
            Assert.Single(preview.Unsupported));

        await _w.Runner.StartAsync(ChaliceFlag, 0);
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.StartsWith("the step to 2 can be done 2 ways that hand over different things, and which is yours to say", _w.Status.Reason);
        Assert.Null(_w.Walker.Destination);
        Assert.Empty(_w.Sent);
        _w.Runner.Stop();

        string thief = choice.Options.Single(o => o.Label.StartsWith(ToTheThief, StringComparison.Ordinal)).Key;
        QuestRunPreview picked = _w.Runner.PreviewAt(ChaliceFlag, 0, 0, new Dictionary<int, string> { [2] = thief });
        Assert.Empty(picked.Unsupported);
        Assert.Equal(new[] { ToTheThief }, picked.NextActions);

        await _w.Runner.StartAsync(ChaliceFlag, 0, choices: new Dictionary<int, string> { [2] = thief });
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(Den, _w.Walker.Destination);
    }

    // `evilaligned 40` fails for a character under 40 evil points and the game goes on to
    // the next line: the thief's lines are no way of theirs, and nothing is left to pick.
    [Fact]
    public async Task ALineTheCharactersAlignmentShuts_IsNoWayOfTheirs()
    {
        _w.Carry("golden chalice");
        _w.EvilPoints = (-100, -100);

        QuestRunPreview preview = await _w.Runner.PreviewAsync(ChaliceFlag, 0);

        Assert.Empty(preview.Choices);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[] { ToTheBishop }, preview.NextActions);
    }

    // The Bishop's own lines ask nothing of alignment, but the Chapel's door is shut to a
    // character past Seedy: with no way there, the thief's is the one way left, and the
    // run takes it unasked.
    [Fact]
    public async Task AWayBehindAnExitShutToTheCharacter_IsLeftOut_AndTheRunGoesTheOtherWay()
    {
        _w.Carry("golden chalice");
        _w.EvilPoints = (100, 100);
        _w.Filter.PartyAlignmentsProvider = () => new int?[] { MudPlay.Game.Calculators.AlignmentBands.ValueOf("Criminal") };

        QuestRunPreview preview = await _w.Runner.PreviewAsync(ChaliceFlag, 0);

        Assert.Empty(preview.Choices);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[] { "the step to 2 is done the one way this character has a way to; not " + ToTheBishop, ToTheThief },
            preview.NextActions);

        await _w.Runner.StartAsync(ChaliceFlag, 0);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(Den, _w.Walker.Destination);
    }

    // The journal's alignment tag is for a flag every line to which asks the same
    // alignment: only the thief's lines do here, so the quest is anyone's.
    [Fact]
    public void AFlagOnlySomeOfWhoseLinesAskAnAlignment_IsNotAnAlignmentsQuest()
    {
        CrawledQuest chalice = QuestCrawler.Crawl(_w.Cache, null).Single(q => q.Flag == ChaliceFlag);

        Assert.Null(chalice.RequiredAlignment);
    }

    // `touch ruby` runs at anything up to 2 and lands on 3; `move ruby` runs at 0 and
    // lands on 1. Of the lines open at the flag's value the run takes the one that
    // lands furthest.
    [Fact]
    public async Task OfTheStepsOpenAtTheFlagsValue_TheOneThatLandsFurthestIsTaken()
    {
        QuestRunPreview fromNothing = await _w.Runner.PreviewAsync(RubyFlag, 0);
        Assert.Empty(fromNothing.Unsupported);
        Assert.Equal(new[] { "touch ruby (1/1)" }, fromNothing.NextActions);

        Assert.Equal(new[] { "touch ruby (1/1)" }, _w.Runner.PreviewAt(RubyFlag, 0, 1).NextActions);

        _w.Respond["touch ruby"] = () => _w.ServerFlags[RubyFlag] = 3;
        await _w.Runner.StartAsync(RubyFlag, 0);
        Assert.Equal(new[] { "touch ruby" }, _w.Sent);
        _w.Wait(Settle);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // ----- Where an item comes from ------------------------------------------------------

    // ----- A walk with no way as things stand ------------------------------------------

    // The client knows the character's alignment only once a `who` has listed them. A run
    // that needs it asks, and plans by the answer; with no answer it goes on without,
    // after a moment.
    [Fact]
    public async Task WithTheAlignmentNotKnown_TheRunAsksWhoIsOn_AndPlansByTheAnswer()
    {
        using QuestRunWorld answered = new(asksAlignment: true);
        answered.Carry("golden chalice");
        answered.Respond["who"] = () => answered.EvilPoints = (-100, -100);

        QuestRunPreview preview = await answered.Runner.PreviewAsync(ChaliceFlag, 0);

        Assert.Equal(new[] { "who" }, answered.Sent);
        Assert.Empty(preview.Choices);              // the thief's `evilaligned 40` shuts his lines
        Assert.Equal(new[] { ToTheBishop }, preview.NextActions);

        using QuestRunWorld silent = new(asksAlignment: true);
        silent.Carry("golden chalice");
        Task<QuestRunPreview> waiting = silent.Runner.PreviewAsync(ChaliceFlag, 0);
        Assert.False(waiting.IsCompleted);
        silent.Wait(TimeSpan.FromSeconds(3));
        QuestRunPreview without = await waiting;
        Assert.Equal(new[] { "who" }, silent.Sent);
        Assert.Equal(2, Assert.Single(without.Choices).Options.Count);
    }

    // The walker ends a walk to a boss room marked "stop before entering" one room short,
    // and a run's walk keeps the player's rule: the run pauses there for the player to go
    // in, and fights nothing. The lair is one room from the Square, so the walk ends
    // where the character stands, with no step taken.
    [Fact]
    public async Task AKillInABossRoomMarkedStopBefore_PausesShortOfIt_ForThePlayerToGoIn()
    {
        _w.StopBeforeRooms.Add(Lair);
        _w.Present.Add(RatKing);

        await _w.Runner.StartAsync(RatFlag, 0);

        Assert.Null(_w.Walker.Destination);
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.EndsWith("go in yourself, then Resume", _w.Status.Reason);
        Assert.NotEqual(Lair, _w.Tracker.State.CurrentRoom?.Key);
        Assert.Empty(_w.Engaged);
    }

    // The plan names such a room before Start, on a line of its own, so that Start can
    // ask whether this run goes in. Agreed, the run's walk to its own step's room ends
    // inside it and the fight begins. Kept short, a Phoenix Feather run on a scratch realm
    // paused a room from Leo the Quick and again a room from the necromancer (2026-12-04).
    [Fact]
    public async Task AKillInABossRoomMarkedStopBefore_IsNamedBeforeStart_AndWalkedIntoWhenAgreed()
    {
        _w.StopBeforeRooms.Add(Lair);
        _w.Present.Add(RatKing);

        QuestRunPreview preview = await _w.Runner.PreviewAsync(RatFlag, 0);
        Assert.Equal(new[] { "rat king (1/5)" }, preview.BossRooms);
        Assert.Equal("walk into rat king's room at 1/5, which is marked stop before entering: Start asks whether the run "
            + "goes in or pauses a room short of it", preview.NextActions[0]);
        using QuestRunWorld unmarked = new();
        Assert.Empty((await unmarked.Runner.PreviewAsync(RatFlag, 0)).BossRooms);

        await _w.Runner.StartAsync(RatFlag, 0, bossRoomsAgreed: true);
        Assert.Equal(Lair, _w.Walker.Destination);
        _w.WalkThere();

        Assert.Equal(Lair, _w.Tracker.State.CurrentRoom?.Key);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Single(_w.Engaged);
    }

    // Walking in is agreed for the rooms the plan shown at Start named, and no others: a
    // walk to any other room keeps the player's rule (user, 2026-12-04: "if yes, walk in,
    // if no pause outside the boss room").
    [Fact]
    public async Task WalkingIntoBossRooms_IsAgreedOnlyForTheRoomsNamedAtStart()
    {
        _w.Present.Add(RatKing);
        await _w.Runner.StartAsync(RatFlag, 0, bossRoomsAgreed: true);

        Assert.Equal(Lair, _w.Walker.Destination);
        Assert.Equal(new[] { (Lair, false) }, _w.WalkEnters);

        using QuestRunWorld named = new();
        named.StopBeforeRooms.Add(Lair);
        named.Present.Add(RatKing);
        await named.Runner.StartAsync(RatFlag, 0, bossRoomsAgreed: true);
        Assert.Equal(new[] { (Lair, true) }, named.WalkEnters);
    }

    // The mist pearl comes from the bog mist's death at flag value 1, and the bog mist
    // stands nowhere until `stir mire` brings it: the run goes to the Mire, says the
    // words once and fights what comes.
    [Fact]
    public async Task AKillForAnItemWhoseMonsterARoomCommandBrings_SendsItsWords_ThenFights()
    {
        _w.ServerFlags[MistFlag] = 1;
        QuestRunPreview preview = await _w.Runner.PreviewAsync(MistFlag, 0);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[]
        {
            "kill bog mist for mist pearl (1/33, brought by `stir mire`)",
            "hand over 1 mist pearl: offer pearl (1/1)",
        }, preview.NextActions);

        _w.Respond["stir mire"] = () => _w.Present.Add(BogMist);
        await _w.Runner.StartAsync(MistFlag, 0);
        Assert.Equal(Mire, _w.Walker.Destination);
        _w.WalkThere();
        // Nobody there: the pack is read first (the pearl isn't in it), then the words.
        Assert.Equal(1, _w.InventoryRefreshes);
        Assert.Empty(_w.Sent);
        _w.Carry();
        Assert.Equal(new[] { "stir mire" }, _w.Sent);
        Assert.Equal(new[] { "bog mist" }, _w.Engaged);
    }

    // Words that bring nothing are not said again: the pause names them.
    [Fact]
    public async Task WordsThatBringNoMonster_PauseTheRun_WithoutASecondSend()
    {
        _w.ServerFlags[MistFlag] = 1;
        await _w.Runner.StartAsync(MistFlag, 0);
        _w.WalkThere();
        _w.Carry();
        // The wait for it to show runs out, and a fresh pack still shows no pearl.
        for (int i = 0; i < 40 && _w.InventoryRefreshes == 1; i++) _w.Wait(Settle);
        _w.Carry();

        Assert.Equal(new[] { "stir mire" }, _w.Sent);
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("`stir mire` didn't bring it", _w.Status.Reason);
        Assert.Empty(_w.Engaged);
    }

    // `take salt` hands the salt over and casts a spell whose script sends the character
    // to the Pantry, which no exit leads into: the preview lays the next walk from there
    // instead of calling the Pantry out of reach.
    [Fact]
    public async Task AHandOverThatCarriesTheCharacter_StartsTheNextWalkWhereItLands()
    {
        _w.ServerFlags[PantryFlag] = 1;
        QuestRunPreview preview = await _w.Runner.PreviewAsync(PantryFlag, 0);

        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[]
        {
            "get pantry salt: take salt (1/5), which carries the character to 1/34",
            "hand over 1 pantry salt: salt stew (1/34)",
        }, preview.NextActions);
    }


    // ----- Farms on a loop through lairs ---------------------------------------------------

    // An item only monsters drop, whose droppers lair in two rooms or more, is farmed on a
    // loop the run lays out through the lairs a walk reaches (user, 2026-12-03), each the
    // nearest left to the one before; its droppers are the farm's prey. Its arrival ends
    // the farm, and the run walks on to the step.
    [Fact]
    public async Task AnItemMonstersDropInSeveralLairs_IsFarmedOnALoopThroughThem_UntilItIsCarried()
    {
        _w.Respond["show key"] = () => _w.ServerFlags[KeyFlag] = 1;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(KeyFlag, 0);
        Assert.True(preview.CanStart, preview.CannotStartReason);
        Assert.Equal(new[]
        {
            "farm black serpent key on a loop through 3 lair(s) of its droppers",
            "hand over 1 black serpent key: show key (1/1)",
        }, preview.NextActions);

        await _w.Runner.StartAsync(KeyFlag, 0);
        // The Inner Cloister lies behind the door the key opens: no walk reaches it.
        QuestRunHunt hunt = Assert.Single(_w.Hunts);
        Assert.Null(hunt.Loop);
        IReadOnlyList<RoomKey> circuit = Assert.IsAssignableFrom<IReadOnlyList<RoomKey>>(hunt.Circuit);
        Assert.Equal(new[] { MonkCells, MonkYard, BellTower }.ToHashSet(), circuit.ToHashSet());
        Assert.Equal(3, circuit.Count);
        Assert.Equal(new[] { DarkMonk }, hunt.Monsters);
        Assert.Equal(QuestRunPhase.Gathering, _w.Status.Phase);
        Assert.True(_w.Runner.Hunts(SerpentKey));
        Assert.Equal(1, _w.Runner.KeepCountFor(SerpentKey));
        Assert.Null(_w.Walker.Destination);

        _w.Land(BellTower);
        _w.Carry("black serpent key");            // dropped, and picked up after the kill

        Assert.Single(_w.HuntsStopped);
        Assert.False(_w.Runner.Hunts(SerpentKey));
        Assert.Equal(Square, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Settle);

        Assert.Equal(new[] { "show key" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // The loop stopping by itself (the player's Stop, a walk it can't make) is no drop:
    // the run pauses, and the farm is over.
    [Fact]
    public async Task TheFarmsLoopStoppingBeforeTheDrop_PausesTheRun()
    {
        await _w.Runner.StartAsync(KeyFlag, 0);
        Assert.Single(_w.Hunts);

        _w.Runner.OnHuntEnded("the loop was stopped");

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("the farm on a loop through 3 lair(s) of its droppers stopped before black serpent key dropped (the loop was stopped)", _w.Status.Reason);
        Assert.Single(_w.HuntsStopped);
        _w.AssertNothingMoreHappens();
    }

    // Stopping the run ends its farm; a refused farm pauses with the engine's reason.
    [Fact]
    public async Task StoppingTheRun_EndsItsHunt_AndARefusedHuntPauses()
    {
        await _w.Runner.StartAsync(KeyFlag, 0);
        _w.Runner.Stop();
        Assert.Equal(new[] { "stopped by the player" }, _w.HuntsStopped);

        _w.HuntRefusal = "a loop is already running";
        await _w.Runner.StartAsync(KeyFlag, 0);
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("couldn't start farming black serpent key on a loop through 3 lair(s) of its droppers: a loop is already running", _w.Status.Reason);
    }

    // A door on the way wants a key only monsters drop: the run farms it before it walks,
    // a copy for each member of the party it leads (user, 2026-12-03), then walks through.
    [Fact]
    public async Task AGateKeyOnlyMonstersDrop_IsFarmedBeforeTheWalk_ACopyForEachMember()
    {
        _w.Party = 2;
        _w.Respond["read ledger"] = () => _w.ServerFlags[LedgerFlag] = 1;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(LedgerFlag, 0);
        Assert.True(preview.CanStart, preview.CannotStartReason);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[]
        {
            "farm 2 black serpent key on a loop through 3 lair(s) of its droppers for the way to 1/10 (read ledger (1/10))",
            "read ledger (1/10)",
        }, preview.NextActions);

        await _w.Runner.StartAsync(LedgerFlag, 0);
        QuestRunHunt hunt = Assert.Single(_w.Hunts);
        Assert.Equal((SerpentKey, 2), (hunt.Item, hunt.Count));
        Assert.Null(_w.Walker.Destination);

        _w.Land(BellTower);
        _w.Carry("black serpent key");                  // one of two
        Assert.Empty(_w.HuntsStopped);
        _w.Carry("2 black serpent key");

        Assert.Single(_w.HuntsStopped);
        Assert.Equal(Study, _w.Walker.Destination);
        // On the walk's fetch order, which has the party counted and the spare handed over.
        Assert.Equal(new[] { (SerpentKey, 2) }, _w.WalkFetches);
        _w.WalkThere();
        _w.Wait(Settle);
        Assert.Equal(new[] { "read ledger" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // The library has a loop named for the item that passes where its droppers turn up:
    // the run farms on it (user, 2026-12-03: "it should of looped the elder grove killing
    // dark druids until a ring dropped"), the copies the hand-in takes.
    [Fact]
    public async Task AnItemWithALoopNamedForIt_IsFarmedOnThatLoop()
    {
        _w.Loops["Sewer Rat Tail Loop"] = new[] { Dock, Sewer };
        _w.Loops["Rat Loop"] = new[] { Dock, Sewer };          // not named for the item

        QuestRunPreview preview = await _w.Runner.PreviewAsync(TailsFlag, 0);
        Assert.Equal("farm 3 rat tail on the loop 'Sewer Rat Tail Loop'", preview.NextActions[0]);

        await _w.Runner.StartAsync(TailsFlag, 0);
        QuestRunHunt hunt = Assert.Single(_w.Hunts);
        Assert.Equal(("Sewer Rat Tail Loop", RatTail, 3), (hunt.Loop, hunt.Item, hunt.Count));
        Assert.Equal(3, _w.Runner.KeepCountFor(RatTail));
    }

    // Auto-Lair wants two lairs or more: an item whose droppers lair in one room, with no
    // loop for it, is left to the walk's own path-item engines (the drop router asks the
    // player before it hunts).
    [Fact]
    public async Task AnItemWhoseDroppersLairInOneRoom_IsLeftToTheWalksFetch()
    {
        _w.Land(Hall);

        await _w.Runner.StartAsync(TailsFlag, 0);

        Assert.Empty(_w.Hunts);
        Assert.Equal(new[] { (RatTail, 3) }, _w.WalkFetches);
        Assert.Equal(Square, _w.Walker.Destination);
    }

    // An item something gives for certain (a shop slot that always restocks, a free
    // hand-over, a summon) is the walk's to get on its way, never farmed.
    [Fact]
    public async Task AnItemWithACertainSource_IsFetchedOnTheWalk_NotFarmed()
    {
        _w.Shops[SerpentKey] = new() { (RingShop, "Ring Shop", 50) };
        _w.Land(Hall);

        await _w.Runner.StartAsync(KeyFlag, 0);

        Assert.Empty(_w.Hunts);
        Assert.Equal(new[] { (SerpentKey, 1) }, _w.WalkFetches);
        Assert.Equal(Square, _w.Walker.Destination);
    }

    // ----- Kill counts ---------------------------------------------------------------------

    // A counting quest's kill steps whose monster turns up in more rooms than the loop holds
    // are one farm, run until a read shows the flag at the end of the kills (user,
    // 2026-12-03: "it should make a 30ish room loop, to hit the 30 closest rooms of where
    // they could spawn"). With lairs it is a lap through them, as a daily's hunt (user,
    // 2026-12-04): the wolf roams five rooms and lairs in two, the Den and the Run beyond
    // the Ring Shop. The loop's size is 3 here.
    [Fact]
    public async Task KillStepsWhoseMonsterRoams_AreFarmedOnALapThroughItsLairs_UntilTheFlagIsThere()
    {
        _w.Runner.KillLoopRooms = 3;
        _w.ServerFlags[BountyFlag] = 1;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(BountyFlag, 0);
        Assert.True(preview.CanStart, preview.CannotStartReason);
        Assert.Equal("kill grey wolf until flag 931 is 4 (3 kill(s)), on a loop through 2 of the 2 lairs they spawn in",
            preview.NextActions[0]);
        Assert.Equal("cash bounty (1/1)", preview.NextActions[^1]);

        await _w.Runner.StartAsync(BountyFlag, 0);
        QuestRunHunt hunt = Assert.Single(_w.Hunts);
        Assert.Equal(new[] { WolfDen, WolfRun }, hunt.Circuit);
        Assert.True(hunt.ThroughLairs);
        Assert.Equal(4, hunt.UntilStage);                // the adder's kill after them is no wolf's
        Assert.Equal(new[] { GreyWolf }, hunt.Monsters);
        Assert.Null(_w.Walker.Destination);              // the loop engine walks

        _w.ServerFlags[BountyFlag] = 3;                  // a party member's kills, unseen
        _w.Wait(_w.Runner.KillFarmReadInterval);
        Assert.Empty(_w.HuntsStopped);
        Assert.Equal("931 = 3", _w.Status.Progress);

        _w.ServerFlags[BountyFlag] = 4;
        _w.Kill(GreyWolf);
        _w.Wait(Settle);
        Assert.Single(_w.HuntsStopped);
        Assert.Equal(ReedBed, _w.Walker.Destination);    // on to the adder, a lair of its own
    }

    // A monster in no more rooms than the loop holds is walked to and waited for, as a
    // boss is; and a loop stopped by anyone but the run pauses it.
    [Fact]
    public async Task AKillLoopStoppedByAnyoneElse_PausesTheRun()
    {
        _w.Runner.KillLoopRooms = 3;
        _w.LairsKnown = false;
        _w.ServerFlags[BountyFlag] = 1;
        await _w.Runner.StartAsync(BountyFlag, 0);

        _w.Runner.OnHuntEnded("stopped by the user");

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.StartsWith("the farm on a loop through the 3 nearest rooms they turn up in stopped before the kills were done", _w.Status.Reason);

        using QuestRunWorld few = new();
        few.ServerFlags[BountyFlag] = 1;
        await few.Runner.StartAsync(BountyFlag, 0);
        Assert.Empty(few.Hunts);                         // five rooms: no loop at 30
        Assert.NotNull(few.Walker.Destination);
    }

    // A monster with no lair is farmed on a loop through the nearest of the rooms it turns
    // up in, as before lairs were looked for.
    [Fact]
    public async Task KillStepsWhoseMonsterHasNoLair_AreFarmedOnALoopThroughTheNearestRooms()
    {
        _w.Runner.KillLoopRooms = 3;
        _w.LairsKnown = false;
        _w.ServerFlags[BountyFlag] = 1;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(BountyFlag, 0);
        Assert.Equal("kill grey wolf until flag 931 is 4 (3 kill(s)), on a loop through the 3 nearest of the 7 rooms they turn up in",
            preview.NextActions[0]);

        await _w.Runner.StartAsync(BountyFlag, 0);
        QuestRunHunt hunt = Assert.Single(_w.Hunts);
        Assert.Equal(3, hunt.Circuit!.Count);
        Assert.False(hunt.ThroughLairs);
    }

    // Kills faster than a read come back: one read is out at a time, and the kills seen
    // meanwhile are read for once it is in, never a read sent for each.
    [Fact]
    public async Task KillsWhileAReadIsOut_AreReadForOnce_AfterIt()
    {
        _w.Runner.KillLoopRooms = 3;
        _w.ServerFlags[BountyFlag] = 1;
        await _w.Runner.StartAsync(BountyFlag, 0);
        _w.HoldReads = true;

        _w.Kill(GreyWolf);
        _w.Wait(Settle);
        Assert.Equal(1, _w.HeldReads);
        _w.Kill(GreyWolf);
        _w.Kill(GreyWolf);
        _w.Wait(Settle);
        Assert.Equal(1, _w.HeldReads);                   // no read sent for each

        _w.ServerFlags[BountyFlag] = 3;
        await _w.ReleaseRead();
        Assert.Equal("931 = 3", _w.Status.Progress);
        _w.Wait(Settle);
        Assert.Equal(1, _w.HeldReads);                   // the kills seen meanwhile, read for
    }

    // ----- A maze of random teleports ------------------------------------------------------

    private const string LeaveTheGame = "leave the game and come back in (exit, then enter again; or disconnect and reconnect), "
        + "which puts the character at the maze's exit. Then Resume";

    private void ServerPlaysTheRiddle()
    {
        _w.Present.Add(Hermit);
        _w.Respond["ask hermit riddle"] = () => _w.ServerFlags[RiddleFlag] = 1;
        _w.Respond["carve answer"] = () => _w.ServerFlags[RiddleFlag] = 2;
    }

    // The hermit's cell is inside a maze no walk is planned into or out of. The plan shown
    // at Start says both: the maze solver takes the character in, the run leaves the game
    // and enters it again to get out, and what follows is laid out from the maze's mouth
    // rather than called unreachable.
    [Fact]
    public async Task ARoomInsideAMaze_IsPlannedThroughItsMouth_AndTheWayOutIsNamedBeforeStart()
    {
        ServerPlaysTheRiddle();

        QuestRunPreview preview = await _w.Runner.PreviewAsync(RiddleFlag, 0);

        Assert.True(preview.CanStart, preview.CannotStartReason);
        Assert.Equal(new[]
        {
            "through the maze from 1/45 to 1/48 (ask hermit riddle (1/48)): the client's maze solver finds the way",
            "ask hermit riddle (1/48)",
            "leave the game and enter it again at 1/48 (the game's exit, then the client's own entry): no walk leads out of this maze, and the game "
                + "puts a character who leaves it there at the maze's exit; what follows is laid out from the maze's mouth at 1/45",
            "carve answer (1/1)",
        }, preview.NextActions);
        Assert.Empty(preview.Unsupported);
    }

    // The run walks to the maze's mouth itself, hands the way in to the walker's maze
    // solver, and acts where the solve ends. With the next step outside the maze it sends
    // the game's exit, with the client's entry at the menu armed, and goes on from the
    // room the game puts the character in.
    [Fact]
    public async Task ARoomInsideAMaze_IsReachedByTheMazeSolver_AndLeftByLeavingTheGameAndEnteringAgain()
    {
        ServerPlaysTheRiddle();

        await _w.Runner.StartAsync(RiddleFlag, 0);
        Assert.Equal(Ward, _w.Walker.Destination);
        _w.WalkThere();                                   // at the mouth

        Assert.Equal(new[] { PaddedCell }, _w.MazeSolves);
        Assert.Null(_w.Walker.Destination);               // the walker is idle for the solve
        Assert.Equal("walking to 1/48", _w.Status.Action);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Empty(_w.Sent);

        _w.SolveMaze();
        Assert.Equal(new[] { "ask hermit riddle" }, _w.Sent);
        _w.Wait(Settle);                                  // 0 → 1: the answer is carved in the Square

        Assert.Equal(1, _w.Leaves);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal("leaving the game to get out of the maze, then entering it again", _w.Status.Action);
        _w.Wait(_w.Runner.PollInterval);                  // still on its way out
        Assert.Null(_w.Walker.Destination);

        _w.Land(Ward);                                    // the game put it at the maze's exit
        _w.Wait(_w.Runner.PollInterval);

        Assert.Equal(Square, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Settle);

        Assert.Equal(new[] { "ask hermit riddle", "carve answer" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Equal(1, _w.Leaves);
        Assert.Empty(_w.MazeSolvesStopped);
    }

    // The exit is only asked for, and the entry that follows can fail. With the character
    // still in the maze when the window is up, the run pauses and says how to do it by
    // hand.
    [Fact]
    public async Task ALeaveThatDoesntBringTheCharacterOut_PausesTheRun_SayingHowToDoItByHand()
    {
        ServerPlaysTheRiddle();
        _w.ServerFlags[RiddleFlag] = 1;
        _w.Land(PaddedCell);
        await _w.Runner.StartAsync(RiddleFlag, 0);
        Assert.Equal(1, _w.Leaves);

        _w.Wait(_w.Runner.LeaveGameWindow);
        _w.Wait(_w.Runner.PollInterval);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("the character didn't leave the game and come back out of the maze in 45 s (the room read is 1/48): "
            + LeaveTheGame, _w.Status.Reason);
        Assert.Equal(1, _w.Leaves);
        _w.AssertNothingMoreHappens();
    }

    private const string ExitCalledOff = "Your meditation has been interrupted - you may not exit now!";

    // A hit in a fight calls the exit's wait off, and the game says so. The run sends the
    // exit again, once the fight is over; called off a third time it pauses and says how
    // to do it by hand.
    [Fact]
    public async Task AnExitTheGameCallsOff_IsSentAgainOnceTheFightIsOver_AndGivenUpAfterThree()
    {
        ServerPlaysTheRiddle();
        _w.ServerFlags[RiddleFlag] = 1;
        _w.Land(PaddedCell);
        await _w.Runner.StartAsync(RiddleFlag, 0);
        Assert.Equal(1, _w.Leaves);

        _w.SurvivalBusy = "in combat";
        _w.Line(ExitCalledOff);
        _w.Wait(_w.Runner.PollInterval);
        Assert.Equal(1, _w.Leaves);                       // not while the fight lasts
        Assert.Equal(QuestRunState.Running, _w.Status.State);

        _w.SurvivalBusy = null;
        _w.Wait(_w.Runner.PollInterval);
        Assert.Equal(2, _w.Leaves);

        _w.Line(ExitCalledOff);
        Assert.Equal(3, _w.Leaves);
        _w.Line(ExitCalledOff);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("no walk leads out of this maze (1/48) to 1/1 for \"carve answer\", and the game called the exit off 3 times "
            + "(a hit in a fight does): " + LeaveTheGame, _w.Status.Reason);
        Assert.Equal(3, _w.Leaves);
        _w.AssertNothingMoreHappens();
    }

    // Leading a party, the run sends each member `@relog` before it leaves the game
    // itself, and back in at the maze's exit it waits for the party to be whole again
    // (user, 2026-12-04: "send the relog command to each member of the party, then relog
    // ourselves"). The plan says so before Start.
    [Fact]
    public async Task LeadingAParty_TheRunRelogsTheParty_ThenItself_AndWaitsForItToRegroup()
    {
        ServerPlaysTheRiddle();
        _w.ServerFlags[RiddleFlag] = 1;
        _w.Land(PaddedCell);
        _w.Party = 3;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(RiddleFlag, 0);
        Assert.Contains(preview.NextActions, a => a.Contains("sending each party member `@relog` first", StringComparison.Ordinal));

        await _w.Runner.StartAsync(RiddleFlag, 0);
        Assert.Equal((1, 1), (_w.PartyRelogs, _w.Leaves));

        _w.Party = 1;                                     // the members left the game too
        _w.Land(Ward);
        _w.Wait(_w.Runner.PollInterval);
        Assert.Equal("waiting for the party to come back together outside the maze", _w.Status.Action);
        Assert.Null(_w.Walker.Destination);

        _w.Party = 3;                                     // back in, and invited again
        _w.Wait(_w.Runner.PollInterval);

        Assert.Equal(Square, _w.Walker.Destination);
        Assert.Equal((1, 1), (_w.PartyRelogs, _w.Leaves));
    }

    // Members that don't come back hold the run once the window is up.
    [Fact]
    public async Task APartyThatDoesntRegroup_PausesTheRun()
    {
        ServerPlaysTheRiddle();
        _w.ServerFlags[RiddleFlag] = 1;
        _w.Land(PaddedCell);
        _w.Party = 2;
        await _w.Runner.StartAsync(RiddleFlag, 0);

        _w.Party = 1;
        _w.Land(Ward);
        _w.Wait(_w.Runner.PollInterval);
        _w.Wait(_w.Runner.RegroupWindow);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("out of the maze, but 0 of the 1 party member(s) sent `@relog` are back in the party after 3 minutes: "
            + "gather them, then Resume", _w.Status.Reason);
    }

    // A follower never takes the party out: the plan says so before Start, the run pauses
    // in the maze and sends nothing, and Resume walks on once the character is out.
    [Fact]
    public async Task AFollower_LeavesTheWayOutOfAMazeToItsLeader()
    {
        ServerPlaysTheRiddle();
        _w.ServerFlags[RiddleFlag] = 1;
        _w.Land(PaddedCell);
        _w.Following = true;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(RiddleFlag, 0);
        Assert.Contains("no walk leads out of the maze at 1/48: the run pauses there, since this character follows a leader, "
            + "and getting the party out of the maze is the leader's", preview.Unsupported);
        Assert.DoesNotContain(preview.NextActions, a => a.StartsWith("leave the game", StringComparison.Ordinal));

        await _w.Runner.StartAsync(RiddleFlag, 0);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("no walk leads out of this maze (1/48) to 1/1 for \"carve answer\": this character follows a leader, "
            + "and getting the party out of the maze is the leader's", _w.Status.Reason);
        Assert.Equal((0, 0), (_w.Leaves, _w.PartyRelogs));

        _w.Land(Ward);
        _w.Runner.Resume();
        Assert.Equal(Square, _w.Walker.Destination);
    }

    // A maze the plan shown at Start had no way out of (the character got into it some
    // other way): the run asks before it leaves the game, and Resume is the agreement.
    [Fact]
    public async Task AWayOutThePlanAtStartDidntName_IsAskedFor_AndResumeAgrees()
    {
        await _w.Runner.StartAsync(RingFlag, 0);
        _w.Runner.Pause();
        _w.Land(PaddedCell);
        _w.Runner.Resume();

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("no walk leads out of this maze (1/48) to 1/2 for \"ask annora quest\": the game's way out is to leave the game "
            + "and come back in, which puts the character at the maze's exit. Resume to let this run do that (it exits, then enters "
            + "the game again, and sends each party member `@relog` first), or do it yourself, then Resume", _w.Status.Reason);
        Assert.Equal(0, _w.Leaves);

        _w.Runner.Resume();
        Assert.Equal(1, _w.Leaves);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
    }

    // Stop ends the run's walk while the maze solver has it, as it ends any walk of the
    // run's: the walker is idle for a solve, so stopping it alone would leave the solver
    // moving the character.
    [Fact]
    public async Task Stop_DuringTheMazeSolve_StopsTheSolveToo()
    {
        ServerPlaysTheRiddle();
        await _w.Runner.StartAsync(RiddleFlag, 0);
        _w.WalkThere();
        Assert.Single(_w.MazeSolves);

        _w.Runner.Stop();

        Assert.Equal(QuestRunState.Stopped, _w.Status.State);
        Assert.Equal("quest run: stopped by the player", Assert.Single(_w.MazeSolvesStopped));
        _w.AssertNothingMoreHappens();
    }

    // A solve stopped where it stands (the toolbar's Stop, Reset States) ends with no
    // word through the walker: the run pauses rather than stand "walking" for good, and
    // Resume takes the way in up again.
    [Fact]
    public async Task AMazeSolveStoppedWithoutAWord_PausesTheRun_AndResumeTakesItUpAgain()
    {
        ServerPlaysTheRiddle();
        await _w.Runner.StartAsync(RiddleFlag, 0);
        _w.WalkThere();

        _w.StopMazeSolve("user stop from toolbar");
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        _w.Wait(Settle);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("the walk to 1/48 was stopped at 1/45: Resume to take it up again", _w.Status.Reason);
        _w.AssertNothingMoreHappens();

        _w.Runner.Resume();
        Assert.Equal(new[] { PaddedCell, PaddedCell }, _w.MazeSolves);
    }

    // A solve the solver gives up says so through the walker, and the run pauses with
    // its reason.
    [Fact]
    public async Task AMazeSolveTheSolverGivesUp_PausesWithItsReason()
    {
        ServerPlaysTheRiddle();
        await _w.Runner.StartAsync(RiddleFlag, 0);
        _w.WalkThere();

        _w.FailMaze("exceeded 80 reshuffle attempts");

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("couldn't reach 1/48 (maze solve: exceeded 80 reshuffle attempts)", _w.Status.Reason);
        Assert.Empty(_w.Sent);
    }

    // With the maze solver switched off in Settings nothing takes a walk into the maze:
    // the plan says so before Start, and the run pauses before it walks anywhere.
    [Fact]
    public async Task WithTheMazeSolverSwitchedOff_ThePlanSaysSo_AndTheRunPausesBeforeAnyWalk()
    {
        ServerPlaysTheRiddle();
        _w.MazeSolverOn = false;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(RiddleFlag, 0);
        Assert.Contains("the way to 1/48 (ask hermit riddle (1/48)) is through a maze of random teleports, and the client's maze solver "
            + "is switched off (Settings → Other → \"Enable the asylum (random-teleport maze) solver\"): switch it on before Start, "
            + "or the run pauses there for you to go in yourself", preview.Unsupported);

        await _w.Runner.StartAsync(RiddleFlag, 0);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("the way to 1/48 for \"ask hermit riddle\" is through a maze of random teleports, and the client's maze solver "
            + "is switched off (Settings → Other → \"Enable the asylum (random-teleport maze) solver\"): switch it on and Resume, "
            + "or go in yourself, then Resume", _w.Status.Reason);
        Assert.Null(_w.Walker.Destination);
        Assert.Empty(_w.MazeSolves);
    }

    // ----- A step whose line takes time and rolls ---------------------------------------

    // The tome's line holds itself back ten seconds before it rolls and moves the flag,
    // and the game keeps the character's next command waiting as long: the flag is read
    // only once that has passed. A roll that missed is no refusal: the step is sent again.
    [Fact]
    public async Task AStepWhoseLineTakesTimeAndRolls_IsReadAfterItsDelay_AndSentAgainOnAMiss()
    {
        _w.ServerFlags[ScrollFlag] = 1;
        int tries = 0;
        _w.Respond["study tome"] = () =>
        {
            if (++tries == 3) _w.ServerFlags[ScrollFlag] = 2;      // two misses, then the roll passes
        };

        await _w.Runner.StartAsync(ScrollFlag, 0);
        Assert.Equal(new[] { "study tome" }, _w.Sent);

        _w.Wait(Settle);                                  // the settle alone is too soon
        Assert.Equal(new[] { "study tome" }, _w.Sent);
        Assert.Equal(QuestRunState.Running, _w.Status.State);

        _w.Wait(TimeSpan.FromSeconds(10));                // a miss: sent again
        Assert.Equal(new[] { "study tome", "study tome" }, _w.Sent);
        _w.Wait(Settle + TimeSpan.FromSeconds(10));       // a second miss: a certain step would have paused here
        Assert.Equal(3, _w.Sent.Count);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        _w.Wait(Settle + TimeSpan.FromSeconds(10));

        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Equal(3, _w.Sent.Count);
    }

    // A character barely above the roll's difficulty can take a quarter of an hour of tries
    // (user, 2026-12-06): a rolled step is sent until it passes, with no count of tries.
    [Fact]
    public async Task ARolledStep_IsSentUntilItPasses_HoweverManyMissesThatTakes()
    {
        _w.ServerFlags[ScrollFlag] = 1;
        int tries = 0;
        _w.Respond["study tome"] = () =>
        {
            if (++tries == 60) _w.ServerFlags[ScrollFlag] = 2;
        };

        await _w.Runner.StartAsync(ScrollFlag, 0);
        for (int i = 0; i < 60; i++) _w.Wait(Settle + TimeSpan.FromSeconds(10));

        Assert.Equal(60, _w.Sent.Count);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // `testskill intellect 30` passes only when intellect is at least the roll plus 30, so
    // an intellect under 30 never passes: the run pauses rather than sending it for ever.
    [Fact]
    public async Task ARolledStep_TheCharactersSkillCantPass_Pauses()
    {
        _w.ServerFlags[ScrollFlag] = 1;
        _w.Skills["intellect"] = 25;

        await _w.Runner.StartAsync(ScrollFlag, 0);

        Assert.Empty(_w.Sent);
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.EndsWith("rolls your intellect against 30 and yours is 25: it can't pass until it is at least 30", _w.Status.Reason);
    }

    // A party run (user, 2026-12-06): the leader passing a rolled step at once mustn't walk
    // the party on with a member still short of it. The members are asked for the flag, and
    // the step is said to the party again until each has it.
    [Fact]
    public async Task APartyRun_SaysARolledStepAgain_UntilEveryMemberHasPassedIt()
    {
        _w.ServerFlags[ScrollFlag] = 1;
        _w.Party = 3;
        _w.MemberFlags["Bo"] = 1;
        _w.MemberFlags["Cy"] = 2;
        _w.Respond["study tome"] = () => _w.ServerFlags[ScrollFlag] = 2;

        await _w.Runner.StartAsync(ScrollFlag, 0, party: true);
        _w.Wait(Settle + TimeSpan.FromSeconds(10));       // the leader passed; Bo hasn't

        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(new[] { ".@party study tome", "study tome", ".@party study tome" }, _w.Sent);
        Assert.Contains("Bo at 1", _w.Status.Action);

        _w.Wait(Settle);                                  // Bo missed again
        Assert.Equal(4, _w.Sent.Count);
        _w.MemberFlags["Bo"] = 2;
        _w.Wait(Settle);

        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Equal(4, _w.Sent.Count);
    }

    // Past the window the run goes on without the member, and says so in the bug report; a
    // member who gives no step isn't waited for at all.
    [Fact]
    public async Task APartyRun_GoesOnWithoutAMember_StillMissingTheRollAfterItsWindow()
    {
        _w.ServerFlags[ScrollFlag] = 1;
        _w.Party = 3;
        _w.MemberFlags["Bo"] = 1;
        _w.SilentMembers.Add("Cy");
        _w.Runner.PartyRollWindow = TimeSpan.FromSeconds(3);
        _w.Respond["study tome"] = () => _w.ServerFlags[ScrollFlag] = 2;

        await _w.Runner.StartAsync(ScrollFlag, 0, party: true);
        _w.Wait(Settle + TimeSpan.FromSeconds(10));
        _w.Wait(Settle);
        _w.Wait(Settle);
        _w.Wait(Settle);

        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Contains("moved on without Bo (flag 934 at 1)", _w.Runner.Describe());
        Assert.Contains("no @quest answer from Cy", _w.Runner.Describe());
    }

    // ----- Ways a quest's own stage opens ----------------------------------------------

    // The Belfry lets through only a character whose Chime flag is at 1 or more, as the
    // Seeress's Den opens at the Sunstone flag's 4. The plan before Start measures the
    // second step's walk at the value the first leaves, and the run walks it once the
    // server has confirmed that value; until then the walker has no way there.
    [Fact]
    public async Task AWayTheQuestsOwnStageOpens_IsLaidOutAtThatStage_AndWalkedOnceItIsReached()
    {
        QuestRunPreview preview = await _w.Runner.PreviewAsync(ChimeFlag, 0);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[] { "rap door (1/1)", "ring chime (1/49)" }, preview.NextActions);

        await _w.Runner.StartAsync(ChimeFlag, 0);
        Assert.Equal(new[] { "rap door" }, _w.Sent);
        Assert.Null(_w.Bfs.DistanceBetween(Square, Belfry, _w.Walker.AutomaticWalkFilter()));

        _w.ServerFlags[ChimeFlag] = 1;
        _w.Wait(Settle);
        Assert.Equal(Belfry, _w.Walker.Destination);
        _w.WalkThere();
        _w.ServerFlags[ChimeFlag] = 2;
        _w.Wait(Settle);

        Assert.Equal(new[] { "rap door", "ring chime" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // ----- A room above what only the pyramid solver climbs to ---------------------------

    // The Crypt is one step above the Summit, which only the pyramid solver climbs to, from
    // the Firepit: the Pharaoh's tomb above the Great Pyramid's top. The run walks to the
    // Firepit, asks the walker for the Summit (the solver's climb), then for the Crypt.
    // No exit leads out of the Crypt: it throws whoever stands in it out once it is empty,
    // and the run waits for that before it walks on.
    [Fact]
    public async Task ARoomAboveTheClimbsTop_IsReachedByTheFirepit_TheClimb_AndTheStepOn_AndLeftWhenItThrowsTheCharacterOut()
    {
        _w.Present.Add(CryptWarden);
        QuestRunPreview stuck = await _w.Runner.PreviewAsync(WardenFlag, 0);
        Assert.Contains(stuck.Unsupported, line => line.StartsWith("no route as things stand from 1/52 to 1/1", StringComparison.Ordinal));

        _w.Emptied[Crypt] = Square;
        QuestRunPreview preview = await _w.Runner.PreviewAsync(WardenFlag, 0);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(3, preview.NextActions.Count);
        Assert.StartsWith("climb from 1/50 to 1/51, below 1/52 (", preview.NextActions[0]);
        Assert.EndsWith("): the client's pyramid solver takes the character up", preview.NextActions[0]);
        Assert.Equal("carve name (1/1)", preview.NextActions[2]);

        await _w.Runner.StartAsync(WardenFlag, 0);
        Assert.Equal(Firepit, _w.Walker.Destination);
        _w.WalkThere();
        Assert.Equal(new[] { Summit }, _w.Climbs);
        _w.Climb();
        _w.Wait(Settle);
        Assert.Equal(Crypt, _w.Walker.Destination);
        _w.WalkThere();
        Assert.Equal(new[] { "crypt warden" }, _w.Engaged);

        _w.Present.Remove(CryptWarden);
        _w.ServerFlags[WardenFlag] = 1;
        _w.Wait(Poll);
        _w.Wait(Settle);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal("waiting for 1/52 to throw the character out to 1/1", _w.Status.Action);
        Assert.Empty(_w.Sent);

        _w.Land(Square);
        _w.ServerFlags[WardenFlag] = 2;
        _w.Wait(Poll);
        _w.Wait(Settle);

        Assert.Equal(new[] { "carve name" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // A room that never throws the character out is no wait without end.
    [Fact]
    public async Task ARoomThatDoesNotThrowTheCharacterOut_PausesAfterTheFightWindow()
    {
        _w.Emptied[Crypt] = Square;
        _w.ServerFlags[WardenFlag] = 1;
        _w.Land(Crypt);
        await _w.Runner.StartAsync(WardenFlag, 0);
        Assert.Equal("waiting for 1/52 to throw the character out to 1/1", _w.Status.Action);

        _w.Wait(_w.Runner.FightWindow + Poll);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("no exit leads out of 1/52, and it didn't throw the character out to 1/1 in 5 minutes "
            + "(it does once it holds no monster): clear the room, then Resume", _w.Status.Reason);
        _w.AssertNothingMoreHappens();
    }

    // ----- A farm whose prey is kept out of fights, or is good ---------------------------

    // The woodelves of the evil 2nd Alignment Quest ship as Friends. The plan names the
    // prey the player's Game Data keeps out of fights, and Start warns and asks (user,
    // 2026-12-04: "show a warning popup first, so the user can allow it or deny it before
    // they get there"): allowed, the farm fights them; denied, the run pauses before it.
    [Fact]
    public async Task AFarmWhosePreyGameDataKeepsOutOfFights_IsNamedBeforeStart_AndFoughtOnlyIfAllowed()
    {
        QuestRunPreview plain = await _w.Runner.PreviewAsync(KeyFlag, 0);
        Assert.Equal("farm black serpent key on a loop through 3 lair(s) of its droppers", plain.NextActions[0]);
        Assert.Empty(plain.KeptOutPrey);

        _w.KeptOutOfFights.Add(DarkMonk);
        QuestRunPreview preview = await _w.Runner.PreviewAsync(KeyFlag, 0);
        Assert.Equal("farm black serpent key on a loop through 3 lair(s) of its droppers "
            + "(fights dark monk though your Game Data keeps them a Friend or a Neutral: Start asks you to allow it)", preview.NextActions[0]);
        Assert.Equal(new[] { "dark monk" }, preview.KeptOutPrey);

        await _w.Runner.StartAsync(KeyFlag, 0);
        Assert.Empty(_w.Hunts);
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.StartsWith("farming black serpent key means fighting dark monk, which your Game Data keeps a Friend or a Neutral, "
            + "and you didn't allow that at Start", _w.Status.Reason);

        _w.Runner.Stop();
        await _w.Runner.StartAsync(KeyFlag, 0, preyAgreed: true);
        Assert.True(Assert.Single(_w.Hunts).FightsPreyKeptOut);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
    }

    // A farm's fights are the combat engine's own. The temple acolyte is good, so the game
    // refuses them while evil warnings are on. With the evil act agreed at Start the run
    // switches the warnings off, once, and the engine asks for its fight again by itself.
    [Fact]
    public async Task AFarmOfGoodMonsters_RefusedForEvilWarnings_SwitchesThemOffOnce_WhenAgreedAtStart()
    {
        QuestRunPreview preview = await _w.Runner.PreviewAsync(BeadFlag, 0);
        Assert.Equal(new[] { "temple acolyte" }, preview.EvilActs);

        await _w.Runner.StartAsync(BeadFlag, 0, evilActsAgreed: true);
        QuestRunHunt hunt = Assert.Single(_w.Hunts);
        Assert.Equal(new[] { TempleAcolyte }, hunt.Monsters);

        _w.Line("To do this action, you must turn off your evil warnings.");
        _w.Line("To do this action, you must turn off your evil warnings.");

        Assert.Equal(new[] { "set warning off" }, _w.Sent);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Empty(_w.HuntsStopped);
    }

    // Without that agreement the farm ends and the run pauses with the game's line.
    [Fact]
    public async Task AFarmOfGoodMonsters_RefusedForEvilWarnings_EndsAndPauses_WhenNotAgreed()
    {
        await _w.Runner.StartAsync(BeadFlag, 0);
        Assert.Single(_w.Hunts);

        _w.Line("To do this action, you must turn off your evil warnings.");

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Single(_w.HuntsStopped);
        Assert.Contains("\"To do this action, you must turn off your evil warnings.\" — attacking temple acolyte is an evil act; "
            + "send `set warning off` yourself if you mean to, then Resume", _w.Status.Reason);
        Assert.Empty(_w.Sent);
    }
}
