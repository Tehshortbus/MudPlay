using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using MudPlay.Game.Map;

namespace MudPlay.Services;

// The rooms half of the store: discovered_rooms.json, rows in the Rooms table's own
// shape ("Map Number", "Room Number", "Name", an exit cell per direction), told
// apart by map and room number rather than by a Number.
//
// A row's "Discovered" field says what it is:
//   * "new" — a room the data doesn't hold, walked into;
//   * "unvisited" — a room an exit of a new room leads to that hasn't been walked
//     yet: named "?", with no exits, drawn on the map as not yet known;
//   * "corrected" — a room the data holds that the game shows differently, saved
//     whole when the user chose to update it. Read after the imported row, it
//     stands in its place.
// "Numbered": "client" marks a number the client gave (in map ClientRoomMap, from
// room 1 up: user, 2026-12-20); any other is the game's own. "EnteredBy" lists
// the exits ("<map>/<room> <dir>", split by semicolons) of other rooms that lead
// into this one when their own rows aren't ours to change; the graph adds them
// when it is built.
public sealed partial class DiscoveredRecordStore
{
    public const string RoomsTable = "Rooms";

    public const string NewRoom = "new";
    public const string UnvisitedRoom = "unvisited";
    public const string CorrectedRoom = "corrected";
    public const string UnvisitedName = "?";

    // The directions a Rooms row has an exit cell for.
    public static readonly Direction[] ExitDirections = Enum.GetValues<Direction>().Where(d => d.IsCardinal()).ToArray();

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

    public static string? KindOf(JsonObject row) =>
        row["Discovered"] is JsonValue v && v.TryGetValue(out string? s) ? s : null;

    public static bool IsClientNumbered(JsonObject row) =>
        row["Numbered"] is JsonValue v && v.TryGetValue(out string? s) && s == "client";

    public static string Cell(RoomKey key) => $"{key.Map}/{key.Room}";

    // An exit cell to key taken by typing command, as the game data writes one.
    public static string Cell(RoomKey key, string? command) =>
        command is null ? Cell(key) : $"{Cell(key)} (Text: {command})";

    // The command of a "(Text: …)" exit cell, or null.
    private static string? CommandOf(string cell)
    {
        const string Text = "(Text:";
        int at = cell.IndexOf(Text, StringComparison.OrdinalIgnoreCase);
        if (at < 0) return null;
        int close = cell.IndexOf(')', at);
        string command = (close > at ? cell[(at + Text.Length)..close] : cell[(at + Text.Length)..]).Trim();
        return command.Length > 0 ? command : null;
    }

    private static string Entry(RoomKey from, Direction dir, string? command) =>
        command is null ? $"{Cell(from)} {dir.ToToken()}" : $"{Cell(from)} {dir.ToToken()} {command}";

    public static string Column(Direction d) => d.ToToken().ToUpperInvariant();

    public JsonObject? FindRoom(RoomKey key) =>
        Rows(RoomsTable).FirstOrDefault(r => TryRoomKeyOf(r, out RoomKey k) && k == key);

    // Add the rows, each replacing the one held for its key, in one write.
    public bool PutRooms(IReadOnlyList<JsonObject> rows)
    {
        if (!_files.TryGetValue(RoomsTable, out TableFile? file)) return false;
        List<(RoomKey Key, JsonObject Row)> keyed = new();
        foreach (JsonObject row in rows)
            if (TryRoomKeyOf(row, out RoomKey key)) keyed.Add((key, row));
        if (keyed.Count == 0) return false;
        return Change(file, held =>
        {
            foreach ((RoomKey key, JsonObject row) in keyed)
            {
                held.RemoveAll(r => TryRoomKeyOf(r, out RoomKey k) && k == key);
                held.Add((JsonObject)row.DeepClone());
            }
            return true;
        });
    }

    public bool PutRoom(JsonObject row) => PutRooms([row]);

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

    // The map the client numbers the rooms it can't ask the game about in, from room 1.
    public const int ClientRoomMap = 500;

