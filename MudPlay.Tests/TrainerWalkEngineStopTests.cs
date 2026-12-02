using System;
using System.Collections.Generic;
using MudPlay.Game;
using MudPlay.Game.Map;
using MudPlay.Game.Train;
using Xunit;

namespace MudPlay.Tests;

// A training run stops the loop it detours only once the trip goes ahead: the money
// is there and an automatic walk reaches the trainer. Driven on the ErrandLightWorld
// stack with a loop running between 1/1 and 1/5, the trainer at 1/3.
public sealed class TrainerWalkEngineStopTests : IDisposable
{
    private readonly ErrandLightWorld _w = new();
    private readonly List<LoopEvent> _loopEvents = new();

    public TrainerWalkEngineStopTests()
    {
        _w.AutoLightOn = false;
        _w.Loop.Event += _loopEvents.Add;
        Assert.True(_w.Loop.Start(new Loop("hunt", new[]
        {
            new LoopWaypoint(ErrandLightWorld.Start),
            new LoopWaypoint(ErrandLightWorld.West),
        })));
        _loopEvents.Clear();
    }

    public void Dispose() => _w.Dispose();

    private bool LoopWasStopped => _loopEvents.Exists(e => e.Kind == LoopEventKind.Stopped);

    // Report paradigm-20261202-152742: the run stopped the loop, found it couldn't
    // pay, and started the loop again, every time it was tried. While the money is
    // checked the loop runs on; a run that can't pay ends with it still running.
    // The purse looked like it would pay, so the run reads it again with an `i`; it
    // turns out empty.
    [Fact]
    public void ARunThatCantPay_LeavesTheLoopRunning()
    {
        TrainerWalkManager trainer = _w.NewTrainer();
        List<string> asked = new();
        TrainFundingRouter funding = NewFunding(asked);
        trainer.SetFundingRouter(funding);
        _w.CarryWith(100_000_000);

        trainer.TrainNow();
        Assert.Equal(new[] { "i" }, asked);
        Assert.True(trainer.IsBusy);
        Assert.NotEqual(LoopState.Idle, _w.Loop.State);

        _w.CarryWith(0);
        funding.NoteInventoryRefreshed();

        Assert.False(trainer.IsBusy);
        Assert.False(LoopWasStopped);
        Assert.NotEqual(LoopState.Idle, _w.Loop.State);
        Assert.Empty(_w.TrainerSent);
    }

    // The way to the trainer goes through a room the walk goes round: no automatic
    // walk gets there, so the run never sets out and the loop is left alone.
    [Fact]
    public void ATrainerNoAutomaticWalkReaches_LeavesTheLoopRunning()
    {
        _w.Avoided.Add(ErrandLightWorld.Dark);
        TrainerWalkManager trainer = _w.NewTrainer();

        trainer.TrainNow();

        Assert.False(trainer.IsBusy);
        Assert.False(LoopWasStopped);
        Assert.Null(_w.Walker.Destination);
    }

    // The purse pays and the trainer can be reached: the loop stops for the trip,
    // to be picked up again afterwards.
    [Fact]
    public void ARunThatGoesAhead_StopsTheLoopForTheTrip()
    {
        TrainerWalkManager trainer = _w.NewTrainer();

        trainer.TrainNow();

        Assert.Equal(LoopState.Idle, _w.Loop.State);
        Assert.Contains(_loopEvents, e => e.Kind == LoopEventKind.Stopped && e.WillResume);
        Assert.Equal(ErrandLightWorld.Far, _w.Walker.Destination);
    }

    // The funding errand as AppServices wires it, reading the harness's purse and
    // with nowhere to fetch money from.
    private TrainFundingRouter NewFunding(List<string> asked) => new(
        currentRoom: () => _w.Tracker.State.CurrentRoom?.Key,
        onHandCopper: () => _w.Inventory.Snapshot.Currency.TotalCopperValue,
        sources: () => Array.Empty<TrainFundingSource>(),
        newDistanceLookup: () => _w.Bfs.DistanceMemo(),
        walkTo: key => _w.Walker.WalkTo(key, planThroughAcquirableGates: true),
        send: asked.Add,
        armTimer: (delay, action) => _w.Timers.Arm(delay, action),
        reconcileStash: (_, _) => { },
        autoGetCash: () => true,
        setAutoGetCash: _ => { },
        requestInventory: () => asked.Add("i"),
        canWalk: _w.Walker.CanWalkAutomatically);
}
