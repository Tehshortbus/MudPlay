using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using MudPlay.Game.Map;

namespace MudPlay.Services;

// The rooms half of the store: discovered_rooms.json, rows in the Rooms table's own
// shape ("Map Number", "Room Number", "Name", an exit cell per direction), told
// apart by map and room number rather than by a Number.
//
// A row is one of two kinds, its "Discovered" field says which:
//   * "new" — a room the data doesn't hold, met in play. Its key is the game's own
//     when the game named it (`rm`, `sys st`, the server's room data, or the exit
//     the data gives into it), else a placeholder in the map it was entered from.
//     An exit shown but not yet walked leads to UnknownRoom in its map, a room no
//     data holds, so the room still reads with every exit its display lists.
//   * "corrected" — a room the data holds that the game shows differently, saved
//     whole when the user chose to update it. Read after the imported row, it
//     stands in its place.
// "EnteredBy" lists the exits ("<map>/<room> <dir>") of other rooms walked into
// this one that their own rows lack; the graph adds them when it is built.
public sealed partial class DiscoveredRecordStore
{
    public const string RoomsTable = "Rooms";

    // The room number an exit not yet walked leads to, in its own map.
    public const int UnknownRoom = 999999;

    public const string NewRoom = "new";
    public const string CorrectedRoom = "corrected";

    public static bool TryRoomKeyOf(JsonObject row, out RoomKey key)
    {
        key = default;
        if (row["Map Number"] is not JsonValue m || !m.TryGetValue(out int map)
            || row["Room Number"] is not JsonValue r || !r.TryGetValue(out int room)
            || map <= 0 || room <= 0)
            return false;
        key = new RoomKey(map, room);
        return true;
    }

    public JsonObject? FindRoom(RoomKey key) =>
        Rows(RoomsTable).FirstOrDefault(r => TryRoomKeyOf(r, out RoomKey k) && k == key);

    // Add the row, or replace the one held for its key.
    public bool PutRoom(JsonObject row)
    {
        if (!TryRoomKeyOf(row, out RoomKey key) || !_files.TryGetValue(RoomsTable, out TableFile? file)) return false;
        bool wrote = Change(file, rows =>
        {
            rows.RemoveAll(r => TryRoomKeyOf(r, out RoomKey k) && k == key);
            rows.Add((JsonObject)row.DeepClone());
            return true;
        });
        if (wrote)
            _log?.Info(LogCategory, $"room {key} '{row["Name"]}' saved as {row["Discovered"]} in '{_set}'.");
        return wrote;
    }

    // Change the row held for key; change says whether it changed anything.
    public bool ChangeRoom(RoomKey key, Func<JsonObject, bool> change)
    {
        if (!_files.TryGetValue(RoomsTable, out TableFile? file)) return false;
        return Change(file, rows =>
            rows.FirstOrDefault(r => TryRoomKeyOf(r, out RoomKey k) && k == key) is { } row && change(row));
    }

    public bool RemoveRoom(RoomKey key)
    {
        if (!_files.TryGetValue(RoomsTable, out TableFile? file)) return false;
        bool wrote = Change(file, rows => rows.RemoveAll(r => TryRoomKeyOf(r, out RoomKey k) && k == key) > 0);
        if (wrote) _log?.Info(LogCategory, $"room {key} removed from what was discovered in '{_set}'.");
        return wrote;
    }

    // A placeholder room number in map: above FirstNumber, and above every room the
    // set's discovered rooms hold there, clear of what taken says is a room.
    public RoomKey NextPlaceholderRoom(int map, Func<RoomKey, bool> taken)
    {
        int next = FirstNumber;
        foreach (JsonObject row in Rows(RoomsTable))
            if (TryRoomKeyOf(row, out RoomKey k) && k.Map == map && k.Room >= next && k.Room != UnknownRoom)
                next = k.Room + 1;
        while (taken(new RoomKey(map, next)) || next == UnknownRoom) next++;
        return new RoomKey(map, next);
    }

    // A new room the import now holds under the same key is the import's.
    private void ReconcileRooms()
    {
        if (ImportedRoomKeys(_setDirFor(_set!)) is not { } imported) return;
        List<string> dropped = new();
        Change(_files[RoomsTable], rows =>
        {
            dropped.Clear();
            for (int i = rows.Count - 1; i >= 0; i--)
                if (Kind(rows[i]) == NewRoom && TryRoomKeyOf(rows[i], out RoomKey key) && imported.Contains(key))
                {
                    dropped.Add($"{key} {NameOf(rows[i])}");
                    rows.RemoveAt(i);
                }
            return dropped.Count > 0;
        });
        if (dropped.Count > 0)
            _log?.Info(LogCategory, $"'{_set}' imports {dropped.Count} room(s) once discovered, dropped from its "
                + $"discovered file: {string.Join(", ", dropped)}.");
    }

    // Rooms carried to another set: one the destination's data or its discovered
    // file already holds under that key is left out. A room isn't renumbered: the
    // exits of other rooms name it by its key.
    private static (int Added, int Skipped) MergeRooms(string sourceDir, string destDir)
    {
        string from = FileFor(sourceDir, RoomsTable)!, to = FileFor(destDir, RoomsTable)!;
        if (!File.Exists(from)) return (0, 0);
        List<JsonObject> incoming = ReadRows(from);
        if (incoming.Count == 0) return (0, 0);
        HashSet<RoomKey> imported = ImportedRoomKeys(destDir) ?? new();
        Directory.CreateDirectory(destDir);
        using IDisposable hold = SharedFileWrite.Hold(to, out _);
        List<JsonObject> rows = File.Exists(to) ? ReadRows(to) : new();
        int added = 0, skipped = 0;
        foreach (JsonObject row in incoming)
        {
            if (!TryRoomKeyOf(row, out RoomKey key)
                || (Kind(row) == NewRoom && imported.Contains(key))
                || rows.Any(r => TryRoomKeyOf(r, out RoomKey k) && k == key))
            {
                skipped++;
                continue;
            }
            rows.Add((JsonObject)row.DeepClone());
            added++;
        }
        WriteRows(to, rows);
        return (added, skipped);
    }

    // The keys of the rooms imported into setDir; null with no imported Rooms file.
    private static HashSet<RoomKey>? ImportedRoomKeys(string setDir)
    {
        string? path = Directory.Exists(setDir)
            ? Directory.EnumerateFiles(setDir, "*.json").FirstOrDefault(p =>
                string.Equals(Path.GetFileName(p), RoomsTable + ".json", StringComparison.OrdinalIgnoreCase))
            : null;
        if (path is null) return null;
        try
        {
            using FileStream file = File.OpenRead(path);
            HashSet<RoomKey> keys = new();
            foreach (GameRow row in GameTableReader.Read(file).Rows)
                if (row.TryGetProperty("Map Number", out GameValue m) && m.TryGetInt32(out int map)
                    && row.TryGetProperty("Room Number", out GameValue r) && r.TryGetInt32(out int room))
                    keys.Add(new RoomKey(map, room));
            return keys;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static string? Kind(JsonObject row) =>
        row["Discovered"] is JsonValue v && v.TryGetValue(out string? s) ? s : null;
}
