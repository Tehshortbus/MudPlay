using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.Game.Quests.Runner;

// Whether a walk needs a door key it can only hunt, and where to hunt it. The walk's
// own key fetch (AppServices.QuestRouteItems) takes a key with a certain source; a key
// that only falls from monsters, at a chance, is left out there and is this planner's.
// Anomaly v1.0.4's Rhudaur: the Massive Doors south of 2/176 want the black serpent
// key (593) or 81 picklocks, and only dark monks and dark mystics drop the key, 20% a
// kill.
public static class QuestKeyHuntPlanner
{
    // route is RouteChoicePlanner.Evaluate's answer for the walk; reachable gives the
    // steps to every room the walk can reach from its start as things stand;
    // keyHasCertainSource is the walk's own test for a key it fetches by itself. Null
    // when the walk needs no such key: a gate-free way exists, the key is held, or the
    // walk fetches it.
    public static QuestKeyHunt? Plan(RouteChoice? route, MonsterDropIndex drops,
        Func<IReadOnlyDictionary<RoomKey, int>> reachable, Func<int, bool> keyHasCertainSource)
    {
        ArgumentNullException.ThrowIfNull(drops);
        ArgumentNullException.ThrowIfNull(reachable);
        ArgumentNullException.ThrowIfNull(keyHasCertainSource);
        if (route is not { HasFreeRoute: false }) return null;

        foreach (RouteRequirement need in route.Requirements)
        {
            if (need.Kind != RouteRequirementKind.DoorKey || need.Carried) continue;
            foreach (int key in need.ItemIds)
            {
                if (key <= 0 || keyHasCertainSource(key)) continue;
                // A 0% slot never drops (GAME_MECHANICS "Monster drops land on the ground").
                List<MonsterDropIndex.MonsterDrop> droppers = drops.DroppersOf(key).Where(d => d.DropPercent > 0).ToList();
                if (droppers.Count == 0) continue;
                List<MonsterDropSpawn> spawns = droppers
                    .SelectMany(d => drops.SpawnRoomsOf(d.MonsterId)
                        .Select(room => new MonsterDropSpawn(room, d.MonsterId, d.MonsterName, d.DropPercent)))
                    .ToList();
                return new QuestKeyHunt(key, droppers, MonsterDropRouter.RankReachableSpawns(spawns, reachable()));
            }
        }
        return null;
    }
}
