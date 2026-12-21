using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using MudPlay.Services;

namespace MudPlay.Game.Map;

// Rooms met in play (DiscoveredRecordStore's discovered_rooms.json), put into the
// graph as they are found. The table the graph is built on is laid out once per
// set, so a room with a new key waits here, beside it, until the set is next read,
// when the Rooms table holds it; a room the graph has (one corrected, or one given
// an exit walked out of it) is replaced in place. Either way the name index takes
// it at once, so the tracker can place the character in it.
//
// The map and the route search read the graph off the UI thread while a room is
// put in on it, so the rooms waiting beside the table, and the set of rooms not yet
// visited, are concurrent.
public sealed partial class RoomGraphManager
{
    private readonly ConcurrentDictionary<RoomKey, Room> _discoveredLive = new();
    private readonly ConcurrentDictionary<RoomKey, byte> _unvisited = new();
    private readonly ConcurrentDictionary<RoomKey, byte> _discoveredNew = new();

    // A room was put into the graph, changed or taken out of it while playing: the
    // map lays itself out again.
    public event Action? DiscoveredRoomsChanged;

    // Whether the graph holds any room, those found this session included.
    public bool HoldsAnyRoom => _rooms.Count > 0 || !_discoveredLive.IsEmpty;

    // A room an exit of a discovered room leads to that hasn't been walked into yet:
    // drawn on the map as not yet known.
    public bool IsUnvisited(RoomKey key) => _unvisited.ContainsKey(key);

    // A room discovered in play, not one of the game data (nor one corrected over it):
    // the map outlines it apart.
    public bool IsDiscoveredRoom(RoomKey key) => _discoveredNew.ContainsKey(key);

    // An exit dir out of room that leads to a room that is known: in the graph, not one
    // only seen as an exit (IsUnvisited), and not only assumed to lead there.
    public bool LeadsToKnownRoom(Room room, Direction dir) =>
        room.Exits.TryGetValue(dir, out RoomExit exit) && !exit.Assumed
        && GetRoom(exit.Target) is not null && !IsUnvisited(exit.Target);

    // Put the rooms discovered rows describe into the graph, with the exits their
    // EnteredBy lists given to the rooms they leave. The rooms put in.
    public IReadOnlyList<Room> PutDiscoveredRooms(IEnumerable<JsonObject> rows)
    {
        List<Room> put = new();
        foreach (JsonObject row in rows)
        {
            if (RoomFromRow(row) is not { } room) continue;
            Replace(room);
            if (DiscoveredRecordStore.KindOf(row) == DiscoveredRecordStore.UnvisitedRoom) _unvisited[room.Key] = 0;
            else _unvisited.TryRemove(room.Key, out _);
            if (DiscoveredRecordStore.KindOf(row) == DiscoveredRecordStore.NewRoom) _discoveredNew[room.Key] = 0;
            else _discoveredNew.TryRemove(room.Key, out _);
            foreach ((RoomKey from, Direction dir, string? command) in EnteredBy(row))
                if (GetRoom(from) is { } source && !LeadsToKnownRoom(source, dir))
                    Replace(WithExit(source, dir, room.Key, command));
            put.Add(room);
        }
        Changed();
        return put;
    }

    public Room? PutDiscoveredRoom(JsonObject row) => PutDiscoveredRooms([row]) is [var room] ? room : null;

    // Take a discovered room out of the graph (a placeholder walked into a known
    // room, or numbered by the game).
    public void RemoveDiscoveredRoom(RoomKey key)
    {
        _unvisited.TryRemove(key, out _);
        _discoveredNew.TryRemove(key, out _);
        if (_discoveredLive.TryRemove(key, out Room? live)) DropFromIndexes(live);
        else if (_rooms.TryGetValue(key, out Room? held) && _rooms.Remove(key)) DropFromIndexes(held);
        else return;
        Changed();
    }

