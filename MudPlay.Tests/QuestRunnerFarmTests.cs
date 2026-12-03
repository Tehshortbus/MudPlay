using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MudPlay.Game.Map;
using MudPlay.Game.Quests.Runner;
using Xunit;
using static MudPlay.Tests.QuestRunWorld;

namespace MudPlay.Tests;

// An item a quest run has to hunt is farmed on the loop the game data holds for it, when
// it has one: the player's own run bought a darkwood ring at a shop that trickles one in
// now and then, where the library's "Elder Grove Darkwood Ring Loop" is there to farm it
// off the dark druids. The run walks to the loop, hands the walking to the loop engine
// and takes it back once the copies are in the pack; a party led through an exit that
// takes only who carries its item gets one each.
public sealed class QuestRunnerFarmTests : IDisposable
{
    private readonly QuestRunWorld _w = new();

    public void Dispose() => _w.Dispose();

    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(2);
    private const string TailLoop = "Sewer Rat Tail Loop";
    private const string FangLoop = "Adder Fang Loop";

    private static IReadOnlyList<(string Name, int Percent, IReadOnlyCollection<RoomKey> Rooms)> Droppers(
        params (string Name, int Percent, RoomKey[] Rooms)[] of) =>
        of.Select(d => (d.Name, d.Percent, (IReadOnlyCollection<RoomKey>)d.Rooms)).ToList();

    private static IEnumerable<(string Name, IReadOnlyList<RoomKey> Rooms)> Library(params (string Name, RoomKey[] Rooms)[] loops) =>
        loops.Select(l => (l.Name, (IReadOnlyList<RoomKey>)l.Rooms));

    // ----- Which loop is an item's ----------------------------------------------------

    [Fact]
    public void ALoopIsAnItems_WhenItsNameHoldsTheItemsAsWholeWords_AndItPassesWhereADropperTurnsUp()
    {
        IReadOnlyList<QuestFarmLoop> found = QuestFarmLoop.Find("black star key",
            Library(
                ("Black Star Key Loop 2", new[] { Hall, LeverRoom }),
                ("Black Star Key Gather Loop", new[] { Square, Hall, LeverRoom, RingShop }),
                ("Star Key Loop", new[] { Hall }),                      // another key's
                ("Black Star Keyring Loop", new[] { Hall }),            // the words run on
                ("Slums Exp Loop", new[] { Hall, LeverRoom }),          // passes the droppers, made for something else
                ("Black Star Key Far Loop", new[] { Vault })),          // named for it, meets no dropper
            Droppers(("cultist", 10, new[] { Hall, RingShop }), ("acolyte", 1, new[] { LeverRoom }), ("statue", 0, new[] { Vault })));

        // The one that meets the droppers in more of its rooms first.
        Assert.Equal(new[] { "Black Star Key Gather Loop", "Black Star Key Loop 2" }, found.Select(l => l.Name));
        Assert.Equal(new[] { "cultist", "acolyte" }, found[0].Droppers);
        Assert.Equal(10, found[0].DropPercent);
        Assert.Equal(new[] { Square, Hall, LeverRoom, RingShop }, found[0].Rooms);
    }

    // ----- Farming on the loop --------------------------------------------------------

    [Fact]
    public async Task AnItemWithALoopOfItsOwn_IsFarmedOnThatLoop_UntilEveryCopyIsInThePack()
    {
        _w.Loops[TailLoop] = new[] { Dock, Sewer };

        QuestRunPreview preview = await _w.Runner.PreviewAsync(TailsFlag, 0);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[]
        {
            "farm sewer rat for 3 rat tail on the loop 'Sewer Rat Tail Loop' (50% a kill; at most 15 kills or 20 minutes for each)",
            "hand over 3 rat tail: offer tails (1/1)",
        }, preview.NextActions);
        Assert.Empty(preview.Purchases);

        _w.Respond["offer tails"] = () => _w.ServerFlags[TailsFlag] = 1;
        await _w.Runner.StartAsync(TailsFlag, 0);

        // To the loop's nearest room by the run's own walk, then the loop engine has it.
        Assert.Equal(Dock, _w.Walker.Destination);
        Assert.Empty(_w.LoopsStarted);
        _w.WalkThere();
        Assert.Equal(new[] { TailLoop }, _w.LoopsStarted);
        Assert.Null(_w.Walker.Destination);
        Assert.Equal(3, _w.Runner.KeepCountFor(RatTail));

        // The loop goes round: no lair is stood in and nothing is sent by the run.
        _w.Wait(TimeSpan.FromMinutes(2));
        Assert.Empty(_w.Sent);
        Assert.Empty(_w.Engaged);
        Assert.Empty(_w.LoopsStopped);

