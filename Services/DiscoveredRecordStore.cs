using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MudPlay.Services;

// Records the game data lacks, found while playing: an item lying on a floor or
// carried that no Items row names, a monster that fought us that no Monsters row
// names. A sysop can leave both out of the database given to players, and a realm
// can be played with no database at all; either way the world is filled in as it
// is met.
//
// Each table's discovered records are a file in the set's folder beside the
// imported one (discovered_items.json beside Items.json), an array of rows in the
// imported table's own shape. GameDataCache reads the two as one table, so every
// lookup finds a discovered record as it finds an imported one, and the user edits
// it in the Game Data Browser. A row carries only what is known of it, its Number
// and Name to start with; every other column reads as blank until filled in.
//
// A discovered record's number is a placeholder from a range no database uses
// (FirstNumber up), so it can never be taken for an imported record's. It is kept
// until an import names the record, which then stands in its place (Reconcile).
//
// Every client on the set shares the files. A change is made to what is on file at
// that moment, under a hold on the file (SharedFileWrite), never written from a
// copy, and another client's change is taken in when the file's stamp moves
// (SharedFileStamp, on the heartbeat). A file that can't be read is set aside under
// another name before anything is written in its place.
public sealed partial class DiscoveredRecordStore
{
    public const string LogCategory = "Discovered";

    // Placeholder numbers start here: well above any record number a MajorMUD
    // database holds, so a later import doesn't take one of them.
    public const int FirstNumber = 900001;

    public const string ItemsTable = "Items";
    public const string MonstersTable = "Monsters";
    public static readonly IReadOnlyList<string> Tables = [ItemsTable, MonstersTable];
    // Every table a file is kept for: the two above, named records; the rooms, keyed
    // by map and room number (DiscoveredRecordStore.Rooms.cs); and the shops, told
    // apart by their room (DiscoveredRecordStore.Shops.cs).
    public static readonly IReadOnlyList<string> FiledTables = [ItemsTable, MonstersTable, RoomsTable, ShopsTable];

    private static readonly TimeSpan SlowHold = TimeSpan.FromMilliseconds(50);
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    private readonly LogService? _log;
    private readonly Func<string, string> _setDirFor;
    private readonly Dictionary<string, TableFile> _files = new(StringComparer.OrdinalIgnoreCase);
    private string? _set;

    public DiscoveredRecordStore(LogService? log = null, Func<string, string>? setDirFor = null)
    {
        _log = log;
        _setDirFor = setDirFor ?? AppPaths.GameDataSetDir;
    }

    // A table's discovered rows changed, by this client or another: the cache's
    // copy of the table and what is built from it need reading again.
    public event Action<string>? Changed;

    public string? ActiveSet => _set;

    // The file holding a table's discovered records, in setDir; null for a table
    // nothing is discovered for.
    public static string? FileFor(string setDir, string table) =>
        FileName(table) is { } name ? Path.Combine(setDir, name) : null;

    public static string? FileName(string table) =>
        string.Equals(table, ItemsTable, StringComparison.OrdinalIgnoreCase) ? "discovered_items.json"
        : string.Equals(table, MonstersTable, StringComparison.OrdinalIgnoreCase) ? "discovered_monsters.json"
        : string.Equals(table, RoomsTable, StringComparison.OrdinalIgnoreCase) ? "discovered_rooms.json"
        : string.Equals(table, ShopsTable, StringComparison.OrdinalIgnoreCase) ? "discovered_shops.json"
        : null;