    // A client number: above every room the set's discovered rooms hold in the client's
    // map, and clear of what taken says is a room.
    public RoomKey NextPlaceholderRoom(Func<RoomKey, bool> taken) => NextClientRoom(Rows(RoomsTable), taken);

    private static RoomKey NextClientRoom(IEnumerable<JsonObject> rows, Func<RoomKey, bool> taken)
    {
        int next = 1;
        foreach (JsonObject row in rows)
            if (TryRoomKeyOf(row, out RoomKey k) && k.Map == ClientRoomMap && k.Room >= next)
                next = k.Room + 1;
        while (taken(new RoomKey(ClientRoomMap, next))) next++;
        return new RoomKey(ClientRoomMap, next);
    }

    // The game gave a client-numbered room its own number: the row and every exit
    // into it take the new key.
    public bool RenumberRoom(RoomKey from, RoomKey to)
    {
        if (!_files.TryGetValue(RoomsTable, out TableFile? file)) return false;
        bool wrote = Change(file, rows =>
        {
            if (rows.FirstOrDefault(r => TryRoomKeyOf(r, out RoomKey k) && k == from) is not { } row) return false;
            rows.RemoveAll(r => TryRoomKeyOf(r, out RoomKey k) && k == to);
            row["Map Number"] = to.Map;
            row["Room Number"] = to.Room;
            row.Remove("Numbered");
            Repoint(rows, from, to);
            return true;
        });
        if (wrote) _log?.Info(LogCategory, $"room {from}, numbered by the client, is the game's {to}.");
        if (wrote) RepointShops(from, to);
        return wrote;
    }

    // A real room (the import's, or one the game numbered): name and exits, the
    // way matching a client-numbered room against it needs them.
    public readonly record struct KnownRoom(string Name, IReadOnlyDictionary<Direction, RoomKey> Exits);

    // Match client-numbered rooms with the real rooms they are: a room entered by
    // an exit of a real room, which the real data has leading to a room of the same
    // name, is that room. It is folded into it: exits into it lead to the real
    // room, its own exits become exits of the real room's where the real data
    // lacks them, and placeholders for exits the real data has are dropped. A match
    // can make the next one (a room entered from the one just matched), so it runs
    // until nothing more matches. The keys matched, client number to real.
    public IReadOnlyList<(RoomKey Client, RoomKey Real)> MatchClientNumbered(Func<RoomKey, KnownRoom?> real)
    {
        List<(RoomKey, RoomKey)> matched = new();
        if (!_files.TryGetValue(RoomsTable, out TableFile? file)
            || !file.Rows.Any(r => IsClientNumbered(r) && KindOf(r) == NewRoom))
            return matched;
        Change(file, rows =>
        {
            matched.Clear();
            for (bool more = true; more;)
            {
                more = false;
                foreach (JsonObject row in rows.ToList())
                {
                    if (!rows.Contains(row) || !IsClientNumbered(row) || KindOf(row) != NewRoom
                        || !TryRoomKeyOf(row, out RoomKey client) || MatchOf(row, real) is not { } target)
                        continue;
                    Fold(rows, row, client, target, real);
                    matched.Add((client, target));
                    more = true;
                }
            }
            return matched.Count > 0;
        });
        foreach ((RoomKey client, RoomKey target) in matched)
        {
            _log?.Info(LogCategory, $"room {client}, numbered by the client, is {target} of the game data; folded into it.");
            RepointShops(client, target);
        }
        return matched;
    }

    // The game put us in real while we stood in the client-numbered room client:
    // fold one into the other, then match what that makes matchable.
    public bool FoldRoom(RoomKey client, RoomKey real, Func<RoomKey, KnownRoom?> known)
    {
        if (!_files.TryGetValue(RoomsTable, out TableFile? file)) return false;
        bool wrote = Change(file, rows =>
        {
            if (rows.FirstOrDefault(r => TryRoomKeyOf(r, out RoomKey k) && k == client) is not { } row) return false;
            Fold(rows, row, client, real, known);
            return true;
        });
        if (!wrote) return false;
        _log?.Info(LogCategory, $"room {client}, numbered by the client, is the game's {real}; folded into it.");
        RepointShops(client, real);
        MatchClientNumbered(known);
        return true;
    }