        _w.Kill(SewerRat);
        _w.Carry("2 rat tail");
        _w.Wait(Poll);
        Assert.Empty(_w.LoopsStopped);
        Assert.StartsWith("farming sewer rat for 3 rat tail on the loop 'Sewer Rat Tail Loop'", _w.Status.Action);

        _w.Kill(SewerRat);
        _w.Carry("3 rat tail");

        // The third copy stops the loop, and the run walks on to hand them in.
        Assert.Equal(new[] { "quest run: the hunted item is carried" }, _w.LoopsStopped);
        Assert.Null(_w.LoopRunning);
        Assert.Equal(Square, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Settle);

        Assert.Equal(new[] { "offer tails" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Contains(_w.Log.Snapshot(), e => e.Message
            == "Farming sewer rat for 3 rat tail on the loop 'Sewer Rat Tail Loop': it runs until they are in the pack.");
    }

    [Fact]
    public async Task ALoopThatWontStart_LeavesTheHuntToTheLairs()
    {
        _w.Loops[TailLoop] = new[] { Dock, Sewer };
        _w.LoopRefusal = "loop 'Sewer Rat Tail Loop' has 1 waypoint(s) in rooms that teleport at random";

        await _w.Runner.StartAsync(TailsFlag, 0);
        _w.WalkThere();

        Assert.Empty(_w.LoopsStarted);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(Sewer, _w.Walker.Destination);
        Assert.Contains(_w.Log.Snapshot(), e => e.Message.StartsWith(
            "The loop 'Sewer Rat Tail Loop' didn't start (loop 'Sewer Rat Tail Loop' has 1 waypoint(s) in rooms that teleport at random): hunting round",
            StringComparison.Ordinal));
    }

    // A loop that passes a room the walk can't reach as things stand is no place to go.
    [Fact]
    public async Task ALoopThatRunsWhereTheWalkCantGo_IsNotUsed()
    {
        _w.Loops[TailLoop] = new[] { Dock, Sewer, Vault };   // the Vault is past the vault key's exit

        QuestRunPreview preview = await _w.Runner.PreviewAsync(TailsFlag, 0);

        Assert.StartsWith("hunt sewer rat for 3 rat tail round", preview.NextActions[0]);
    }

    // ----- Its bounds -------------------------------------------------------------------

    // The key hunt's 15 kills and 20 minutes are for a drop at 20% a kill. The adder's fang
    // falls at 5%, as the dark druid's darkwood ring does: four times the kills and time.
    [Fact]
    public async Task AFarmAtALowChance_RunsToAsManyMoreKills_ThenPausesSayingWhatNext()
    {
        _w.Loops[FangLoop] = new[] { Den, ReedBed };

        QuestRunPreview preview = await _w.Runner.PreviewAsync(FangFlag, 0);
        Assert.Equal("farm marsh adder for adder fang on the loop 'Adder Fang Loop' (5% a kill; at most 60 kills or 80 minutes)",
            preview.NextActions[0]);

        await _w.Runner.StartAsync(FangFlag, 0);
        _w.WalkThere();
        Assert.Equal(new[] { FangLoop }, _w.LoopsStarted);

        for (int kill = 0; kill < 59; kill++) _w.Kill(MarshAdder);
        _w.Wait(Poll);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Empty(_w.LoopsStopped);

        _w.Kill(MarshAdder);
        _w.Wait(Poll);
        Assert.Equal(QuestRunState.Running, _w.Status.State);   // the last kill's drop gets its look first
        _w.Wait(_w.Runner.ItemWindow);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("60 kill(s) of marsh adder brought no adder fang (5% a kill): Resume to hunt up to 60 more, "
            + "or bring it yourself and Resume", _w.Status.Reason);
        Assert.Single(_w.LoopsStopped);                          // a paused run leaves no loop running
        Assert.Null(_w.LoopRunning);
        _w.AssertNothingMoreHappens();
    }

    [Fact]
    public async Task WithoutALoop_TheLairHuntAtALowChance_GetsTheSameBounds()
    {
        QuestRunPreview preview = await _w.Runner.PreviewAsync(FangFlag, 0);

        Assert.EndsWith("5% a kill; at most 60 kills or 80 minutes)", preview.NextActions[0]);
        Assert.StartsWith("hunt marsh adder for adder fang round", preview.NextActions[0]);
    }

    // ----- The loop stopping under the farm -------------------------------------------

    [Fact]
    public async Task TheFarmsLoop_StoppedForAnErrand_IsWaitedFor_AndStartedAgainIfLeftStanding()
    {
        _w.Loops[TailLoop] = new[] { Dock, Sewer };
        await _w.Runner.StartAsync(TailsFlag, 0);
        _w.WalkThere();

        // A bank trip takes the loop and says it is coming back.
        _w.LoopRunning = null;
        _w.MovementBusy = "an errand (deposit or sell trip)";
        _w.Runner.OnLoopEnded("Sewer Rat Tail Loop: auto-deposit", willResume: true);
        _w.Wait(TimeSpan.FromMinutes(3));
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Single(_w.LoopsStarted);

        // The errand is over and nothing started the loop again: the run does.
        _w.MovementBusy = null;
        for (int tick = 0; tick < 20 && _w.LoopsStarted.Count == 1; tick++) _w.Wait(Poll);
        Assert.Equal(new[] { TailLoop, TailLoop }, _w.LoopsStarted);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Empty(_w.LoopsStopped);
    }

    [Fact]
    public async Task TheFarmsLoop_StoppedByThePlayer_PausesTheRun()
    {
        _w.Loops[TailLoop] = new[] { Dock, Sewer };
        await _w.Runner.StartAsync(TailsFlag, 0);
        _w.WalkThere();

        _w.LoopRunning = null;
        _w.Runner.OnLoopEnded("Sewer Rat Tail Loop: user stop", willResume: false);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("the loop 'Sewer Rat Tail Loop' stopped while the run was farming rat tail on it (Sewer Rat Tail Loop: user stop): "
            + "Resume to farm on, or bring it yourself and Resume", _w.Status.Reason);
        Assert.Empty(_w.LoopsStopped);                           // it was stopped already: the run stops nothing
        _w.AssertNothingMoreHappens();

        // Resume takes the farm up again from the top.
        _w.Runner.Resume();
        Assert.Equal(new[] { TailLoop, TailLoop }, _w.LoopsStarted);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
    }

    [Fact]
    public async Task Stop_DuringAFarm_StopsItsLoop()
    {
        _w.Loops[TailLoop] = new[] { Dock, Sewer };
        await _w.Runner.StartAsync(TailsFlag, 0);
        _w.WalkThere();

        _w.Runner.Stop();

        Assert.Equal(new[] { "quest run: stopped by the player" }, _w.LoopsStopped);
        _w.AssertNothingMoreHappens();
    }

    // ----- One each for a party ---------------------------------------------------------

    // An `Item:` exit takes across only who carries its item, so a leader's one copy takes
    // the leader alone: leading a party of two, the run gets two before the walk.
    [Fact]
    public async Task LeadingAParty_AnExitThatTakesOnlyWhoCarriesItsItem_GetsOneEachBeforeTheWalk()
    {
        _w.Party = 2;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(CellarFlag, 0);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[]
        {
            "get 2 cellar pass: search nest (1/5) (one for each of your party of 2: the way takes only who carries one)",
            "on to 1/24 with the cellar pass",
            "taste wine (1/24)",
        }, preview.NextActions);

        _w.Respond["taste wine"] = () => _w.ServerFlags[CellarFlag] = 1;
        await _w.Runner.StartAsync(CellarFlag, 0);

        Assert.Equal(Lair, _w.Walker.Destination);
        _w.WalkThere();
        Assert.Equal(new[] { "search nest" }, _w.Sent);
        _w.Carry("cellar pass");                  // the first copy: the leader's own
        Assert.Equal(new[] { "search nest", "search nest" }, _w.Sent);
        Assert.Null(_w.Walker.Destination);
        _w.Carry("2 cellar pass");                // and the follower's

        Assert.Equal(Cellar, _w.Walker.Destination);
        Assert.Equal(2, _w.Runner.KeepCountFor(CellarPass));
        _w.WalkThere();
        _w.Wait(Settle);
        Assert.Equal(new[] { "search nest", "search nest", "taste wine" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // The leader came with one copy already: the walk is there as things stand, and the
    // second is still got first.
    [Fact]
    public async Task LeadingAParty_WithOneCopyAlreadyHeld_StillGetsTheOtherBeforeTheWalk()
    {
        _w.Party = 2;
        _w.Carry("cellar pass");
        _w.Respond["search nest"] = () => _w.Carry("2 cellar pass");
        _w.Respond["taste wine"] = () => _w.ServerFlags[CellarFlag] = 1;

        await _w.Runner.StartAsync(CellarFlag, 0);

        Assert.Equal(Lair, _w.Walker.Destination);
        _w.WalkThere();
        Assert.Equal(new[] { "search nest" }, _w.Sent);
        Assert.Equal(Cellar, _w.Walker.Destination);
    }
}
