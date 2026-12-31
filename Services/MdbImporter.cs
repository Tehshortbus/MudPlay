using System.Data;
using System.IO;
using System.Linq;
using System.Text.Json;
using JetDatabaseReader;
using MudPlay.Game.GameData;

namespace MudPlay.Services;

// Imports every user table from a Microsoft Access .mdb / .accdb database into
// a folder of JSON files (one per table) under AppPaths.GameDataRoot. Each
// subfolder of game data/ becomes a switchable "game-data set" the
// GameDataCache can activate.
//
// Backed by AccessReader from JetDatabaseReader — a pure-managed Jet3 / Jet4 /
// ACCDB reader. No native dependencies, no OLE DB / ACE / ODBC / Wine: the same
// binary reads Jet on Windows, Linux, and macOS.
//
// "Every user table" means every table the database exposes — the importer has
// no allow-list. Access metadata tables (MSys*) and orphaned temp tables
// (names beginning with ~) are filtered out. This lets us pick up new
// MajorMUD-flavoured tables that future realm releases add without code changes.
//
// An import never works on the set in place. The source is copied first, so a
// program still writing it (Nightmare Redux, Access) can't hand over tables from two
// states of the file. The tables are written to a staging folder, checked
// (MdbImportChecks), and only then moved over the set's own — so a failed or
// cancelled import leaves the set exactly as it was, never half old and half new.
public sealed class MdbImporter
{
    // Root directory imported sets land under.
    public string GameDataRoot { get; } = AppPaths.GameDataRoot;

    // Single-line status text — connection / table being read / completion.
    public event Action<string>? OnStatusChanged;

    // Non-fatal per-table errors. The importer continues with the next table.
    public event Action<string>? OnError;

    public MdbImporter()
    {
        Directory.CreateDirectory(GameDataRoot);
    }

    // ----- Import entry point ----------------------------------------------

    // Read every user table from the .mdb / .accdb at mdbFilePath and write each
    // as {table}.json under GameDataRoot/folderName. targetSubfolder names the
    // subfolder under GameDataRoot, defaulting to the file's basename (the
    // import-conflict dialog feeds the user's chosen set name here).
    //
    // Returns an MdbImportResult carrying success, the on-disk folder name, a
    // human-readable message safe to show in a dialog, the counts, and the
    // warnings the checks raised. Counts are zero on failure paths; the message
    // field always carries enough detail to surface in the Program Log.
    public async Task<MdbImportResult> ImportAsync(
        string mdbFilePath,
        string? targetSubfolder = null,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(mdbFilePath))
            return MdbImportResult.Failure($"Database file not found: {mdbFilePath}");

        string folderName = targetSubfolder ?? Path.GetFileNameWithoutExtension(mdbFilePath);
        // The set is named after the file, and a file can be called anything: the
        // name has to be one a set can have (a plain one, or a set already there).
        if (!PathGuard.Usable(GameDataRoot, folderName))
        {
            PathGuard.Refuse("Importing a database", "game-data set name", folderName);
            return MdbImportResult.Failure(
                $"{PathGuard.Show(folderName)} can't be used as a game-data set's name: " +
                $"{PathGuard.WhyNotPlain(folderName, "set name")} Rename the file and import it again.");
        }
        string outputPath = Path.Combine(GameDataRoot, folderName);
        string staging = Path.Combine(AppPaths.MdbImportStagingDir, folderName);

