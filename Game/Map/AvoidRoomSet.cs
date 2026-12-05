namespace MudPlay.Game.Map;

// A named set of rooms the walker avoids, put on and taken off together from the
// Navigation window's Avoid / stash rooms chips. Rooms lists them; an Area set instead
// avoids every way into the area of that name, worked out from the loaded game data:
// each room of the area that an exit or a teleport from outside it leads into (user,
// 2026-12-04: the avoids go on the inside of the area, so a character already in it can
// still leave by any way out). A set's rooms are avoided per character, like any other
// avoided room; the sets themselves belong to every character.
public sealed record AvoidRoomSet(string Name, IReadOnlyList<RoomKey> Rooms, string? Area = null)
{
    // The sets a client starts with, which the player may then change or delete like
    // their own (user, 2026-12-04), and put back (AvoidRoomSetStore.RestoreBuiltIns).
    public static IReadOnlyList<AvoidRoomSet> BuiltIns { get; } = new AvoidRoomSet[]
    {
        new("Silvermere toll gate", new[] { new RoomKey(1, 1381) }),
        new("Black Wasteland", Array.Empty<RoomKey>(), Area: "Black Wasteland"),
        new("Negative Power Plane", Array.Empty<RoomKey>(), Area: "Negative Power Plane"),
        // The wraith spiders, dangerous without a mage or druid in the party.
        new("Old Mines spiders", new[] { new RoomKey(15, 1605), new RoomKey(15, 1523) }),
        new("Darkwood green dragons", new[] { new RoomKey(1, 1358), new RoomKey(1, 2940) }),
    };

    // The set's rooms in the loaded game data: its own that exist there, or an area's
    // ways in. Empty when none do (another realm's map, an area this data hasn't got).
    public IReadOnlyList<RoomKey> RoomsIn(RoomGraphManager graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        return Area is { } area ? WaysInto(graph, area) : Rooms.Where(r => graph.GetRoom(r) is not null).Distinct().ToList();
    }

    // The rooms of an area (rooms named it, or "<area>, …") that an exit or a teleport
    // from a room outside it leads into, by map and room.
    public static IReadOnlyList<RoomKey> WaysInto(RoomGraphManager graph, string area)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentException.ThrowIfNullOrWhiteSpace(area);
        bool In(RoomKey key) => graph.GetRoom(key) is { } room && InArea(room.Name, area);
        SortedSet<RoomKey> entries = new(Comparer<RoomKey>.Create((a, b) => a.Map != b.Map ? a.Map.CompareTo(b.Map) : a.Room.CompareTo(b.Room)));
        foreach (Room room in graph.Rooms)
        {
            if (InArea(room.Name, area)) continue;
            foreach (RoomExit exit in room.Exits.Values)
                if (In(exit.Target)) entries.Add(exit.Target);
        }
        return entries.ToList();
    }

    private static bool InArea(string name, string area) =>
        name.Equals(area, StringComparison.OrdinalIgnoreCase) || name.StartsWith(area + ",", StringComparison.OrdinalIgnoreCase);
}