    public void OnActiveSetChanged(string? setName)
    {
        _set = string.IsNullOrWhiteSpace(setName) ? null : setName;
        _files.Clear();
        if (_set is null) return;
        foreach (string table in FiledTables)
        {
            TableFile file = new(table, FileFor(_setDirFor(_set), table)!);
            _files[table] = file;
            foreach (string temp in SharedFileWrite.RemoveStaleTemps(file.Path))
                _log?.Info(LogCategory, $"removed '{temp}', left by a write that never finished");
            Read(file);
        }
        // An import into the set since it was last loaded may name what was found.
        foreach (string table in Tables)
            if (Rows(table).Count > 0 && ImportedOf(_setDirFor(_set), table) is { } imported)
                Reconcile(table, imported.Names, imported.Numbers);
        if (Rows(RoomsTable).Count > 0)
        {
            ReconcileRooms();
            AssumeWaysBack();
        }
        if (Rows(ShopsTable).Count > 0) ReconcileShops();
        int items = Rows(ItemsTable).Count, monsters = Rows(MonstersTable).Count, rooms = Rows(RoomsTable).Count,
            shops = Rows(ShopsTable).Count;
        if (items + monsters + rooms + shops > 0)
            _log?.Info(LogCategory, $"'{_set}' has {items} discovered item(s), {monsters} discovered monster(s), "
                + $"{rooms} discovered or corrected room(s) and {shops} discovered shop(s) and trainer(s).");
    }

    // The discovered rows of a table, as on file.
    public IReadOnlyList<JsonObject> Rows(string table) =>
        _files.TryGetValue(table, out TableFile? file) ? file.Rows : [];

    public bool IsDiscovered(string table, int number) =>
        _files.TryGetValue(table, out TableFile? file) && file.Rows.Any(r => NumberOf(r) == number);

    public JsonObject? Find(string table, string name) =>
        _files.TryGetValue(table, out TableFile? file) ? file.Rows.FirstOrDefault(r => SameName(r, name)) : null;

    // Re-read a file another client on the set has written. Called on the heartbeat.
    public void TakeInOutsideChanges()
    {
        foreach (TableFile file in _files.Values)
            if (file.Stamp.ChangedOutside(file.Path) && Read(file))
            {
                _log?.Debug(LogCategory, $"re-read '{file.Path}': another client on this set changed it");
                Changed?.Invoke(file.Table);
            }
    }

    // Add a record for name, given a number free of taken (the table's own numbers)
    // and of every discovered one. Null when the name is discovered already, or the
    // file can't be written.
    public int? Add(string table, string name, IReadOnlyCollection<int> taken)
    {
        string trimmed = name.Trim();
        if (trimmed.Length == 0 || !_files.TryGetValue(table, out TableFile? file)) return null;
        int? added = null;
        bool wrote = Change(file, rows =>
        {
            if (rows.Any(r => SameName(r, trimmed))) return false;
            int number = FreeNumber(rows, taken);
            rows.Add(new JsonObject { ["Number"] = number, ["Name"] = trimmed });
            added = number;
            return true;
        });
        if (!wrote || added is not int n) return null;
        _log?.Info(LogCategory, $"discovered {Singular(table)} '{trimmed}', given number {n} in '{_set}'.");
        return n;
    }

    // Set fields of a discovered record. A null value takes the field off. The
    // Number can't be changed here.
    public bool Update(string table, int number, IReadOnlyDictionary<string, JsonNode?> fields, string why = "edited")
    {
        if (!_files.TryGetValue(table, out TableFile? file)) return false;
        bool wrote = Change(file, rows =>
        {
            if (rows.FirstOrDefault(r => NumberOf(r) == number) is not { } row) return false;
            bool any = false;
            foreach ((string field, JsonNode? value) in fields)
            {
                if (string.Equals(field, "Number", StringComparison.OrdinalIgnoreCase)) continue;
                if (JsonNode.DeepEquals(row[field], value) && (value is not null || !row.ContainsKey(field))) continue;
                if (value is null) row.Remove(field);
                else row[field] = value.DeepClone();
                any = true;
            }
            return any;
        });
        if (wrote) _log?.Info(LogCategory, $"discovered {Singular(table)} #{number} {why}: {string.Join(", ", fields.Select(f => $"{f.Key} = {f.Value?.ToJsonString() ?? "(cleared)"}"))}.");
        return wrote;
    }

