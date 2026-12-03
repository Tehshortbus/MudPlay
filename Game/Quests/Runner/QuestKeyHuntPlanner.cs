using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.Game.Quests.Runner;

// Whether a walk needs a door key it can only hunt, and where to hunt it. The walk's
// own key fetch (AppServices.QuestRouteItems) takes a key with a certain source; a key
// that only falls from monsters, at a chance, is left out there and is this planner's.
// Anomaly v1.0.4's Rhudaur: the Massive Doors south of 2/176 want the black serpent
// key (593) or 81 picklocks, and only dark monks and dark mystics drop the key, 20% a
// kill.
//
// Where: a monster's Summoned By lists every room it may turn up in, and most of those
// are rooms it only wanders into (a Group: token: the road rooms 2/44 to 2/47 for the
// dark monk). Nothing is known to stand in such a room, and nothing comes to one for
// the waiting. A lair is different (a Group(lair): token and the room's own Lair tag):
// it fills as the first character walks in and each slot comes back on the room's own
// clock after its monster dies (GAME_MECHANICS "Lair respawn timers"). So the ground is
// lairs only, the ones nearest the door the key opens, since that door is where the run
// goes next: enough of them to meet DroppersARound droppers a round, MaxLairs at most.
public static class QuestKeyHuntPlanner
{
    // A ground stops growing once a round of it meets this many droppers on average, or
    // at this many lairs: a round of the Dragon's Teeth Hills' one-slot lairs (one
    // candidate in eight a dark monk) is 24 rooms, a round of a lair that holds two
    // droppers is that lair and its neighbour.
    public const double DroppersARound = 3.0;
    public const int MaxLairs = 24;

    // gates are the still-shut gates on the walk's own route, in the order it meets them
    // (QuestRunRoutes.Gates); stepsFrom gives the steps from a room to every room the
    // walk can reach from it as things stand, so with the key not held and the door
    // shut; keyHasCertainSource is the walk's own test for a key it fetches by itself.
    // Only the first gate is looked at: one before the door has to be opened first, and
    // the ground may lie past it. Null when the walk needs no such key there: that gate
    // is no door, the key is held, or the walk fetches it.
    public static QuestKeyHunt? Plan(
        IReadOnlyList<(RoomKey Room, Direction Dir, RouteRequirement Requirement)> gates,
        MonsterDropIndex drops,
        Func<RoomKey, Room?> roomOf,
        RoomKey from,
        Func<RoomKey, IReadOnlyDictionary<RoomKey, int>> stepsFrom,
        Func<int, bool> keyHasCertainSource)
    {
        ArgumentNullException.ThrowIfNull(gates);
        ArgumentNullException.ThrowIfNull(drops);
        ArgumentNullException.ThrowIfNull(roomOf);
        ArgumentNullException.ThrowIfNull(stepsFrom);
        ArgumentNullException.ThrowIfNull(keyHasCertainSource);

        foreach ((RoomKey door, _, RouteRequirement need) in gates.Where(g => !g.Requirement.Carried).Take(1))
        {
            if (need.Kind != RouteRequirementKind.DoorKey) continue;
            foreach (int key in need.ItemIds)
            {
                if (key <= 0 || keyHasCertainSource(key)) continue;
                // A 0% slot never drops (GAME_MECHANICS "Monster drops land on the ground").
                List<MonsterDropIndex.MonsterDrop> droppers = drops.DroppersOf(key).Where(d => d.DropPercent > 0).ToList();
                if (droppers.Count == 0) continue;
                return new QuestKeyHunt(key, droppers, door, Ground(droppers, drops, roomOf, from, door, stepsFrom));
            }
        }
        return null;
    }