    private static RoomKey? MatchOf(JsonObject row, Func<RoomKey, KnownRoom?> real)
    {
        string? name = NameOf(row);
        foreach ((RoomKey from, Direction dir, _) in RoomGraphManager.EnteredBy(row))
            if (real(from) is { } source && source.Exits.TryGetValue(dir, out RoomKey target)
                && real(target) is { } there && string.Equals(there.Name, name, StringComparison.OrdinalIgnoreCase))
                return target;
        return null;
    }

    // Fold the client-numbered row into the real room target.
    private static void Fold(List<JsonObject> rows, JsonObject row, RoomKey client, RoomKey target,
        Func<RoomKey, KnownRoom?> real)
    {
        IReadOnlyDictionary<Direction, RoomKey> realExits = real(target)?.Exits ?? new Dictionary<Direction, RoomKey>();
        rows.Remove(row);
        Repoint(rows, client, target);
        foreach (Direction dir in ExitDirections)
        {
            if (row[Column(dir)] is not JsonValue v || !v.TryGetValue(out string? cell)
                || !RoomKey.TryParseWire(cell, out RoomKey to)
                || rows.FirstOrDefault(r => TryRoomKeyOf(r, out RoomKey k) && k == to) is not { } next)
                continue;
            // The real data has this exit: a placeholder for it goes; a room walked
            // into by it is matched against where the exit leads, next time round.
            if (realExits.ContainsKey(dir) && KindOf(next) == UnvisitedRoom)
            {
                rows.Remove(next);
                continue;
            }
            AddEnteredBy(next, target, dir);
        }
    }

    // Every exit and EnteredBy of rows naming from names to instead.
    private static void Repoint(List<JsonObject> rows, RoomKey from, RoomKey to)
    {
        foreach (JsonObject row in rows)
        {
            foreach (Direction dir in ExitDirections)
                if (row[Column(dir)] is JsonValue v && v.TryGetValue(out string? cell)
                    && RoomKey.TryParseWire(cell, out RoomKey k) && k == from)
                    row[Column(dir)] = Cell(to, CommandOf(cell));
            if (row["EnteredBy"] is not null)
                row["EnteredBy"] = string.Join("; ", RoomGraphManager.EnteredBy(row)
                    .Select(x => Entry(x.From == from ? to : x.From, x.Dir, x.Command)).Distinct());
        }
    }