        // Reader runs synchronously off the calling thread; hop to a
        // worker so the UI stays responsive during large imports.
        return await Task.Run(() => ImportCore(mdbFilePath, folderName, outputPath, staging, cancellationToken),
                              cancellationToken);
    }

    private async Task<MdbImportResult> ImportCore(
        string mdbFilePath,
        string folderName,
        string outputPath,
        string staging,
        CancellationToken cancellationToken)
    {
        try
        {
            // A staging folder left by an import the client didn't live through is
            // stale; start clean.
            if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
            Directory.CreateDirectory(staging);

            OnStatusChanged?.Invoke("Copying the database…");
            string source = await SnapshotAsync(mdbFilePath, staging, cancellationToken);
            using AccessReader reader = AccessReader.Open(source);
            return await ImportTablesAsync(reader, mdbFilePath, folderName, outputPath, staging, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return MdbImportResult.Failure("Import was cancelled.");
        }
        catch (UnauthorizedAccessException)
        {
            return MdbImportResult.Failure(
                $"Permission denied opening: {mdbFilePath}\n" +
                "Move the file to a folder where you have full read/write access.");
        }
        catch (IOException ex) when (IsFileLockIOException(ex))
        {
            return MdbImportResult.Failure(
                $"File is locked by another process: {mdbFilePath}\n" +
                "Close any program that may have it open and try again.");
        }
        catch (FileNotFoundException)
        {
            return MdbImportResult.Failure($"Database file not found: {mdbFilePath}");
        }
        catch (Exception ex)
        {
            return MdbImportResult.Failure($"Could not read database: {mdbFilePath}\n\n{ex.Message}");
        }
        finally
        {
            DeleteStaging(staging);
        }
    }

    private async Task<MdbImportResult> ImportTablesAsync(
        AccessReader reader,
        string mdbFilePath,
        string folderName,
        string outputPath,
        string staging,
        CancellationToken cancellationToken)
    {
        OnStatusChanged?.Invoke("Opened database…");

        IReadOnlyList<string> tables = FilterUserTables(reader.ListTables());
        OnStatusChanged?.Invoke($"Found {tables.Count} user tables");

        if (tables.Count == 0)
        {
            // The database opened but its catalog lists no importable game tables
            // (only Access system / application objects). Typically an .mdb that was
            // opened and saved in the Microsoft Access GUI, leaving its object catalog
            // damaged or uncompacted so the game tables are physically present but
            // detached from MSysObjects. Fail hard — never leave an empty set for the
            // caller to switch to (an empty set blanks the map / monsters / items) —
            // and surface both the fix and the reader's catalog scan for diagnosis.
            return MdbImportResult.Failure(
                $"No game tables found in: {mdbFilePath}\n\n" +
                "The database opened, but its table catalog lists no game tables — only " +
                "Microsoft Access internal objects. This usually means the .mdb was opened " +
                "and edited in Microsoft Access and its catalog is damaged, or it was never " +
                "compacted (the tables can be physically present yet unreferenced).\n\n" +
                "Fix: open the file in Access and run Database Tools → \"Compact and Repair " +
                "Database\", or re-export a fresh MDB from Nightmare Redux, then import again.\n\n" +
                "Reader catalog scan:\n" + reader.LastDiagnostics);
        }

        // The row count each table's own definition carries, to check what was read
        // against: the reader passes over a row it can't place without saying so.
        Dictionary<string, long> declaredRows = reader.GetTableStats()
            .GroupBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().RowCount, StringComparer.OrdinalIgnoreCase);

        int totalRows = 0;
        _roomCommandItems = 0;
        List<string> imported = new();
        List<string> importedTables = new();
        List<string> skipped = new();
        List<string> renamed = new();
        List<string> warnings = new();
        List<string> notes = new();
        List<string> errors = new();
        Dictionary<string, int> written = new(StringComparer.OrdinalIgnoreCase);
        HashSet<string> unreadFiles = new(StringComparer.OrdinalIgnoreCase);

        foreach (string tableName in tables)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string fileName = ImportFileName(folderName, tableName);
            if (ClientFileFor(folderName, tableName) is { } clientFile)
            {
                OnStatusChanged?.Invoke($"Importing {tableName} as {fileName}: {clientFile} is MudPlay's own file");
                renamed.Add($"{tableName} → {fileName}");
            }
            else
                OnStatusChanged?.Invoke($"Importing {tableName}…");

            TableExport? export = null;
            try
            {
                export = await ExportTableAsync(reader, tableName, fileName, staging, cancellationToken);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                // Retry this ONE table once. A malformed / truncated write or a
                // transient read hiccup usually clears on a second pass; a
                // genuinely corrupt source keeps failing and is recorded as
                // skipped. A skipped table the client needs fails the import below.
                OnStatusChanged?.Invoke($"Retrying {tableName} after error: {ex.Message}");
                try
                {
                    export = await ExportTableAsync(reader, tableName, fileName, staging, cancellationToken);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex2)
                {
                    OnError?.Invoke($"Error importing {tableName} (failed after one retry): {ex2.Message}");
                    skipped.Add($"{tableName} ({ex2.Message})");
                    unreadFiles.Add(fileName);
                }
            }
            if (export is null) continue;

            totalRows += export.Rows;
            imported.Add($"{tableName} ({export.Rows} rows)");
            importedTables.Add(tableName);
            written[fileName] = export.Rows;
            errors.AddRange(export.Errors);
            warnings.AddRange(export.Warnings);
            notes.AddRange(export.Notes);
            if (declaredRows.TryGetValue(tableName, out long declared) && declared != export.Rows)
                warnings.Add($"{tableName}: the database says {declared:N0} rows, {export.Rows:N0} were read. " +
                             "Run Compact and Repair on it in Access, or export it again, and re-import.");
        }

        if (imported.Count == 0)
        {
            // Tables were listed but every one failed to read (see the per-table
            // errors above). Same rule as the no-tables case: don't switch to a set
            // that got nothing written into it.
            return MdbImportResult.Failure(
                $"No tables could be read from: {mdbFilePath}\n\n" +
                $"All {tables.Count} table(s) failed to import:\n" +
                string.Join("\n", skipped.Select(t => "  ⚠ " + t)));
        }

        foreach (string missing in MdbImportChecks.MissingTables(importedTables))
            errors.Add($"{missing}: the table is missing or couldn't be read, and MudPlay can't work without it.");
        if (errors.Count > 0)
        {
            return MdbImportResult.Failure(
                $"Not imported: {mdbFilePath}\n\n" +
                string.Join("\n", errors.Select(e => "  ✗ " + e)) +
                (skipped.Count > 0 ? "\n\nSkipped:\n" + string.Join("\n", skipped.Select(t => "  ⚠ " + t)) : "") +
                $"\n\nThe game-data set '{folderName}' was left as it was.");
        }
        foreach (string s in skipped) warnings.Add($"Skipped {s}");

        List<string> removed = CommitStaged(staging, outputPath, AppPaths.MdbImportManifestFile(folderName),
            written, unreadFiles,
            new MdbImportManifest(Path.GetFileName(mdbFilePath), new FileInfo(mdbFilePath).Length,
                File.GetLastWriteTimeUtc(mdbFilePath), DateTime.UtcNow, written, warnings));

        string message =
            $"Import complete.\n\nImported {imported.Count} tables:\n" +
            string.Join("\n", imported.Select(t => $"  ✓ {t}"));
        if (skipped.Count > 0)
            message += $"\n\nSkipped {skipped.Count}:\n" +
                       string.Join("\n", skipped.Select(t => $"  ⚠ {t}"));
        if (renamed.Count > 0)
            message += $"\n\nImported under another file name {renamed.Count} (named like one of MudPlay's own files in the set):\n" +
                       string.Join("\n", renamed.Select(t => $"  – {t}"));
        if (removed.Count > 0)
            message += $"\n\nRemoved {removed.Count} table file(s) an earlier import wrote that this database doesn't have:\n" +
                       string.Join("\n", removed.Select(t => $"  – {t}"));
        bool hasLairs = imported.Any(t => t.StartsWith("Lairs (", StringComparison.OrdinalIgnoreCase));
        message += $"\n\nTotal rows imported: {totalRows:N0}"
                 + $"\nLairs table: {(hasLairs ? "yes" : "no")}"
                 + $"\nItems with a room-command source: {_roomCommandItems:N0}"
                 + $"\nWarnings: {warnings.Count}"
                 + $"\nOutput: {outputPath}"
                 + (notes.Count > 0 ? "\n\nAbout the data:\n" + string.Join("\n", notes.Select(n => "  – " + n)) : "");

        return new MdbImportResult(
            Success: true,
            Message: message,
            FolderName: folderName,
            TablesFound: tables.Count,
            TablesImported: imported.Count,
            TablesSkipped: skipped.Count,
            RowsImported: totalRows,
            HasLairsTable: hasLairs,
            RoomCommandItems: _roomCommandItems,
            Warnings: warnings);
    }

    // ----- Source snapshot ---------------------------------------------------

    // Copy the database into the staging folder and read from the copy. The reader
    // shares the file for writing, so read in place a database another program is
    // saving could give tables from before and after the save. A copy whose source
    // changed while it was made is taken again, once.
    internal static async Task<string> SnapshotAsync(string path, string staging, CancellationToken cancellationToken)
    {
        string copy = Path.Combine(staging, "source" + Path.GetExtension(path));
        for (int attempt = 1; ; attempt++)
        {
            (long length, DateTime written) = (new FileInfo(path).Length, File.GetLastWriteTimeUtc(path));
            await using (FileStream src = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            await using (FileStream dst = new(copy, FileMode.Create, FileAccess.Write, FileShare.None))
                await src.CopyToAsync(dst, cancellationToken);

            FileInfo after = new(path);
            if (after.Length == length && after.LastWriteTimeUtc == written) return copy;
            if (attempt == 2)
                throw new InvalidDataException(
                    "The database changed while it was being copied: another program is saving it. " +
                    "Close that program (Nightmare Redux, Access) and import again.");
        }
    }

    // ----- Commit ------------------------------------------------------------

    // Move the staged tables over the set's own, take away the table files the
    // previous import wrote that this one didn't, and record what was written.
    // Returns the files taken away. A table this import couldn't read keeps its old
    // copy, and a set imported before there was a manifest has no record of its
    // table files, so nothing is taken away from it.
    internal static List<string> CommitStaged(string staging, string setDir, string manifestPath,
        IReadOnlyDictionary<string, int> written, IReadOnlySet<string> unreadFiles, MdbImportManifest manifest)
    {
        Directory.CreateDirectory(setDir);
        foreach (string file in written.Keys)
            File.Move(Path.Combine(staging, file), Path.Combine(setDir, file), overwrite: true);

        List<string> removed = new();
        if (ReadManifest(manifestPath) is { } previous)
        {
            foreach (string old in previous.Files.Keys)
            {
                if (written.ContainsKey(old) || unreadFiles.Contains(old)
                    || PathGuard.Child(setDir, old) is not { } stale || !File.Exists(stale)) continue;
                File.Delete(stale);
                removed.Add(old);
            }
        }
        File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest, JsonOpts));
        return removed;
    }

    internal static MdbImportManifest? ReadManifest(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<MdbImportManifest>(File.ReadAllText(path)) : null;
        }
        catch (JsonException) { return null; }   // a damaged manifest only costs the stale-table sweep
        catch (IOException)   { return null; }
    }

    private void DeleteStaging(string staging)
    {
        try
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
            if (Directory.Exists(AppPaths.MdbImportStagingDir)
                && !Directory.EnumerateFileSystemEntries(AppPaths.MdbImportStagingDir).Any())
                Directory.Delete(AppPaths.MdbImportStagingDir);
        }
        catch (IOException ex)
        {
            // The next import clears it; nothing reads the staging folder in between.
            OnStatusChanged?.Invoke($"Couldn't remove the staging folder {staging}: {ex.Message}");
        }
    }

    // ----- Table enumeration -----------------------------------------------

    private static IReadOnlyList<string> FilterUserTables(IReadOnlyList<string> names)
    {
        List<string> tables = new(names.Count);
        foreach (string name in names)
        {
            if (string.IsNullOrEmpty(name)) continue;
            // MSys* are Access metadata; ~TMP* are orphaned temp tables.
            if (name.StartsWith("MSys", StringComparison.OrdinalIgnoreCase)) continue;
            if (name.StartsWith('~')) continue;
            tables.Add(name);
        }
        tables.Sort(StringComparer.OrdinalIgnoreCase);
        return tables;
    }

    // ----- Per-table export -------------------------------------------------

    // Items whose `Obtained From` carries a room-command entry, counted as the Items
    // table is written. Nothing in an export says which tool wrote it, so the entries
    // are found by being there (RoomCommandSourceParser).
    private int _roomCommandItems;

    // Warnings say the import may have lost or garbled data; notes describe the data
    // itself (stock and Paradigm exports both have exits to rooms they lack), so they
    // go to the log without turning the import red.
    private sealed record TableExport(int Rows, IReadOnlyList<string> Warnings, IReadOnlyList<string> Notes, IReadOnlyList<string> Errors);

    private async Task<TableExport> ExportTableAsync(
        AccessReader reader,
        string tableName,
        string fileName,
        string outputPath,
        CancellationToken cancellationToken)
    {
        // ReadTable returns a typed DataTable — column.DataType is the
        // CLR mapping (int / decimal / DateTime / string / byte[] / etc.).
        DataTable dt = reader.ReadTable(tableName);
        int totalRows = dt.Rows.Count;
        OnStatusChanged?.Invoke($"  {totalRows} rows");

        string[] columns = new string[dt.Columns.Count];
        for (int i = 0; i < dt.Columns.Count; i++)
            columns[i] = dt.Columns[i].ColumnName;

        List<Dictionary<string, object?>> rows = new(capacity: totalRows);
        foreach (DataRow dr in dt.Rows)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Dictionary<string, object?> row = new(columns.Length, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < columns.Length; i++)
            {
                object cell = dr[i];
                row[columns[i]] = cell is DBNull ? null : NormalizeValue(cell);
            }
            rows.Add(row);
        }

        List<string> errors = new();
        List<string> warnings = new();
        List<string> notes = new();
        IReadOnlyList<string> missingColumns = MdbImportChecks.MissingColumns(tableName, columns);
        if (missingColumns.Count > 0)
            errors.Add($"{tableName}: no {string.Join(", ", missingColumns)} column, which MudPlay reads it by.");
        // The summary names a few of each; the program log gets every one.
        if (reader.LastReadUnreadableFields is { Count: > 0 } unreadable)
        {
            List<string> cells = unreadable.Select(f => $"{RowLabel(f.Row < 0 ? null : dt.Rows[f.Row])}, {f.Column}: {f.Reason}").ToList();
            warnings.Add($"{tableName}: {cells.Count:N0} field(s) couldn't be decoded and were left empty: {Sample(cells, "; ")}");
            LogEvery(tableName, "left empty", cells);
        }
        if (MdbImportChecks.DuplicateKeys(tableName, rows) is { Count: > 0 } dupes)
        {
            warnings.Add($"{tableName}: {dupes.Count:N0} key(s) on more than one row, only one of each is used: {Sample(dupes)}");
            LogEvery(tableName, "key on more than one row", dupes);
        }
        if (tableName.Equals("Rooms", StringComparison.OrdinalIgnoreCase)
            && missingColumns.Count == 0
            && MdbImportChecks.ExitsToMissingRooms(rows) is { Count: > 0 } dangling)
        {
            notes.Add($"Rooms: {dangling.Count:N0} exit(s) lead to a room the table doesn't have: {Sample(dangling)}");
            LogEvery(tableName, "exit to a room the table doesn't have", dangling);
        }

        if (tableName.Equals("Items", StringComparison.OrdinalIgnoreCase))
            _roomCommandItems = rows.Count(r =>
                r.TryGetValue("Obtained From", out object? cell)
                && RoomCommandSourceParser.ParseCell(cell as string).Count > 0);

        string json = JsonSerializer.Serialize(rows, JsonOpts);
        string filePath = Path.Combine(outputPath, fileName);
        await File.WriteAllTextAsync(filePath, json, cancellationToken);

        // Read the file back and confirm it parses. JsonSerializer always emits
        // valid JSON, so this catches a bad WRITE — a truncated / partial file from
        // a disk-full or interrupted flush — before it ships as a table that would
        // crash (now: be dropped by) every consumer that loads it. The caller
        // retries the whole table once on this throw; a persistent failure is then
        // reported as skipped so the user is told the table is unavailable.
        if (!TableJsonParses(filePath))
            throw new InvalidDataException(
                "written JSON did not parse back — the file may be truncated (disk full / interrupted write)");

        OnStatusChanged?.Invoke($"  Wrote {rows.Count} rows -> {fileName}");
        return new TableExport(rows.Count, warnings, notes, errors);
    }

    private static string Sample(IReadOnlyList<string> items, string separator = ", ") =>
        string.Join(separator, items.Take(5)) + (items.Count > 5 ? $"{separator}and {items.Count - 5:N0} more" : "");

    // Each item a summary line could only sample, one log line apiece, so a read of
    // the program log finds every one.
    private void LogEvery(string tableName, string what, IReadOnlyList<string> items)
    {
        if (items.Count <= 5) return;
        foreach (string item in items) OnStatusChanged?.Invoke($"  {tableName}, {what}: {item}");
    }

    // A row named the way the game data names it: its Number, and its Name when it has one.
    private static string RowLabel(DataRow? row)
    {
        if (row is null) return "a row";
        string? number = Cell("Number"), name = Cell("Name");
        return number is null ? $"row {row.Table.Rows.IndexOf(row) + 1}"
            : name is null ? $"#{number}" : $"#{number} {name}";

        string? Cell(string column) =>
            row.Table.Columns.Contains(column) && row[column] is not DBNull && row[column]?.ToString() is { Length: > 0 } text
                ? text.Trim() : null;
    }

    // Round-trip check for a just-written table file: true when it re-parses as
    // JSON.
    internal static bool TableJsonParses(string filePath)
    {
        try
        {
            using JsonDocument _ = JsonDocument.Parse(File.ReadAllBytes(filePath));
            return true;
        }
        catch (JsonException) { return false; }
        catch (IOException)   { return false; }
    }

    // Marshal Jet column types to JSON-friendly primitives. Most values
    // already come through as .NET primitives; byte[] (OLE / binary
    // columns) gets base64'd so it round-trips through JSON cleanly,
    // and DateTime serializes as ISO 8601 round-trip "O" format.
    private static object? NormalizeValue(object value) => value switch
    {
        byte[] bytes => Convert.ToBase64String(bytes),
        DateTime dt => dt.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
        _ => value,
    };

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // Strip filesystem-invalid characters from a table name so it can safely
    // become a JSON filename. Internal — exposed via the test surface only.
    internal static string MakeFilesystemSafe(string name)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string safe = new(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        safe = safe.Trim();
        return string.IsNullOrEmpty(safe) ? "_unnamed" : safe;
    }

    private static string TableFileName(string tableName) => MakeFilesystemSafe(tableName) + ".json";

    // The name of the client's own file in the set that tableName's file would land on,
    // matched ignoring case as Windows and macOS do; null when it lands on none.
    internal static string? ClientFileFor(string setName, string tableName)
    {
        string fileName = TableFileName(tableName);
        return AppPaths.ClientSetFiles(setName).Select(Path.GetFileName)
            .FirstOrDefault(f => string.Equals(f, fileName, StringComparison.OrdinalIgnoreCase));
    }

    // The file a table is written to. A table named like one of the client's own files
    // takes the "Mdb" prefix instead: written under its own name it would replace the
    // client's file, which then reads the table's rows as its own (Crash-20261101-094634).
    internal static string ImportFileName(string setName, string tableName) =>
        ClientFileFor(setName, tableName) is null ? TableFileName(tableName) : RenamedPrefix + TableFileName(tableName);

    internal const string RenamedPrefix = "Mdb";

    private static bool IsFileLockIOException(IOException ex)
    {
        string lower = ex.Message.ToLowerInvariant();
        return lower.Contains("locked") ||
               lower.Contains("used by another process") ||
               lower.Contains("sharing violation");
    }
}