    public bool Remove(string table, int number)
    {
        if (!_files.TryGetValue(table, out TableFile? file)) return false;
        string? name = null;
        bool wrote = Change(file, rows =>
        {
            int at = rows.FindIndex(r => NumberOf(r) == number);
            if (at < 0) return false;
            name = NameOf(rows[at]);
            rows.RemoveAt(at);
            return true;
        });
        if (wrote) _log?.Info(LogCategory, $"discovered {Singular(table)} #{number} '{name}' removed from '{_set}'.");
        return wrote;
    }

    // Square the discovered records with the imported table: one the import names
    // now is dropped (the import's record stands for it), and one whose number the
    // import has come to use is given a free one. Returns the names dropped.
    public IReadOnlyList<string> Reconcile(string table, IReadOnlySet<string> importedNames, IReadOnlySet<int> importedNumbers)
    {
        if (!_files.TryGetValue(table, out TableFile? file)) return [];
        List<string> dropped = new();
        int renumbered = 0;
        Change(file, rows =>
        {
            dropped.Clear();
            renumbered = 0;
            for (int i = rows.Count - 1; i >= 0; i--)
                if (NameOf(rows[i]) is { } n && importedNames.Contains(n.Trim()))
                {
                    dropped.Add(n);
                    rows.RemoveAt(i);
                }
            foreach (JsonObject row in rows)
                if (NumberOf(row) is int number && importedNumbers.Contains(number))
                {
                    row["Number"] = FreeNumber(rows, importedNumbers);
                    renumbered++;
                }
            return dropped.Count > 0 || renumbered > 0;
        });
        if (dropped.Count > 0)
            _log?.Info(LogCategory, $"'{_set}' imports {dropped.Count} {table.ToLowerInvariant()} once discovered, which are dropped "
                + $"from its discovered file: {string.Join(", ", dropped)}.");
        if (renumbered > 0)
            _log?.Info(LogCategory, $"{renumbered} discovered {table.ToLowerInvariant()} in '{_set}' renumbered: the import uses their numbers.");
        dropped.Reverse();
        return dropped;
    }

    // Copy discovered records from one set's folder into another's, record by
    // record: one the destination's imported table or its discovered file already
    // names is skipped, any other is added, given a free number when its own is
    // taken there. pick names the records to take: an item or monster by its table
    // and name; rooms and shops, whose records lead to each other, as a whole table
    // (a null name).
    public static (int Added, int Skipped) Merge(string sourceDir, string destDir, Func<string, string?, bool> pick)
    {
        int added = 0, skipped = 0;
        foreach (string table in Tables)
        {
            string from = FileFor(sourceDir, table)!, to = FileFor(destDir, table)!;
            if (!File.Exists(from)) continue;
            List<JsonObject> incoming = ReadRows(from).Where(r => pick(table, NameOf(r)?.Trim())).ToList();
            if (incoming.Count == 0) continue;
            (IReadOnlySet<string> names, IReadOnlySet<int> numbers) =
                ImportedOf(destDir, table) ?? (new HashSet<string>(), new HashSet<int>());
            Directory.CreateDirectory(destDir);
            using IDisposable hold = SharedFileWrite.Hold(to, out _);
            List<JsonObject> rows = File.Exists(to) ? ReadRows(to) : new();
            foreach (JsonObject row in incoming)
            {
                string? name = NameOf(row)?.Trim();
                if (name is null || names.Contains(name) || rows.Any(r => SameName(r, name)))
                {
                    skipped++;
                    continue;
                }
                JsonObject copy = (JsonObject)row.DeepClone();
                if (NumberOf(copy) is not int n || numbers.Contains(n) || rows.Any(r => NumberOf(r) == n))
                    copy["Number"] = FreeNumber(rows, numbers);
                rows.Add(copy);
                added++;
            }
            WriteRows(to, rows);
        }
        (int roomsAdded, int roomsSkipped) = pick(RoomsTable, null) ? MergeRooms(sourceDir, destDir) : (0, 0);
        (int shopsAdded, int shopsSkipped) = pick(ShopsTable, null) ? MergeShops(sourceDir, destDir) : (0, 0);
        return (added + roomsAdded + shopsAdded, skipped + roomsSkipped + shopsSkipped);
    }

