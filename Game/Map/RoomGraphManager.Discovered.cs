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
public sealed partial class RoomGraphManager
{
    private readonly Dictionary<RoomKey, Room> _discoveredLive = new();

    // Whether the graph holds any room, those found this session included.
    public bool HoldsAnyRoom => _rooms.Count > 0 || _discoveredLive.Count > 0;

    // Put the room a discovered row describes into the graph, with the exits its
    // EnteredBy lists given to the rooms they leave. The room, or null when the row
    // doesn't read as one.
    public Room? PutDiscoveredRoom(JsonObject row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (RoomFromRow(row) is not { } room) return null;
        Replace(room);
        foreach ((RoomKey from, Direction dir) in EnteredBy(row))
            if (GetRoom(from) is { } source && !LeadsSomewhere(source, dir))
                Replace(WithExit(source, dir, room.Key));
        ForgetDerived();
        return room;
    }

    // Take a room put here this session out again (a placeholder the game has since
    // given its own number).
    public void RemoveDiscoveredRoom(RoomKey key)
    {
        if (!_discoveredLive.Remove(key, out Room? room)) return;
        DropFromIndexes(room);
        ForgetDerived();
    }

    // Give from an exit dir into to.
    public void SetDiscoveredExit(RoomKey from, Direction dir, RoomKey to)
    {
        if (GetRoom(from) is not { } source) return;
        Replace(WithExit(source, dir, to));
        ForgetDerived();
    }

    // An exit dir out of room that leads to a room, not to the unknown one an exit
    // not yet walked is given.
    public static bool LeadsSomewhere(Room room, Direction dir) =>
        room.Exits.TryGetValue(dir, out RoomExit exit) && exit.Target.Room != DiscoveredRecordStore.UnknownRoom;

    private void Replace(Room room)
    {
        if (_rooms.TryGetValue(room.Key, out Room? held))
        {
            DropFromIndexes(held);
            _rooms[room.Key] = room;
        }
        else
        {
            if (_discoveredLive.Remove(room.Key, out Room? prior)) DropFromIndexes(prior);
            _discoveredLive[room.Key] = room;
        }
        AddToIndexes(room);
    }

    private static Room WithExit(Room room, Direction dir, RoomKey to)
    {
        Dictionary<Direction, RoomExit> exits = new(room.Exits);
        exits[dir] = room.Exits.TryGetValue(dir, out RoomExit old)
            ? old with { Target = to }
            : new RoomExit(to, RoomExitHint.None, null);
        return room with { Exits = RoomExitSet.From(exits), ExitMask = room.ExitMask | 1u << (int)dir };
    }

    // The row read the way the graph reads a row of the Rooms table.
    private Room? RoomFromRow(JsonObject row)
    {
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(new JsonArray(row.DeepClone()).ToJsonString()));
        GameTable table = GameTableReader.Read(stream);
        if (table.Rows.Count == 0) return null;
        return ReadRow(table.Rows[0], new RoomExitSet.Builder(), _cache.Strings).Room;
    }

    // At a build: the exits other rooms were walked out of into a discovered room,
    // given to those rooms when their own rows lack them.
    private void ApplyEnteredBy(GameRow[] rows)
    {
        foreach (GameRow row in rows)
        {
            if (!row.TryGetProperty("EnteredBy", out GameValue value) || value.GetString() is not { } enteredBy
                || !row.TryGetProperty("Map Number", out GameValue m) || !m.TryGetInt32(out int map)
                || !row.TryGetProperty("Room Number", out GameValue r) || !r.TryGetInt32(out int number))
                continue;
            RoomKey into = new(map, number);
            foreach ((RoomKey from, Direction dir) in ParseEnteredBy(enteredBy))
                if (_rooms.TryGetValue(from, out Room? source) && !LeadsSomewhere(source, dir))
                    _rooms[from] = WithExit(source, dir, into);
        }
    }

    // A row's EnteredBy: "<map>/<room> <dir>" entries, split by semicolons.
    internal static IEnumerable<(RoomKey From, Direction Dir)> EnteredBy(JsonObject row) =>
        row["EnteredBy"] is JsonValue v && v.TryGetValue(out string? text) ? ParseEnteredBy(text) : [];

    private static IEnumerable<(RoomKey From, Direction Dir)> ParseEnteredBy(string text)
    {
        foreach (string entry in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = entry.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && RoomKey.TryParseWire(parts[0], out RoomKey from)
                && DirectionExtensions.TryFromToken(parts[1], out Direction dir))
                yield return (from, dir);
        }
    }
}