// What a set's last MDB import wrote (AppPaths.MdbImportManifestFile): the source
// file as it was, when, each table file with its row count, and the warnings raised.
public sealed record MdbImportManifest(
    string Source,
    long SourceBytes,
    DateTime SourceModifiedUtc,
    DateTime ImportedUtc,
    IReadOnlyDictionary<string, int> Files,
    IReadOnlyList<string> Warnings);

// Outcome of one MdbImporter.ImportAsync invocation. The caller uses the counts
// to compose status text and to recognise the MajorMUD MDB shape: 9 user tables,
// or 10 with a Lairs table; extra tables beyond that are imported but unused, not
// an error. An export may also carry room-command item sources, with or without
// the Lairs table, so the two are reported separately.
//   Success        — true when the database opened, every table the client needs
//                    was read with the columns it's read by, and the set was
//                    replaced. On failure the set is left as it was.
//   Message        — multi-line summary safe for the Program Log.
//   FolderName     — on-disk subfolder under AppPaths.GameDataRoot the JSON
//                    landed in; empty on failure.
//   TablesFound    — user tables enumerated from the MDB (MSys* + ~tmp filtered out).
//   TablesImported — tables successfully written to JSON.
//   TablesSkipped  — tables the importer attempted but a per-table error
//                    aborted (see OnError for the reasons).
//   RowsImported   — sum of rows across every imported table.
//   HasLairsTable  — the export carries the Lairs table.
//   RoomCommandItems — items whose sources include a room command.
//   Warnings       — what the checks found that the import went ahead despite:
//                    rows the reader passed over, undecodable fields, duplicate
//                    keys, skipped extra tables. What the data itself holds
//                    (exits to rooms it lacks) is noted in Message instead.
public readonly record struct MdbImportResult(
    bool   Success,
    string Message,
    string FolderName,
    int    TablesFound,
    int    TablesImported,
    int    TablesSkipped,
    int    RowsImported,
    bool   HasLairsTable,
    int    RoomCommandItems,
    IReadOnlyList<string>? Warnings = null)
{
    public int WarningCount => Warnings?.Count ?? 0;

    // Build a failure result. All counts zero, folder name empty.
    public static MdbImportResult Failure(string message)
        => new(false, message, string.Empty, 0, 0, 0, 0, false, 0);
}
