using System;
using System.Collections.Generic;
using MudPlay.Game.Quests.Runner;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// What a quest run gets before a walk whose only way crosses gates. The Apparatus
// Quest's way to the wererat emissary crosses the Black Moat and a door the moldy key
// opens: with the moat's counter left to the walk alone, the run fetched nothing for
// either and its walk was refused (a scratch-realm run, 2026-12-04).
public sealed class QuestRunGatesTests
{
    private const int Raft = 1, MoldyKey = 2, FishHelm = 3, Bubble = 4;

    private static RouteRequirement Gate(RouteRequirementKind kind, params int[] items) => new(kind, items);

    [Fact]
    public void ItemGates_GiveTheirItems_CarriedOrNot()
    {
        RouteRequirement[] way =
        {
            Gate(RouteRequirementKind.CarryItem, Raft) with { Carried = true },
            Gate(RouteRequirementKind.DoorKey, MoldyKey),
        };

        Assert.Equal(new[] { Raft, MoldyKey }, QuestRunGates.Of(way, _ => false));
    }

    // A hazard's counter is got like a gate's item when something gives one for certain:
    // the first such of the counters that would do. One already carried asks for nothing.
    [Fact]
    public void AHazardOnTheWay_AddsACounterSomethingGivesForCertain()
    {
        RouteRequirement[] way =
        {
            Gate(RouteRequirementKind.HazardProtection, Bubble, FishHelm),
            Gate(RouteRequirementKind.DoorKey, MoldyKey),
        };

        Assert.Equal(new[] { FishHelm, MoldyKey }, QuestRunGates.Of(way, id => id == FishHelm));
        Assert.Equal(new[] { MoldyKey }, QuestRunGates.Of(new[] { way[0] with { Carried = true }, way[1] }, _ => false));
    }

    // The route search's own way goes round the gates a longer way avoids; the shorter
    // way it set aside is a way all the same, and a run is offered both.
    [Fact]
    public void ARouteWithAShortcutSetAside_IsTwoWays()
    {
        RouteChoice route = new(0, 221, new[] { Gate(RouteRequirementKind.CarryItem, Raft) },
            Array.Empty<Game.Map.RoomKey>(), Array.Empty<Game.Map.RoomKey>())
        {
            ClosedGateItems = new[] { MoldyKey },
            ShortcutRequirements = new[] { Gate(RouteRequirementKind.DoorKey, MoldyKey) },
        };

        IReadOnlyList<QuestRunWay> ways = QuestRunGates.Ways(route, _ => false);

        Assert.Equal(2, ways.Count);
        Assert.Equal(new[] { Raft }, ways[0].Items);
        Assert.Equal(new[] { MoldyKey }, ways[0].GoesRound);
        Assert.Equal(new[] { MoldyKey }, ways[1].Items);
        Assert.Empty(ways[1].GoesRound);
    }

    // With no counter the run can get, nothing is fetched for the way at all: a walk
    // planned through its gates would walk into the hazard unprotected.
    [Fact]
    public void AHazardWithNoCounterToGet_LeavesTheWholeWayToTheWalker()
    {
        RouteRequirement hazard = Gate(RouteRequirementKind.HazardProtection, Bubble, FishHelm);
        RouteRequirement key = Gate(RouteRequirementKind.DoorKey, MoldyKey);

        Assert.Empty(QuestRunGates.Of(new[] { hazard, key }, _ => false));
        Assert.Empty(QuestRunGates.Of(new[] { hazard with { NoProtection = true }, key }, _ => true));
    }
}