    // Where an item a step needs is hunted from a room: nothing certain supplies it, and
    // monsters drop it. A dropper that stands in a room of its own (the room's own
    // monster: the metallic monstrosity and its gleaming shard) or that a room's command
    // brings (`rub altar` for the dark naga) is gone to where it stands; when one of
    // those always drops the item the ground is those rooms alone. Otherwise the ground
    // is the droppers' lairs nearest the start as well, as for a key. Null when nothing
    // drops the item; an empty ground when no dropper can be walked to as things stand,
    // with the rooms they are in listed all the same (QuestKeyHunt.Beyond).
    //
    // bringersOf names the monsters whose death brings one (QuestRunPlanner.BringersOf).
    // A dropper that stands and lairs nowhere is hunted where its bringers do, at its own
    // chance: they join the hunt's droppers, marked as QuestKeyHunt.Bringers.
    public static QuestKeyHunt? PlanItem(
        int item,
        int count,
        MonsterDropIndex drops,
        ItemSourceIndex? gives,
        Func<RoomKey, Room?> roomOf,
        Func<int, IReadOnlyList<RoomKey>> placedRooms,
        RoomKey from,
        Func<RoomKey, IReadOnlyDictionary<RoomKey, int>> stepsFrom,
        Func<int, IReadOnlyList<(int Monster, string Name)>>? bringersOf = null)
    {
        ArgumentNullException.ThrowIfNull(drops);
        ArgumentNullException.ThrowIfNull(roomOf);
        ArgumentNullException.ThrowIfNull(placedRooms);
        ArgumentNullException.ThrowIfNull(stepsFrom);
        List<MonsterDropIndex.MonsterDrop> droppers = drops.DroppersOf(item).Where(d => d.DropPercent > 0).ToList();
        if (droppers.Count == 0) return null;
        List<int> bringers = new();
        if (bringersOf is not null)
            foreach (MonsterDropIndex.MonsterDrop dropper in droppers.ToList())
            {
                if (drops.SpawnRoomsOf(dropper.MonsterId).Count > 0
                    || placedRooms(dropper.MonsterId).Any(room => roomOf(room)?.Npc == dropper.MonsterId)) continue;
                foreach ((int bringer, string name) in bringersOf(dropper.MonsterId))
                {
                    if (droppers.Exists(d => d.MonsterId == bringer)) continue;
                    droppers.Add(new MonsterDropIndex.MonsterDrop(bringer, name, dropper.DropPercent));
                    bringers.Add(bringer);
                }
            }

        IReadOnlyDictionary<RoomKey, int> reach = stepsFrom(from);
        List<QuestHuntLair> stands = new();
        // Where a dropper stands that no walk leads to as things stand, surest first.
        List<(RoomKey Room, int Percent)> beyond = new();
        void Stand(RoomKey room, int percent, string? summon)
        {
            if (stands.Exists(l => l.Room == room) || beyond.Exists(b => b.Room == room)) return;
            if (reach.TryGetValue(room, out int steps))
                stands.Add(new QuestHuntLair(room, 1, percent / 100.0, steps) { Placed = true, Summon = summon, DropPercent = percent });
            else beyond.Add((room, percent));
        }
        foreach (MonsterDropIndex.MonsterDrop dropper in droppers)
            foreach (RoomKey room in placedRooms(dropper.MonsterId))
                if (roomOf(room) is { } placed && placed.Npc == dropper.MonsterId) Stand(room, dropper.DropPercent, null);
        if (gives is not null)
            foreach (SummonDropSource summon in gives.SummonDropsOf(item))
                Stand(new RoomKey(summon.Map, summon.Room), summon.DropPercent, summon.Command);
        stands.Sort(static (a, b) => a.Steps.CompareTo(b.Steps));

        List<QuestHuntLair> sure = stands.Where(l => l.Droppers >= 1.0).ToList();
        IReadOnlyList<QuestHuntLair> ground = sure.Count > 0 ? sure
            : stands.Concat(Ground(droppers, drops, roomOf, from, from, stepsFrom).Where(l => stands.All(p => p.Room != l.Room))).ToList();
        IReadOnlyList<RoomKey> unreached = ground.Count > 0 ? Array.Empty<RoomKey>()
            : beyond.OrderByDescending(b => b.Percent).Select(b => b.Room)
                .Concat(LairsOf(droppers, drops, roomOf).Select(l => l.Room)).Distinct().Take(MaxLairs).ToList();
        return new QuestKeyHunt(item, droppers, from, ground)
        {
            Count = Math.Max(1, count), ForItem = true, Beyond = unreached, Bringers = bringers,
        };
    }

    // Every lair that lists one of the droppers, with its slots, how many of them it
    // holds when full, on average, and the best chance of the item among those it lists.
    private static IEnumerable<(RoomKey Room, int Slots, double Droppers, int Percent)> LairsOf(
        IReadOnlyList<MonsterDropIndex.MonsterDrop> droppers, MonsterDropIndex drops, Func<RoomKey, Room?> roomOf)
    {
        Dictionary<int, int> percentOf = droppers.GroupBy(d => d.MonsterId).ToDictionary(g => g.Key, g => g.Max(d => d.DropPercent));
        HashSet<RoomKey> seen = new();
        foreach (MonsterDropIndex.MonsterDrop dropper in droppers)
            foreach (RoomKey key in drops.SpawnRoomsOf(dropper.MonsterId))
            {
                if (!seen.Add(key) || roomOf(key) is not { HasLair: true } room) continue;
                RoomTooltipBuilder.ParseLairTag(room.RawLairTag!, out int? max, out IReadOnlyList<int> listed);
                List<int> here = listed.Where(percentOf.ContainsKey).ToList();
                if (max is > 0 && here.Count > 0)
                    yield return (key, max.Value, max.Value * (double)here.Count / listed.Count, here.Max(id => percentOf[id]));
            }
    }

    private static IReadOnlyList<QuestHuntLair> Ground(
        IReadOnlyList<MonsterDropIndex.MonsterDrop> droppers, MonsterDropIndex drops, Func<RoomKey, Room?> roomOf,
        RoomKey from, RoomKey door, Func<RoomKey, IReadOnlyDictionary<RoomKey, int>> stepsFrom)
    {
        IReadOnlyDictionary<RoomKey, int> reach = stepsFrom(from);
        // Ranked by how far they lie from the door. With the door itself out of reach
        // (another gate before it), by how far from the start.
        IReadOnlyDictionary<RoomKey, int> rank = door.Equals(from) ? reach
            : reach.ContainsKey(door) ? stepsFrom(door)
            : reach;

        List<QuestHuntLair> lairs = new();
        foreach ((RoomKey key, int slots, double holds, int percent) in LairsOf(droppers, drops, roomOf))
            if (reach.ContainsKey(key) && rank.TryGetValue(key, out int steps))
                lairs.Add(new QuestHuntLair(key, slots, holds, steps) { DropPercent = percent });

        lairs.Sort(static (a, b) =>
        {
            int c = a.Steps.CompareTo(b.Steps);
            if (c != 0) return c;
            c = b.Droppers.CompareTo(a.Droppers);
            if (c != 0) return c;
            c = a.Room.Map.CompareTo(b.Room.Map);
            return c != 0 ? c : a.Room.Room.CompareTo(b.Room.Room);
        });

        List<QuestHuntLair> ground = new();
        double droppersARound = 0;
        foreach (QuestHuntLair lair in lairs)
        {
            if (ground.Count >= MaxLairs || (ground.Count > 0 && droppersARound >= DroppersARound)) break;
            ground.Add(lair);
            droppersARound += lair.Droppers;
        }
        return ground;
    }
}