    // A step dir out of from that the game answered can't have led into into by the
    // exits drawn: from itself (the step left it), a room whose exit dir leads into
    // from, or the room from's way back leads to. In a row of rooms that look alike
    // (a run of docks) the room two back looks just like the one ahead.
    // Nor a room whose way back, walked, leads to another known room: a way back is
    // taken to lead back (user, 2026-12-20), so of two River Streets each walked north
    // to its own docks, neither is the one south of a third docks (report
    // stock-20261220-135000).
    public bool StepContradicts(Room from, Direction dir, RoomKey into) =>
        into == from.Key
        || GetRoom(into) is { } room && room.Exits.TryGetValue(dir, out RoomExit back) && back.Target == from.Key
        || from.Exits.TryGetValue(dir.Opposite(), out RoomExit behind) && behind.Target == into
        || dir.IsCardinal() && GetRoom(into) is { } arrived && arrived.Exits.TryGetValue(dir.Opposite(), out RoomExit wayBack)
            && !wayBack.Assumed && wayBack.Target != from.Key && !IsUnvisited(wayBack.Target) && GetRoom(wayBack.Target) is not null
        || NotWhereStepLeads(from, dir, into);

    // A step goes to the cell that way on the map (user, 2026-12-20), so a look-alike
    // the walked exits place elsewhere, or don't reach, isn't where it led: west of a
    // River Street is the cell south of the docks above it, not a River Street two
    // cells over (report stock-20261220-164840). A room whose way back leads into from
    // is placed by that exit and isn't judged here, nor is a step up or down, which the
    // map doesn't place.
    private bool NotWhereStepLeads(Room from, Direction dir, RoomKey into)
    {
        if (!BfsMapper.TryPlanarOffset(dir, out int dx, out int dy)) return false;
        if (GetRoom(into) is { } room && room.Exits.TryGetValue(dir.Opposite(), out RoomExit back) && back.Target == from.Key)
            return false;
        return !(PlacedByWalkedExits(from, (from.Key, dir)).TryGetValue(into, out (int X, int Y) at) && at == (dx, dy));
    }

    // A room with an exit into key, a visited one if any. An unvisited room has no
    // exits of its own, so the map is laid out from here to show where it joins.
    public RoomKey? RoomLeadingInto(RoomKey key)
    {
        RoomKey? any = null;
        foreach (Room room in Rooms)
        {
            if (room.Key == key || !room.Exits.Any(e => e.Value.Target == key)) continue;
            if (!IsUnvisited(room.Key)) return room.Key;
            any ??= room.Key;
        }
        return any;
    }

    // The rooms room faces on the map by an exit of its into an unvisited room: a known
    // room the walked exits place on the next cell that way, whose own exit back toward
    // room leads into an unvisited room too. Both unvisited rooms are likely the one
    // between them, so the two exits are likely linked.
    public IReadOnlyList<(Direction Dir, Room Facing)> FacingAcrossUnvisited(Room room)
    {
        List<(Direction, Room)> facing = [];
        Dictionary<RoomKey, (int X, int Y)>? placed = null;
        foreach ((Direction d, RoomExit exit) in room.Exits)
        {
            if (!IsUnvisited(exit.Target) || !BfsMapper.TryPlanarOffset(d, out int dx, out int dy)) continue;
            placed ??= PlacedByWalkedExits(room, (room.Key, d));
            foreach ((RoomKey key, (int x, int y)) in placed)
                if (x == dx && y == dy && GetRoom(key) is { } there
                    && there.Exits.TryGetValue(d.Opposite(), out RoomExit back) && IsUnvisited(back.Target))
                    facing.Add((d, there));
        }
        return facing;
    }