    // Forget the rooms gone: their rows go, the ways out of them drop from every
    // EnteredBy, and an exit of a room kept that led into one leads to a room not
    // walked yet instead, drawn again when walked. A command exit into one goes with
    // it; the way is asked again when the command is next typed. Taken says what else
    // is a room. The unvisited rooms made are returned.
    public IReadOnlyList<RoomKey> ForgetRooms(IReadOnlySet<RoomKey> gone, Func<RoomKey, bool> taken)
    {
        if (!_files.TryGetValue(RoomsTable, out TableFile? file)) return [];
        List<RoomKey> made = new();
        int removed = 0;
        Change(file, rows =>
        {
            made.Clear();
            removed = rows.RemoveAll(r => TryRoomKeyOf(r, out RoomKey k) && gone.Contains(k));
            bool stripped = false;
            List<JsonObject> stubs = new();
            foreach (JsonObject row in rows)
            {
                if (row["EnteredBy"] is not null)
                {
                    List<(RoomKey From, Direction Dir, string? Command)> entries = RoomGraphManager.EnteredBy(row).ToList();
                    if (entries.RemoveAll(e => gone.Contains(e.From)) > 0)
                    {
                        if (entries.Count == 0) row.Remove("EnteredBy");
                        else row["EnteredBy"] = string.Join("; ", entries.Select(e => Entry(e.From, e.Dir, e.Command)));
                        stripped = true;
                    }
                }
                if (!TryRoomKeyOf(row, out RoomKey of)) continue;
                foreach (Direction d in ExitDirections)
                {
                    if (row[Column(d)] is not JsonValue v || !v.TryGetValue(out string? cell)
                        || !RoomKey.TryParseWire(cell.Split(' ', 2)[0], out RoomKey to) || !gone.Contains(to))
                        continue;
                    if (CommandOf(cell) is not null)
                    {
                        row.Remove(Column(d));
                        stripped = true;
                        continue;
                    }
                    RoomKey stub = NextClientRoom(rows.Concat(stubs), taken);
                    JsonObject placeholder = new()
                    {
                        ["Map Number"] = stub.Map,
                        ["Room Number"] = stub.Room,
                        ["Name"] = UnvisitedName,
                        ["Discovered"] = UnvisitedRoom,
                        ["Numbered"] = "client",
                    };
                    AddEnteredBy(placeholder, of, d);
                    stubs.Add(placeholder);
                    row[Column(d)] = Cell(stub);
                    SetAssumed(row, d, false);
                    made.Add(stub);
                }
            }
            rows.AddRange(stubs);
            return removed > 0 || stripped || stubs.Count > 0;
        });
        if (removed > 0)
            _log?.Info(LogCategory, $"{removed} room(s) forgotten from what was discovered in '{_set}': {string.Join(", ", gone.OrderBy(k => k.Map).ThenBy(k => k.Room))}"
                + (made.Count > 0 ? $"; exits into them now lead to unvisited {string.Join(", ", made)}" : "") + ".");
        return made;
    }

    public static void AddEnteredBy(JsonObject row, RoomKey from, Direction dir, string? command = null)
    {
        string entry = Entry(from, dir, command);
        List<string> entries = RoomGraphManager.EnteredBy(row).Select(x => Entry(x.From, x.Dir, x.Command)).ToList();
        if (!entries.Contains(entry)) entries.Add(entry);
        row["EnteredBy"] = string.Join("; ", entries);
    }

    // At a set load: a new room the import now holds under the same key is the
    // import's, and a client-numbered room is matched with the room it is.
    private void ReconcileRooms()
    {
        if (ImportedRooms(_setDirFor(_set!)) is not { } imported) return;
        List<string> dropped = new();
        Change(_files[RoomsTable], rows =>
        {
            dropped.Clear();
            for (int i = rows.Count - 1; i >= 0; i--)
                if (KindOf(rows[i]) == NewRoom && !IsClientNumbered(rows[i])
                    && TryRoomKeyOf(rows[i], out RoomKey key) && imported.ContainsKey(key))
                {
                    dropped.Add($"{key} {NameOf(rows[i])}");
                    rows.RemoveAt(i);
                }
            return dropped.Count > 0;
        });
        if (dropped.Count > 0)
            _log?.Info(LogCategory, $"'{_set}' imports {dropped.Count} room(s) once discovered, dropped from its "
                + $"discovered file: {string.Join(", ", dropped)}.");
        MatchClientNumbered(key => imported.TryGetValue(key, out KnownRoom room) ? room : RealDiscovered(key));
        // A room the client numbered whose number the import has come to use, for another
        // room, takes a free one.
        List<RoomKey> clashing = Rows(RoomsTable).Where(IsClientNumbered)
            .Select(r => TryRoomKeyOf(r, out RoomKey k) ? k : (RoomKey?)null)
            .OfType<RoomKey>().Where(imported.ContainsKey).ToList();
        foreach (RoomKey clash in clashing)
        {
            RoomKey free = NextPlaceholderRoom(k => imported.ContainsKey(k));
            if (RenumberRoom(clash, free))
                _log?.Info(LogCategory, $"room {clash}, numbered by the client, is {free} now: '{_set}' imports a room as {clash}.");
        }
    }

