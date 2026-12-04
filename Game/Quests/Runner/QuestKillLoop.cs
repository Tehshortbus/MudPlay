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
}