    // Where the exits walked from origin place each room, origin at (0, 0); a way back
    // assumed places as the step walked into it. Exits given by a command or into rooms
    // not visited are left out, and so is the step being judged, which is in question.
    private Dictionary<RoomKey, (int X, int Y)> PlacedByWalkedExits(Room origin, (RoomKey Room, Direction Dir) skip)
    {
        const int MaxRooms = 400;
        Dictionary<RoomKey, (int X, int Y)> placed = new() { [origin.Key] = (0, 0) };
        Queue<Room> next = new([origin]);
        while (next.Count > 0 && placed.Count < MaxRooms)
        {
            Room room = next.Dequeue();
            (int x, int y) = placed[room.Key];
            foreach ((Direction d, RoomExit exit) in room.Exits)
            {
                if ((room.Key, d) == skip || exit.TextCommands is { Count: > 0 }) continue;
                if (!BfsMapper.TryPlanarOffset(d, out int dx, out int dy)) continue;
                if (placed.ContainsKey(exit.Target) || IsUnvisited(exit.Target) || GetRoom(exit.Target) is not { } to) continue;
                placed[to.Key] = (x + dx, y + dy);
                next.Enqueue(to);
            }
        }
        return placed;
    }

    // Of the rooms a step dir out of from could have led into, the one whose way back
    // leads into from: in rooms that look alike, the room the step returns to. Null
    // when not exactly one does.
    public RoomKey? ReciprocalOf(Room from, Direction dir, IReadOnlyList<RoomKey> candidates)
    {
        List<RoomKey> back = candidates.Where(k => GetRoom(k) is { } room
            && room.Exits.TryGetValue(dir.Opposite(), out RoomExit exit) && exit.Target == from.Key).ToList();
        return back.Count == 1 ? back[0] : null;
    }

    // Give from an exit dir into to: walked, or only assumed to lead there.
    public void SetDiscoveredExit(RoomKey from, Direction dir, RoomKey to, string? command = null, bool assumed = false)
    {
        if (GetRoom(from) is not { } source) return;
        Replace(WithExit(source, dir, to, command, assumed));
        Changed();
    }

    private void Changed()
    {
        ForgetDerived();
        DiscoveredRoomsChanged?.Invoke();
    }

    private void Replace(Room room)
    {
        if (_rooms.TryGetValue(room.Key, out Room? held))
        {
            DropFromIndexes(held);
            _rooms[room.Key] = room;
        }
        else
        {
            if (_discoveredLive.TryRemove(room.Key, out Room? prior)) DropFromIndexes(prior);
            _discoveredLive[room.Key] = room;
        }
        AddToIndexes(room);
    }

    // With a command, the exit is a command exit the way the game data writes one
    // ("1/7 (Text: borrow skiff)"), so the walker sends the command to take it.
    // A teleport is filed as the graph files one for a teleport the data has: routable
    // by its command, drawn as no line, and outside the cardinal exit mask.
    private static Room WithExit(Room room, Direction dir, RoomKey to, string? command = null, bool assumed = false)
    {
        Dictionary<Direction, RoomExit> exits = new(room.Exits);
        if (dir == Direction.Teleport)
        {
            exits[dir] = new RoomExit(to, RoomExitHint.Teleport, RawHint: "discovered teleport",
                TextCommands: command is null ? null : [command]);
            return room with { Exits = RoomExitSet.From(exits) };
        }
        exits[dir] = command is not null && RoomExit.TryParseWire(DiscoveredRecordStore.Cell(to, command), out RoomExit typed)
            ? typed
            : room.Exits.TryGetValue(dir, out RoomExit old)
            ? old with { Target = to }
            : new RoomExit(to, RoomExitHint.None, null);
        exits[dir] = exits[dir] with { Assumed = assumed };
        return room with { Exits = RoomExitSet.From(exits), ExitMask = room.ExitMask | 1u << (int)dir };
    }