    // A discovered room the game numbered, as a real room.
    private KnownRoom? RealDiscovered(RoomKey key) =>
        FindRoom(key) is { } row && !IsClientNumbered(row) && KindOf(row) != UnvisitedRoom ? KnownOf(row) : null;

    private static KnownRoom KnownOf(JsonObject row)
    {
        Dictionary<Direction, RoomKey> exits = new();
        foreach (Direction dir in ExitDirections)
            if (row[Column(dir)] is JsonValue v && v.TryGetValue(out string? cell) && RoomKey.TryParseWire(cell, out RoomKey to))
                exits[dir] = to;
        return new KnownRoom(NameOf(row) ?? "", exits);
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
        Dictionary<RoomKey, KnownRoom> imported = ImportedRooms(destDir) ?? new();
        Directory.CreateDirectory(destDir);
        using IDisposable hold = SharedFileWrite.Hold(to, out _);
        List<JsonObject> rows = File.Exists(to) ? ReadRows(to) : new();
        int added = 0, skipped = 0;
        foreach (JsonObject row in incoming)
        {
            if (!TryRoomKeyOf(row, out RoomKey key)
                || (KindOf(row) == NewRoom && imported.ContainsKey(key))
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

    // The game data's own row for the room as imported, with no correction laid over
    // it; null when the active set imports no such room.
    public JsonObject? ImportedRoomRow(RoomKey key) => ImportedRoomRows(new HashSet<RoomKey> { key }).GetValueOrDefault(key);

    // The game data's own rows for the rooms of keys that it imports, in one read.
    public IReadOnlyDictionary<RoomKey, JsonObject> ImportedRoomRows(IReadOnlySet<RoomKey> keys)
    {
        Dictionary<RoomKey, JsonObject> found = new();
        if (keys.Count == 0 || _set is null || ImportedFile(_setDirFor(_set), RoomsTable) is not { } path) return found;
        try
        {
            using FileStream file = File.OpenRead(path);
            foreach (GameRow row in GameTableReader.Read(file).Rows)
            {
                if (!row.TryGetProperty("Map Number", out GameValue m) || !m.TryGetInt32(out int map)
                    || !row.TryGetProperty("Room Number", out GameValue r) || !r.TryGetInt32(out int room)
                    || !keys.Contains(new RoomKey(map, room)))
                    continue;
                JsonObject copy = new();
                foreach (GameField field in row.Fields) copy[field.Name] = JsonNode.Parse(field.Value.GetRawText());
                found[new RoomKey(map, room)] = copy;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _log?.Warn(LogCategory, $"'{path}' could not be read for the game data's own rooms: {ex.Message}");
        }
        return found;
    }

    // The rooms imported into setDir, by key; null with no imported Rooms file.
    private static Dictionary<RoomKey, KnownRoom>? ImportedRooms(string setDir)
    {
        if (ImportedFile(setDir, RoomsTable) is not { } path) return null;
        try
        {
            using FileStream file = File.OpenRead(path);
            Dictionary<RoomKey, KnownRoom> rooms = new();
            foreach (GameRow row in GameTableReader.Read(file).Rows)
            {
                if (!row.TryGetProperty("Map Number", out GameValue m) || !m.TryGetInt32(out int map)
                    || !row.TryGetProperty("Room Number", out GameValue r) || !r.TryGetInt32(out int room))
                    continue;
                Dictionary<Direction, RoomKey> exits = new();
                foreach (Direction dir in ExitDirections)
                    if (row.TryGetProperty(Column(dir), out GameValue cell) && cell.GetString() is { } text
                        && RoomKey.TryParseWire(text, out RoomKey to))
                        exits[dir] = to;
                string name = row.TryGetProperty("Name", out GameValue n) ? n.GetString() ?? "" : "";
                rooms[new RoomKey(map, room)] = new KnownRoom(name, exits);
            }
            return rooms;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }
}
