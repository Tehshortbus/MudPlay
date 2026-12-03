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
    private static readonly IReadOnlyCollection<(RoomKey, RoomKey)> NoTeleports = Array.Empty<(RoomKey, RoomKey)>();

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
        QuestRunPreview picked = _w.Runner.PreviewAt(ChaliceFlag, 0, 0, NoTeleports, new Dictionary<int, string> { [2] = thief });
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

        Assert.Equal(new[] { "touch ruby (1/1)" }, _w.Runner.PreviewAt(RubyFlag, 0, 1, NoTeleports).NextActions);

        _w.Respond["touch ruby"] = () => _w.ServerFlags[RubyFlag] = 3;
        await _w.Runner.StartAsync(RubyFlag, 0);
        Assert.Equal(new[] { "touch ruby" }, _w.Sent);
        _w.Wait(Settle);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // ----- Where an item comes from ------------------------------------------------------

    // A hand-in writes its `takeitem` once for each copy it takes.
    [Fact]
    public async Task AHandInOfSeveralCopies_HuntsThatManyBeforeTheWalk()
    {
        QuestRunPreview preview = await _w.Runner.PreviewAsync(TailsFlag, 0);

        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[]
        {
            "hunt sewer rat for 3 rat tail round the lair at 1/29 (a round meets about 2, 50% a kill; at most 15 kills or 20 minutes for each)",
            "hand over 3 rat tail: offer tails (1/1)",
        }, preview.NextActions);
        Assert.Equal(new[] { "3 rat tail (hand over 3 rat tail: offer tails (1/1))" }, preview.HandIns);
    }

    // The great gear comes only from a room command that takes two different things: one
    // a shop sells, the other a monster that stands in a room of its own always drops.
    [Fact]
    public async Task ATradeThatTakesTwoThings_FetchesBoth_ThenMakesTheTrade()
    {
        QuestRunPreview preview = await _w.Runner.PreviewAsync(GearFlag, 0);

        Assert.True(preview.CanStart, preview.CannotStartReason);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[]
        {
            "buy bronze cog at Ring Shop (1/4)",
            "kill cog golem for iron cog (1/25; it drops it every time)",
            "get great gear: fit cogs (1/3)",
            "hand over 1 great gear: mount gear (1/1)",
        }, preview.NextActions);
        Assert.Equal(new[] { "1 bronze cog at Ring Shop (1/4) for 10 copper" }, preview.Purchases);
        Assert.Equal(new[]
        {
            "1 bronze cog (fit cogs)", "1 iron cog (fit cogs)", "1 great gear (hand over 1 great gear: mount gear (1/1))",
        }, preview.HandIns);

        // The run takes the same order: the shop's cog first.
        await _w.Runner.StartAsync(GearFlag, 0);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(RingShop, _w.Walker.Destination);
    }

    // ----- A walk with no way as things stand ------------------------------------------

    // The Cellar's exit wants the cellar pass, which a room command hands over for the
    // asking: the run gets it the way it gets what a step needs, then walks.
    [Fact]
    public async Task AGateWhoseItemARoomHandsOver_IsFetchedBeforeTheWalk()
    {
        QuestRunPreview preview = await _w.Runner.PreviewAsync(CellarFlag, 0);

        Assert.True(preview.CanStart, preview.CannotStartReason);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[] { "get cellar pass: search nest (1/5)", "on to 1/24 with the cellar pass", "taste wine (1/24)" },
            preview.NextActions);

        _w.Respond["search nest"] = () => _w.Carry("cellar pass");
        _w.Respond["taste wine"] = () => _w.ServerFlags[CellarFlag] = 1;
        await _w.Runner.StartAsync(CellarFlag, 0);

        Assert.Equal(Lair, _w.Walker.Destination);
        _w.WalkThere();
        Assert.Equal(new[] { "search nest" }, _w.Sent);

        Assert.Equal(Cellar, _w.Walker.Destination);
        Assert.Equal(1, _w.Runner.KeepCountFor(CellarPass));   // not sold or discarded on the way to its gate
        _w.WalkThere();
        Assert.Equal(new[] { "search nest", "taste wine" }, _w.Sent);
        _w.Wait(Settle);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // The Loft's exit wants the great gear, which takes two trips to make: the shop's
    // cog, then the golem's. The run comes back to the walk after each, and goes on
    // with the fetch rather than take it for one going round in circles.
    [Fact]
    public async Task AGateItemThatTakesSeveralTrips_IsFetchedTripByTrip()
    {
        QuestRunPreview preview = await _w.Runner.PreviewAsync(LoftFlag, 0);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[]
        {
            "buy bronze cog at Ring Shop (1/4)",
            "kill cog golem for iron cog (1/25; it drops it every time)",
            "get great gear: fit cogs (1/3)",
            "on to 1/30 with the great gear",
            "sweep loft (1/30)",
        }, preview.NextActions);

        _w.Respond["buy bronze cog"] = () =>
        {
            _w.Line("You just bought bronze cog for 10 copper farthings.");
            _w.Carry("bronze cog");
        };
        await _w.Runner.StartAsync(LoftFlag, 0);
        Assert.Equal(RingShop, _w.Walker.Destination);
        _w.WalkThere();
        Assert.Equal(new[] { "buy bronze cog" }, _w.Sent);

        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(GolemPen, _w.Walker.Destination);
    }

    // The shortest way to the Cellar with every gate open takes the Square's short cut,
    // which wants an old token nothing supplies. The way through the Hall needs only the
    // cellar pass: a gate there is a way round is no gate of the walk.
    [Fact]
    public void AGateThereIsAWayRound_IsNoGateOfTheWalk()
    {
        QuestRunWalkTerms asThingsStand = new(NoTeleports, Array.Empty<int>());

        IReadOnlyList<IReadOnlyList<int>> gates =
            QuestRunRoutes.GateItems(_w.Bfs, _w.Graph, _w.Walker, _w.Filter, asThingsStand, Square, Cellar);

        Assert.Equal(new[] { CellarPass }, Assert.Single(gates));
    }

    // No exit leads to the Sky Hall. The ferryman's `passage` carries a neutral character
    // whose flag stands at 1 to the Sky Dock: the run walks to him, asks, and walks on
    // from where it lands. The orb's own line then sends the character to the Square.
    [Fact]
    public async Task AnNpcsTransport_CarriesTheRun_WhereNoWalkLeads()
    {
        _w.EvilPoints = (0, 0);
        _w.ServerFlags[SkyFlag] = 1;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(SkyFlag, 0);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[]
        {
            "ask ferryman passage (1/28), which carries the character to 1/26",
            "touch orb (1/27), which carries the character to 1/1",
        }, preview.NextActions);

        _w.Respond["ask ferryman passage"] = () => _w.Land(SkyDock);
        _w.Respond["touch orb"] = () => _w.ServerFlags[SkyFlag] = 2;
        await _w.Runner.StartAsync(SkyFlag, 0);

        Assert.Equal(Dock, _w.Walker.Destination);
        _w.WalkThere();
        Assert.Equal(new[] { "ask ferryman passage" }, _w.Sent);
        _w.Wait(Settle);

        Assert.Equal(SkyHall, _w.Walker.Destination);
        _w.WalkThere();
        Assert.Equal(new[] { "ask ferryman passage", "touch orb" }, _w.Sent);
        _w.Wait(Settle);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // The ferryman's line checks alignment: with the character's not known the run can't
    // answer for it, and counts on no transport.
    [Fact]
    public async Task ATransportWhoseChecksTheRunCantAnswerFor_IsNotCountedOn()
    {
        _w.ServerFlags[SkyFlag] = 1;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(SkyFlag, 0);

        Assert.Equal("no route as things stand from 1/1 to 1/27 (touch orb (1/27))", Assert.Single(preview.Unsupported));
    }

    // The client knows the character's alignment only once a `who` has listed them. A run
    // that needs it asks, and plans by the answer; with no answer it goes on without,
    // after a moment.
    [Fact]
    public async Task WithTheAlignmentNotKnown_TheRunAsksWhoIsOn_AndPlansByTheAnswer()
    {
        using QuestRunWorld answered = new(asksAlignment: true);
        answered.ServerFlags[SkyFlag] = 1;
        answered.Respond["who"] = () => answered.EvilPoints = (0, 0);

        QuestRunPreview preview = await answered.Runner.PreviewAsync(SkyFlag, 0);

        Assert.Equal(new[] { "who" }, answered.Sent);
        Assert.Empty(preview.Unsupported);
        Assert.Equal("ask ferryman passage (1/28), which carries the character to 1/26", preview.NextActions[0]);

        using QuestRunWorld silent = new(asksAlignment: true);
        silent.ServerFlags[SkyFlag] = 1;
        Task<QuestRunPreview> waiting = silent.Runner.PreviewAsync(SkyFlag, 0);
        Assert.False(waiting.IsCompleted);
        silent.Wait(TimeSpan.FromSeconds(3));
        QuestRunPreview without = await waiting;
        Assert.Equal(new[] { "who" }, silent.Sent);
        Assert.Equal("no route as things stand from 1/1 to 1/27 (touch orb (1/27))", Assert.Single(without.Unsupported));
    }

    // Refused, the game leaves the character where it stood: the run pauses rather than
    // ask again.
    [Fact]
    public async Task ATransportThatDoesntCarryTheCharacter_PausesTheRun()
    {
        _w.EvilPoints = (0, 0);
        _w.ServerFlags[SkyFlag] = 1;

        await _w.Runner.StartAsync(SkyFlag, 0);
        _w.WalkThere();
        Assert.Equal(new[] { "ask ferryman passage" }, _w.Sent);
        _w.Wait(_w.Runner.ItemWindow + Settle);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.StartsWith("`ask ferryman passage` didn't carry the character to 1/26 (the room read is 1/28)", _w.Status.Reason);
        Assert.Equal(new[] { "ask ferryman passage" }, _w.Sent);
        _w.AssertNothingMoreHappens();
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

    // The badge's only dropper stands in the Outpost, past the Hill's hole: the walk to
    // it is laid out like any other, the teleport named for the player to allow.
    [Fact]
    public async Task AnItemsDropperNoWalkLeadsTo_IsWalkedToWithWhatThatWalkNeeds()
    {
        QuestRunPreview preview = await _w.Runner.PreviewAsync(BadgeFlag, 0);

        QuestRunTeleport teleport = Assert.Single(preview.Teleports);
        Assert.Equal(HoleTeleport, teleport.Title);
        Assert.Equal("1/17 (sentry)", teleport.For);

        QuestRunPreview allowed = _w.Runner.PreviewAt(BadgeFlag, 0, 0, teleport.Exits);
        Assert.Empty(allowed.Unsupported);
        Assert.Equal(new[]
        {
            "kill sentry for sentry badge (1/17; it drops it every time)",
            "hand over 1 sentry badge: pin badge (1/1)",
        }, allowed.NextActions);
    }

    // The Watch Room's exit wants the sentry's badge, and the sentry stands past the
    // Hill's hole. The teleport the fetch needs is offered with the rest before Start,
    // not dropped with a fetch taken for one that came to nothing.
    [Fact]
    public async Task AGateWhoseItemsDropperIsPastATeleport_OffersTheTeleport_AndPlansTheKill()
    {
        QuestRunPreview preview = await _w.Runner.PreviewAsync(WatchFlag, 0);

        QuestRunTeleport teleport = Assert.Single(preview.Teleports);
        Assert.Equal(HoleTeleport, teleport.Title);
        Assert.Equal("1/17 (sentry)", teleport.For);
        Assert.All(preview.Unsupported, line => Assert.Contains("allow it for this run before Start", line));

        QuestRunPreview allowed = _w.Runner.PreviewAt(WatchFlag, 0, 0, teleport.Exits);
        Assert.Empty(allowed.Unsupported);
        Assert.Equal(new[]
        {
            "kill sentry for sentry badge (1/17; it drops it every time)",
            "on to 1/31 with the sentry badge",
            "salute (1/31)",
        }, allowed.NextActions);

        // The run takes the same order: the sentry first, by the hole it was allowed.
        await _w.Runner.StartAsync(WatchFlag, 0, teleport.Exits);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(Outpost, _w.Walker.Destination);
    }

    // Wraith dust falls only from the wraith, which stands nowhere until the husk's death
    // brings it: the hunt is where the husk stands, and fights the husk, then what comes.
    [Fact]
    public async Task ADropperAnotherMonstersDeathBrings_IsHuntedWhereThatOneStands()
    {
        QuestRunPreview preview = await _w.Runner.PreviewAsync(DustFlag, 0);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[]
        {
            "kill wraith (brought by the death of husk) for wraith dust (1/32; it drops it every time)",
            "hand over 1 wraith dust: scatter dust (1/1)",
        }, preview.NextActions);

        _w.Present.Add(Husk);
        _w.Respond["get wraith dust"] = () => _w.Carry("wraith dust");
        _w.Respond["scatter dust"] = () => _w.ServerFlags[DustFlag] = 1;
        await _w.Runner.StartAsync(DustFlag, 0);
        Assert.Equal(Barrow, _w.Walker.Destination);
        _w.WalkThere();
        Assert.Equal(new[] { "husk" }, _w.Engaged);

        // The husk dies and the wraith is there with nothing fighting it: the hunt points
        // the combat engine at it rather than leave.
        _w.Present.Add(Wraith);
        _w.Kill(Husk);
        for (int i = 0; i < 20 && _w.Engaged.Count < 2; i++) _w.Wait(Settle);
        Assert.Equal(new[] { "husk", "wraith" }, _w.Engaged);

        // The wraith dies: the run looks at the floor, picks the dust up and hands it in.
        _w.Kill(Wraith);
        for (int i = 0; i < 5 && !_w.Sent.Contains("look"); i++) _w.Wait(Settle);
        _w.Line("You notice wraith dust here.");
        Assert.Equal(new[] { "look", "get wraith dust" }, _w.Sent);
        Assert.Equal(Square, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Settle);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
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

    // The sealed letter comes only as the Silver Ring's first step: a run for another
    // quest never asks for it, and says whose step it is rather than "nothing supplies it".
    [Fact]
    public async Task AnItemOnlyAnotherQuestsStepHandsOver_IsNamedWithThatStep()
    {
        QuestRunPreview preview = await _w.Runner.PreviewAsync(PostFlag, 0);

        Assert.Equal("no trusted source for sealed letter, which hand over 1 sealed letter: post letter (1/1) needs "
            + "(only `ask annora quest` (1/2), a step of The Silver Ring (flag 900 to 1), hands it over: do that first)",
            Assert.Single(preview.Unsupported));

        await _w.Runner.StartAsync(PostFlag, 0);
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("no trusted source for sealed letter (only `ask annora quest` (1/2), a step of The Silver Ring (flag 900 to 1), "
            + "hands it over: do that first)", _w.Status.Reason);
        Assert.Empty(_w.Sent);
    }
}
