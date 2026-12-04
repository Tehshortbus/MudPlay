using System;
using System.Collections.Generic;
using System.Linq;
using MudPlay.Game.Map;
using MudPlay.Game.Quests.Runner;
using Xunit;

namespace MudPlay.Tests;

// A task hunt's lap through lairs (QuestKillLoop.LairLoop): within reach of the start, as
// many lairs as a lap of at most so many steps passes, walking a loop of corridors round
// rather than out and back (paradigm-20261204-060210). Distances are walks on a small map:
//
//   start ─ 1/1 ─ ring of 20 rooms (1/1 … 1/20, each joined to the next, 1/20 to 1/1)
//                  └ 1/5 ─ a dead-end spur of 10 rooms (1/101 … 1/110)
public sealed class QuestKillLoopTests
{
    private static readonly RoomKey Start = new(1, 1000);

    private static Dictionary<RoomKey, List<RoomKey>> Map(int ring = 20, int spur = 10)
    {
        Dictionary<RoomKey, List<RoomKey>> exits = new();
        void Join(RoomKey a, RoomKey b)
        {
            (exits.TryGetValue(a, out List<RoomKey>? fromA) ? fromA : exits[a] = new()).Add(b);
            (exits.TryGetValue(b, out List<RoomKey>? fromB) ? fromB : exits[b] = new()).Add(a);
        }
        Join(Start, new RoomKey(1, 1));
        for (int i = 1; i <= ring; i++) Join(new RoomKey(1, i), new RoomKey(1, i % ring + 1));
        Join(new RoomKey(1, 5), new RoomKey(1, 101));
        for (int i = 101; i < 100 + spur; i++) Join(new RoomKey(1, i), new RoomKey(1, i + 1));
        return exits;
    }

    private static Func<RoomKey, IReadOnlyCollection<RoomKey>, IReadOnlyDictionary<RoomKey, int>> Walks(
        Dictionary<RoomKey, List<RoomKey>> exits) => (from, rooms) =>
    {
        Dictionary<RoomKey, int> steps = new() { [from] = 0 };
        Queue<RoomKey> next = new(new[] { from });
        while (next.TryDequeue(out RoomKey at))
            foreach (RoomKey to in exits.GetValueOrDefault(at) ?? new List<RoomKey>())
                if (steps.TryAdd(to, steps[at] + 1)) next.Enqueue(to);
        return rooms.Where(steps.ContainsKey).Distinct().ToDictionary(r => r, r => steps[r]);
    };

    private static int LapSteps(IReadOnlyList<RoomKey> lap, Func<RoomKey, IReadOnlyCollection<RoomKey>, IReadOnlyDictionary<RoomKey, int>> walks) =>
        lap.Select((r, i) => walks(r, new[] { lap[(i + 1) % lap.Count] })[lap[(i + 1) % lap.Count]]).Sum();

    // Every room a lair: the lap walks the ring round, all 20 in 20 steps, and leaves the
    // spur, which it could only walk out and back.
    [Fact]
    public void ALoopOfCorridors_IsWalkedRound_NotOutAndBack()
    {
        Dictionary<RoomKey, List<RoomKey>> map = Map();
        var walks = Walks(map);
        List<RoomKey> lairs = map.Keys.Where(k => k != Start).ToList();

        IReadOnlyList<RoomKey> lap = QuestKillLoop.LairLoop(Start, lairs, walks, reach: 30, lapSteps: 21);

        Assert.Equal(Enumerable.Range(1, 20).Select(i => new RoomKey(1, i)).ToHashSet(), lap.ToHashSet());
        Assert.Equal(20, LapSteps(lap, walks));
        Assert.Equal(new RoomKey(1, 1), lap[0]);
    }

    // A longer lap takes in the spur too, out and back, while it stays within its steps.
    [Fact]
    public void ALapLongEnough_TakesInTheSpur_WithinItsSteps()
    {
        Dictionary<RoomKey, List<RoomKey>> map = Map();
        var walks = Walks(map);

        IReadOnlyList<RoomKey> lap = QuestKillLoop.LairLoop(Start, map.Keys.Where(k => k != Start).ToList(), walks, reach: 30, lapSteps: 40);

        Assert.Equal(30, lap.Count);
        Assert.True(LapSteps(lap, walks) <= 40);
    }

    // Lairs beyond reach of the start stay off the lap; with fewer than two in reach there is none.
    [Fact]
    public void LairsBeyondReach_StayOff()
    {
        Dictionary<RoomKey, List<RoomKey>> map = Map();
        var walks = Walks(map);

        IReadOnlyList<RoomKey> lap = QuestKillLoop.LairLoop(Start, map.Keys.Where(k => k != Start).ToList(), walks, reach: 4, lapSteps: 50);

        Assert.All(lap, r => Assert.True(walks(Start, new[] { r })[r] <= 4));
        Assert.Empty(QuestKillLoop.LairLoop(Start, new[] { new RoomKey(1, 110) }, walks, reach: 30, lapSteps: 50));
    }
}
