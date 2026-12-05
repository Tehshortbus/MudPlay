using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// The rooms a kill-count quest's loop runs through: a quest that wants a number of kills
// of monsters found in hundreds of rooms (Anomaly's Fellgate bounties) is farmed on a
// loop through the nearest Rooms of them (user, 2026-12-03: "it should make a 30ish room
// loop, to hit the 30 closest rooms of where they could spawn"). The quest run lays the
// loop out from them, and the Quest Status checklist shows them on the map.
public static class QuestKillLoop
{
    public const int Rooms = 30;

    // The count rooms of rooms nearest by steps (a room with no way to it left out),
    // nearest first, ties by map and room so the same rooms come back each time.
    public static IReadOnlyList<RoomKey> Nearest(IEnumerable<RoomKey> rooms, IReadOnlyDictionary<RoomKey, int> steps, int count)
    {
        ArgumentNullException.ThrowIfNull(rooms);
        ArgumentNullException.ThrowIfNull(steps);
        return rooms.Distinct().Where(steps.ContainsKey)
            .OrderBy(r => steps[r]).ThenBy(r => r.Map).ThenBy(r => r.Room)
            .Take(count).ToList();
    }

    // How far a task hunt's loop reaches from where it starts, and how long a lap of it may
    // be, in steps (user, 2026-12-04: lairs about 30 rooms away at most, a loop of
    // about 30 to 50 rooms).
    public const int LairReach = 30;
    public const int LairLapSteps = 50;

    // A loop through as many of the lairs as one lap of at most lapSteps steps can pass,
    // from those within reach steps of from: the rooms in the order the lap walks them,
    // the first the one nearest from. Built by cheapest insertion from each of the few
    // lairs nearest from, then shortened by moving single rooms, and the lap passing the
    // most lairs kept (then the shortest). A lair the walk between two others crosses
    // goes in for nothing, so lairs along a corridor all join. Nearest-next order with no
    // limit on the lap backtracked through the same rooms (paradigm-20261204-060210).
    // distances is one search from a room to some rooms (QuestRunPorts.Distances); empty
    // when fewer than two lairs can be walked to.
    public static IReadOnlyList<RoomKey> LairLoop(RoomKey from, IReadOnlyCollection<RoomKey> lairs,
        Func<RoomKey, IReadOnlyCollection<RoomKey>, IReadOnlyDictionary<RoomKey, int>> distances,
        int reach = LairReach, int lapSteps = LairLapSteps)
    {
        ArgumentNullException.ThrowIfNull(lairs);
        ArgumentNullException.ThrowIfNull(distances);
        IReadOnlyDictionary<RoomKey, int> fromHere = distances(from, lairs);
        List<RoomKey> near = lairs.Distinct().Where(r => fromHere.TryGetValue(r, out int n) && n <= reach)
            .OrderBy(r => fromHere[r]).ThenBy(r => r.Map).ThenBy(r => r.Room).Take(MaxLairs).ToList();
        if (near.Count < 2) return Array.Empty<RoomKey>();

        int count = near.Count;
        int[,] steps = new int[count, count];
        for (int i = 0; i < count; i++)
        {
            IReadOnlyDictionary<RoomKey, int> on = distances(near[i], near);
            for (int j = 0; j < count; j++)
                steps[i, j] = i == j ? 0 : on.TryGetValue(near[j], out int n) ? n : Unreachable;
        }

        List<int>? best = null;
        int bestLength = int.MaxValue;
        foreach (List<int> start in Starts(steps, lapSteps))
        {
            List<int> lap = Grow(start, steps, lapSteps);
            int length = LapLength(lap, steps);
            if (best is null || lap.Count > best.Count || lap.Count == best.Count && length < bestLength)
                (best, bestLength) = (lap, length);
        }
        if (best is null || best.Count < 2) return Array.Empty<RoomKey>();
        // The lap starts at the lair nearest the character (near is in that order).
        int first = best.IndexOf(best.Min());
        return best.Skip(first).Concat(best.Take(first)).Select(i => near[i]).ToList();
    }

    // A lap through the lairs laid out from the one nearest from, so a character that
    // starts far from them (in town, for a quest's kill step) still gets their lap; empty
    // when fewer than two can be walked to.
    public static IReadOnlyList<RoomKey> LairLoopNear(RoomKey from, IReadOnlyCollection<RoomKey> lairs,
        Func<RoomKey, IReadOnlyCollection<RoomKey>, IReadOnlyDictionary<RoomKey, int>> distances)
    {
        ArgumentNullException.ThrowIfNull(lairs);
        ArgumentNullException.ThrowIfNull(distances);
        if (lairs.Count < 2 || distances(from, lairs) is not { Count: > 0 } reached) return Array.Empty<RoomKey>();
        RoomKey nearest = reached.OrderBy(kv => kv.Value).ThenBy(kv => kv.Key.Map).ThenBy(kv => kv.Key.Room).First().Key;
        return LairLoop(nearest, lairs, distances);
    }

    // How many of the lairs nearest the start each seed a lap, how many of the best
    // three-room rings are grown into laps, and how many lairs are weighed at most (a lap
    // of 50 steps passes 50 rooms at most; the nearest 200 hold any it could).
    private const int Seeds = 4;
    private const int Rings = 10;
    private const int MaxLairs = 200;
    private const int Unreachable = int.MaxValue / 4;

