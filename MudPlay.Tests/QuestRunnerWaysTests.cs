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


    // ----- Auto-Lair hunts -------------------------------------------------------------

    // An item only monsters drop, whose droppers lair in two rooms or more, is hunted with
    // Auto-Lair over the lairs a walk reaches (user, 2026-12-03); its arrival ends the
    // hunt, and the run walks on to the step.
    [Fact]
    public async Task AnItemMonstersDropInSeveralLairs_IsHuntedWithAutoLair_UntilItIsCarried()
    {
        _w.Respond["show key"] = () => _w.ServerFlags[KeyFlag] = 1;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(KeyFlag, 0);
        Assert.True(preview.CanStart, preview.CannotStartReason);
        Assert.Equal(new[]
        {
            "farm black serpent key with Auto-Lair over 3 lair(s)",
            "hand over 1 black serpent key: show key (1/1)",
        }, preview.NextActions);

        await _w.Runner.StartAsync(KeyFlag, 0);
        // The Inner Cloister lies behind the door the key opens: no walk reaches it.
        QuestRunHunt hunt = Assert.Single(_w.Hunts);
        Assert.Null(hunt.Loop);
        Assert.Equal(new[] { MonkCells, MonkYard, BellTower }, hunt.Lairs);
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

    // Auto-Lair stopping by itself (the player's Stop, a walk it can't make) is no drop:
    // the run pauses, and the hunt is over, so the player's own marks go back.
    [Fact]
    public async Task AutoLairStoppingBeforeTheDrop_PausesTheRun()
    {
        await _w.Runner.StartAsync(KeyFlag, 0);
        Assert.Single(_w.Hunts);

        _w.Runner.OnHuntEnded("Auto-Lair stopped");

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("the farm with Auto-Lair over 3 lair(s) stopped before black serpent key dropped (Auto-Lair stopped)", _w.Status.Reason);
        Assert.Single(_w.HuntsStopped);
        _w.AssertNothingMoreHappens();
    }

    // Stopping the run ends its hunt; a refused hunt pauses with Auto-Lair's reason.
    [Fact]
    public async Task StoppingTheRun_EndsItsHunt_AndARefusedHuntPauses()
    {
        await _w.Runner.StartAsync(KeyFlag, 0);
        _w.Runner.Stop();
        Assert.Equal(new[] { "stopped by the player" }, _w.HuntsStopped);

        _w.HuntRefusal = "Auto-Lair is already running";
        await _w.Runner.StartAsync(KeyFlag, 0);
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("couldn't start farming black serpent key with Auto-Lair over 3 lair(s): Auto-Lair is already running", _w.Status.Reason);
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
            "farm 2 black serpent key with Auto-Lair over 3 lair(s) for the way to 1/10 (read ledger (1/10))",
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
    // are one farm: a loop through the nearest of those rooms, run until a read shows the
    // flag at the end of the kills (user, 2026-12-03: "it should make a 30ish room loop, to
    // hit the 30 closest rooms of where they could spawn"). The size is 3 here, the wolf's
    // rooms five.
    [Fact]
    public async Task KillStepsWhoseMonsterRoams_AreFarmedOnALoopThroughTheNearestRooms_UntilTheFlagIsThere()
    {
        _w.Runner.KillLoopRooms = 3;
        _w.ServerFlags[BountyFlag] = 1;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(BountyFlag, 0);
        Assert.True(preview.CanStart, preview.CannotStartReason);
        Assert.Equal("kill grey wolf until flag 931 is 4 (3 kill(s)), on a loop through the 3 nearest of the 5 rooms they turn up in",
            preview.NextActions[0]);
        Assert.Equal("cash bounty (1/1)", preview.NextActions[^1]);

        await _w.Runner.StartAsync(BountyFlag, 0);
        QuestRunHunt hunt = Assert.Single(_w.Hunts);
        Assert.Equal(3, hunt.Circuit!.Count);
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
}