    // The row read the way the graph reads a row of the Rooms table.
    private Room? RoomFromRow(JsonObject row)
    {
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(new JsonArray(row.DeepClone()).ToJsonString()));
        GameTable table = GameTableReader.Read(stream);
        if (table.Rows.Count == 0) return null;
        Room? room = ReadRow(table.Rows[0], new RoomExitSet.Builder(), _cache.Strings).Room;
        return room is null ? null : WithAssumed(room, DiscoveredRecordStore.AssumedOf(row));
    }

    // The room with the exits its row lists as assumed marked so.
    private static Room WithAssumed(Room room, IReadOnlySet<Direction> assumed)
    {
        if (assumed.Count == 0) return room;
        Dictionary<Direction, RoomExit> exits = new(room.Exits);
        foreach (Direction dir in assumed)
            if (exits.TryGetValue(dir, out RoomExit exit)) exits[dir] = exit with { Assumed = true };
        return room with { Exits = RoomExitSet.From(exits) };
    }

    // At a build: the exits other rooms were walked out of into a discovered room,
    // given to those rooms when their own rows lack them.
    private void ApplyEnteredBy(GameRow[] rows)
    {
        foreach (GameRow row in rows)
        {
            if (row.TryGetProperty("Discovered", out GameValue kind) && kind.GetString() == DiscoveredRecordStore.UnvisitedRoom
                && row.TryGetProperty("Map Number", out GameValue um) && um.TryGetInt32(out int uMap)
                && row.TryGetProperty("Room Number", out GameValue ur) && ur.TryGetInt32(out int uRoom))
                _unvisited[new RoomKey(uMap, uRoom)] = 0;
            if (row.TryGetProperty("Discovered", out GameValue isNew) && isNew.GetString() == DiscoveredRecordStore.NewRoom
                && row.TryGetProperty("Map Number", out GameValue nm) && nm.TryGetInt32(out int nMap)
                && row.TryGetProperty("Room Number", out GameValue nr) && nr.TryGetInt32(out int nRoom))
            {
                RoomKey key = new(nMap, nRoom);
                _discoveredNew[key] = 0;
                if (row.TryGetProperty(DiscoveredRecordStore.AssumedColumn, out GameValue assumed)
                    && _rooms.TryGetValue(key, out Room? held))
                    _rooms[key] = WithAssumed(held, DiscoveredRecordStore.AssumedDirections(assumed.GetString()));
            }
            if (!row.TryGetProperty("EnteredBy", out GameValue value) || value.GetString() is not { } enteredBy
                || !row.TryGetProperty("Map Number", out GameValue m) || !m.TryGetInt32(out int map)
                || !row.TryGetProperty("Room Number", out GameValue r) || !r.TryGetInt32(out int number))
                continue;
            RoomKey into = new(map, number);
            foreach ((RoomKey from, Direction dir, string? command) in ParseEnteredBy(enteredBy))
                if (_rooms.TryGetValue(from, out Room? source) && !LeadsToKnownRoom(source, dir))
                    _rooms[from] = WithExit(source, dir, into, command);
        }
    }

    // A row's EnteredBy: "<map>/<room> <dir>" entries, split by semicolons, with the
    // command typed after the direction when the room was entered by one ("1/3 s
    // borrow skiff").
    internal static IEnumerable<(RoomKey From, Direction Dir, string? Command)> EnteredBy(JsonObject row) =>
        row["EnteredBy"] is JsonValue v && v.TryGetValue(out string? text) ? ParseEnteredBy(text) : [];

    // An entry names a direction as a move is typed, or "teleport".
    private static bool TryFromEntryToken(string token, out Direction dir)
    {
        if (string.Equals(token, Direction.Teleport.ToToken(), StringComparison.OrdinalIgnoreCase))
        {
            dir = Direction.Teleport;
            return true;
        }
        return DirectionExtensions.TryFromToken(token, out dir);
    }

    private static IEnumerable<(RoomKey From, Direction Dir, string? Command)> ParseEnteredBy(string text)
    {
        foreach (string entry in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = entry.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 && RoomKey.TryParseWire(parts[0], out RoomKey from)
                && TryFromEntryToken(parts[1], out Direction dir))
                yield return (from, dir, parts.Length > 2 ? string.Join(' ', parts[2..]) : null);
        }
    }
}
