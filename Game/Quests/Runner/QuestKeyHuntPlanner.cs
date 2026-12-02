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

    // gates are the still-shut gates on the walk's own route (QuestRunRoutes.Gates);
    // stepsFrom gives the steps from a room to every room the walk can reach from it as
    // things stand, so with the key not held and the door shut; keyHasCertainSource is
    // the walk's own test for a key it fetches by itself. Null when the walk needs no
    // such key: none of its gates is a door, the key is held, or the walk fetches it.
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

        foreach ((RoomKey door, _, RouteRequirement need) in gates)
        {
            if (need.Kind != RouteRequirementKind.DoorKey || need.Carried) continue;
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
        HashSet<int> dropperIds = droppers.Select(d => d.MonsterId).ToHashSet();

        List<QuestHuntLair> lairs = new();
        HashSet<RoomKey> seen = new();
        foreach (MonsterDropIndex.MonsterDrop dropper in droppers)
            foreach (RoomKey key in drops.SpawnRoomsOf(dropper.MonsterId))
            {
                if (!seen.Add(key) || !reach.ContainsKey(key) || !rank.TryGetValue(key, out int steps)) continue;
                if (roomOf(key) is not { HasLair: true } room) continue;
                RoomTooltipBuilder.ParseLairTag(room.RawLairTag!, out int? max, out IReadOnlyList<int> listed);
                int here = listed.Count(dropperIds.Contains);
                if (max is not > 0 || here == 0) continue;
                lairs.Add(new QuestHuntLair(key, max.Value, max.Value * (double)here / listed.Count, steps));
            }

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