    // What laps are grown from: each of the lairs nearest the start alone, and the three-
    // room rings through one of them whose walks pass the most other lairs. Growing one
    // room at a time only spreads out and back around its seed; a ring of three spread
    // around a loop of corridors walks the loop, and every lair on it then goes in free.
    private static IEnumerable<List<int>> Starts(int[,] steps, int lapSteps)
    {
        int count = steps.GetLength(0);
        int seeds = Math.Min(Seeds * 2, count);
        for (int seed = 0; seed < Math.Min(Seeds, count); seed++) yield return new List<int> { seed };

        // The lairs a shortest walk from x to y passes, a bit each, for every pair.
        int words = (count + 63) / 64;
        ulong[] passes = new ulong[count * count * words];
        for (int x = 0; x < count; x++)
            for (int y = 0; y < count; y++)
            {
                int direct = steps[x, y];
                if (direct >= Unreachable) continue;
                int at = (x * count + y) * words;
                for (int k = 0; k < count; k++)
                    if (steps[x, k] + steps[k, y] == direct) passes[at + k / 64] |= 1UL << (k % 64);
            }

        List<(int A, int B, int C, int Passed, int Length)> rings = new();
        for (int a = 0; a < seeds; a++)
            for (int b = 0; b < count; b++)
            {
                if (b == a || steps[a, b] * 2 > lapSteps) continue;
                for (int c = b + 1; c < count; c++)
                {
                    if (c == a) continue;
                    int length = steps[a, b] + steps[b, c] + steps[c, a];
                    if (length > lapSteps || length * 2 < lapSteps) continue;
                    int ab = (a * count + b) * words, bc = (b * count + c) * words, ca = (c * count + a) * words;
                    int passed = 0;
                    for (int w = 0; w < words; w++)
                        passed += System.Numerics.BitOperations.PopCount(passes[ab + w] | passes[bc + w] | passes[ca + w]);
                    rings.Add((a, b, c, passed, length));
                }
            }
        foreach (var ring in rings.OrderByDescending(r => r.Passed).ThenBy(r => r.Length).Take(Rings))
            yield return new List<int> { ring.A, ring.B, ring.C };
    }

    // One lap from where it starts: the lair whose insertion adds the fewest steps goes in
    // while the lap stays within lapSteps; then single rooms are moved to shorten it, and
    // the rest tried again in the steps that frees.
    private static List<int> Grow(List<int> start, int[,] steps, int lapSteps)
    {
        int count = steps.GetLength(0);
        List<int> lap = new(start);
        HashSet<int> left = Enumerable.Range(0, count).Where(i => !lap.Contains(i)).ToHashSet();
        for (int round = 0; round < 3; round++)
        {
            bool grew = false;
            while (true)
            {
                (int room, int at, int added) pick = (-1, 0, int.MaxValue);
                int length = LapLength(lap, steps);
                foreach (int room in left)
                    for (int at = 0; at < lap.Count; at++)
                    {
                        int a = lap[at], b = lap[(at + 1) % lap.Count];
                        int added = lap.Count == 1 ? steps[a, room] + steps[room, a] : steps[a, room] + steps[room, b] - steps[a, b];
                        if (added < pick.added || added == pick.added && room < pick.room) pick = (room, at + 1, added);
                    }
                if (pick.room < 0 || length + pick.added > lapSteps) break;
                lap.Insert(pick.at, pick.room);
                left.Remove(pick.room);
                grew = true;
            }
            if (!Shorten(lap, steps) && !grew) break;
        }
        return lap;
    }

    // Moves single rooms to a place in the lap that shortens it, while any does.
    private static bool Shorten(List<int> lap, int[,] steps)
    {
        bool shortened = false;
        for (bool moved = true; moved && lap.Count > 3;)
        {
            moved = false;
            for (int i = 0; i < lap.Count && !moved; i++)
            {
                int n = lap.Count;
                int prev = lap[(i - 1 + n) % n], room = lap[i], next = lap[(i + 1) % n];
                long saved = (long)steps[prev, room] + steps[room, next] - steps[prev, next];
                for (int at = 0; at < n; at++)
                {
                    int x = lap[at], y = lap[(at + 1) % n];
                    if (x == room || y == room) continue;
                    long added = (long)steps[x, room] + steps[room, y] - steps[x, y];
                    if (added >= saved) continue;
                    lap.RemoveAt(i);
                    lap.Insert(lap.IndexOf(x) + 1, room);
                    moved = shortened = true;
                    break;
                }
            }
        }
        return shortened;
    }

    // Summed in long: a tried order may cross several unreachable legs.
    private static int LapLength(List<int> lap, int[,] steps)
    {
        if (lap.Count < 2) return 0;
        long length = 0;
        for (int i = 0; i < lap.Count; i++) length += steps[lap[i], lap[(i + 1) % lap.Count]];
        return (int)Math.Min(length, Unreachable);
    }

    // The nearest count of rooms from one room, in the order a loop walks them: each the
    // nearest left to the one before. distances is one search from a room to some rooms
    // (QuestRunPorts.Distances). Empty when fewer than two can be walked to.
    public static IReadOnlyList<RoomKey> Tour(RoomKey from, IReadOnlyCollection<RoomKey> rooms, int count,
        Func<RoomKey, IReadOnlyCollection<RoomKey>, IReadOnlyDictionary<RoomKey, int>> distances)
    {
        ArgumentNullException.ThrowIfNull(rooms);
        ArgumentNullException.ThrowIfNull(distances);
        HashSet<RoomKey> left = Nearest(rooms, distances(from, rooms), count).ToHashSet();
        if (left.Count < 2) return Array.Empty<RoomKey>();
        List<RoomKey> tour = new();
        for (RoomKey at = from; left.Count > 0;)
        {
            IReadOnlyDictionary<RoomKey, int> on = distances(at, left);
            RoomKey next = left.OrderBy(r => on.TryGetValue(r, out int n) ? n : int.MaxValue).ThenBy(r => r.Map).ThenBy(r => r.Room).First();
            tour.Add(next);
            left.Remove(next);
            at = next;
        }
        return tour;
    }
}