    // The discovered records a set's folder holds, as Merge's pick names them: each
    // item and monster by name, rooms and shops by table with how many there are.
    public static List<(string Table, string? Name, int Count)> RecordsIn(string setDir)
    {
        List<(string, string?, int)> records = new();
        foreach (string table in FiledTables)
        {
            string path = FileFor(setDir, table)!;
            if (!File.Exists(path)) continue;
            List<JsonObject> rows;
            try { rows = ReadRows(path); }
            catch (JsonException) { continue; }
            if (rows.Count == 0) continue;
            if (!Tables.Contains(table)) { records.Add((table, null, rows.Count)); continue; }
            foreach (string name in rows.Select(r => NameOf(r)?.Trim()).OfType<string>()
                         .Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
                records.Add((table, name, 1));
        }
        return records;
    }

    // Take the records pick names out of a set's folder once Merge has moved them;
    // a file left with nothing in it goes.
    public static void RemoveFrom(string setDir, Func<string, string?, bool> pick)
    {
        foreach (string table in FiledTables)
        {
            string path = FileFor(setDir, table)!;
            if (!File.Exists(path)) continue;
            using IDisposable hold = SharedFileWrite.Hold(path, out _);
            List<JsonObject> rows = ReadRows(path);
            List<JsonObject> kept = !Tables.Contains(table) ? (pick(table, null) ? new() : rows)
                : rows.Where(r => !pick(table, NameOf(r)?.Trim())).ToList();
            if (kept.Count == rows.Count) continue;
            if (kept.Count == 0) File.Delete(path);
            else WriteRows(path, kept);
        }
    }

    // Every number the active set's table uses, its discovered records' among them:
    // what a new record's number has to stay clear of.
    public static HashSet<int> TakenNumbers(GameDataCache gameData, string table)
    {
        HashSet<int> taken = new();
        if (gameData.GetTable(table) is not { } rows) return taken;
        foreach (GameRow row in rows.Rows)
            if (row.TryGetProperty("Number", out GameValue n) && n.TryGetInt32(out int number))
                taken.Add(number);
        return taken;
    }

    // The imported file of a table in setDir (Rooms.json, matched in any case); null with none.
    private static string? ImportedFile(string setDir, string table) =>
        Directory.Exists(setDir)
            ? Directory.EnumerateFiles(setDir, "*.json").FirstOrDefault(p =>
                string.Equals(Path.GetFileName(p), table + ".json", StringComparison.OrdinalIgnoreCase))
            : null;

    // The names and numbers of a table as imported into setDir, its discovered
    // records left out; null when the set has no imported file for it, or the file
    // can't be read.
    public static (IReadOnlySet<string> Names, IReadOnlySet<int> Numbers)? ImportedOf(string setDir, string table)
    {
        if (ImportedFile(setDir, table) is not { } path) return null;
        try
        {
            using FileStream file = File.OpenRead(path);
            GameTable read = GameTableReader.Read(file);
            HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
            HashSet<int> numbers = new();
            foreach (GameRow row in read.Rows)
            {
                if (row.TryGetProperty("Name", out GameValue name) && name.GetString()?.Trim() is { Length: > 0 } n) names.Add(n);
                if (row.TryGetProperty("Number", out GameValue number) && number.TryGetInt32(out int i)) numbers.Add(i);
            }
            return (names, numbers);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    // ----- File ---------------------------------------------------------

    private sealed class TableFile(string table, string path)
    {
        public string Table { get; } = table;
        public string Path { get; } = path;
        public List<JsonObject> Rows { get; set; } = new();
        public SharedFileStamp Stamp { get; } = new();
        public bool Unparsed { get; set; }
    }

    private bool Read(TableFile file)
    {
        try
        {
            file.Rows = File.Exists(file.Path) ? ReadRows(file.Path) : new();
            file.Stamp.Mark(file.Path);
            file.Unparsed = false;
            return true;
        }
        catch (JsonException ex)
        {
            if (!file.Unparsed)
                _log?.Warn(LogCategory, $"'{file.Path}' can't be read ({ex.Message}). It is left as it is; a record "
                    + "discovered before it reads again sets it aside under another name first, never writes over it.");
            file.Unparsed = true;
            file.Stamp.Mark(file.Path);
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log?.Warn(LogCategory, $"'{file.Path}' can't be opened ({ex.Message}).");
            return false;
        }
    }

    // Read the file again and change it under one hold, so no other client writes
    // in between; change says whether it changed anything.
    private bool Change(TableFile file, Func<List<JsonObject>, bool> change)
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file.Path)!);
            using IDisposable hold = SharedFileWrite.Hold(file.Path, out TimeSpan waited);
            if (waited > SlowHold)
                _log?.Debug(LogCategory, $"waited {waited.TotalMilliseconds:0} ms for another client's write of '{file.Path}'");
            if (!Read(file) && file.Unparsed && File.Exists(file.Path))
            {
                string aside = file.Path + ".bad";
                if (File.Exists(aside)) aside = $"{file.Path}.{DateTime.UtcNow:yyyyMMddHHmmssfff}.bad";
                File.Move(file.Path, aside);
                _log?.Warn(LogCategory, $"'{file.Path}' couldn't be read, so it was set aside as '{aside}' before "
                    + "the new record was written. Mend it and merge it back to have its records again.");
                file.Rows = new();
                file.Unparsed = false;
            }
            List<JsonObject> rows = file.Rows.Select(r => (JsonObject)r.DeepClone()).ToList();
            if (!change(rows)) return false;
            WriteRows(file.Path, rows);
            file.Rows = rows;
            file.Stamp.Mark(file.Path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log?.Warn(LogCategory, $"'{file.Path}' can't be written ({ex.Message}). Nothing was changed in it.");
            return false;
        }
        Changed?.Invoke(file.Table);
        return true;
    }

    private static List<JsonObject> ReadRows(string path)
    {
        JsonNode? root = JsonNode.Parse(File.ReadAllText(path));
        if (root is not JsonArray array) throw new JsonException("the file is not a list of records");
        return array.OfType<JsonObject>().ToList();
    }

    // Written beside the file and moved over it, so a reader sees the old list or
    // the new, never half of one.
    private static void WriteRows(string path, List<JsonObject> rows)
    {
        JsonArray array = new(rows.Select(r => (JsonNode?)r.DeepClone()).ToArray());
        string temp = SharedFileWrite.TempFor(path);
        File.WriteAllText(temp, array.ToJsonString(Indented));
        File.Move(temp, path, overwrite: true);
    }

    private static int FreeNumber(List<JsonObject> rows, IReadOnlyCollection<int> taken)
    {
        int next = FirstNumber;
        foreach (JsonObject row in rows)
            if (NumberOf(row) is int n && n >= next) next = n + 1;
        while (taken.Contains(next)) next++;
        return next;
    }

    internal static int? NumberOf(JsonObject row) =>
        row["Number"] is JsonValue v && v.TryGetValue(out int n) ? n : null;

    internal static string? NameOf(JsonObject row) =>
        row["Name"] is JsonValue v && v.TryGetValue(out string? s) ? s : null;

    private static bool SameName(JsonObject row, string name) =>
        string.Equals(NameOf(row)?.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string Singular(string table) =>
        string.Equals(table, ItemsTable, StringComparison.OrdinalIgnoreCase) ? "item" : "monster";
}
