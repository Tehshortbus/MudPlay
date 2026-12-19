using MudPlay.Services;

namespace MudPlay.Game.Map.MpFile;

// Imports many MegaMUD .mp files at once, for the MegaMUD install import and the
// Navigation window's import. Each file is sorted before anything is saved:
//   * a path (its start and end rooms differ) is refused: only loops are imported;
//   * a loop whose route MudPlay already has (a loop on this game data, or one
//     shipped with MudPlay for its realm, the user's copy deleted or not) is left;
//   * a loop whose start room can't be found on the map waits for the user to
//     give it one or skip it;
//   * a loop that translated whole, closes on its start, matches the recording at
//     every room and walks end to end is ready to save as it is;
//   * any other loop goes to the review window, one at a time, for the user to fix.
public sealed class MpBatchImport
{
    // Rooms two routes share, as a part of all the rooms either visits, from which
    // they're the same loop. MegaMUD's own loops and the ones shipped from them come
    // out at 1.0; a loop the game since changed by a room or two stays over this.
    private const double SameRouteShare = 0.8;

    private readonly MpFileImporter _importer;
    private readonly LoopManager _loops;
    private readonly MovementFilter? _filter;
    private readonly LogService? _log;

    public MpBatchImport(MpFileImporter importer, LoopManager loops, MovementFilter? filter, LogService? log)
    {
        ArgumentNullException.ThrowIfNull(importer);
        ArgumentNullException.ThrowIfNull(loops);
        _importer = importer;
        _loops = loops;
        _filter = filter;
        _log = log;
    }

    // A folder the user picks can be a whole drive: one it may not open (a drive's
    // System Volume Information) is passed over rather than ending the search.
    private static readonly EnumerationOptions AllMpFiles = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        MatchCasing = MatchCasing.CaseInsensitive,
        AttributesToSkip = FileAttributes.System,
    };

    // Every .mp file under each path: a file as given, a folder searched with its
    // subfolders. In order, each file once. It walks the disk, so off the UI thread.
    public static IReadOnlyList<string> Files(IEnumerable<string> paths)
    {
        List<string> files = new();
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        foreach (string p in paths)
        {
            IEnumerable<string> found = Directory.Exists(p)
                ? Directory.EnumerateFiles(p, "*.mp", AllMpFiles)
                    .Where(f => string.Equals(Path.GetExtension(f), ".mp", StringComparison.OrdinalIgnoreCase))
                    .Order(StringComparer.OrdinalIgnoreCase)
                : File.Exists(p) ? [p] : [];
            foreach (string f in found)
                if (seen.Add(Path.GetFullPath(f))) files.Add(f);
        }
        return files;
    }

    // The routes MudPlay already has: the loops on the active game data, and the
    // ones it ships for the set's realm.
    public IReadOnlyList<KnownRoute> KnownRoutes()
    {
        List<KnownRoute> known = _loops.Loops.Select(l => new KnownRoute(l.Name, Rooms(l.Waypoints))).ToList();
        if (_loops.SetName is { } set)
        {
            string shipped = Path.Combine(AppPaths.BundledNavSeedDir(GameDataRealm.Resolve(set)), "Loops");
            if (Directory.Exists(shipped))
                foreach (string f in Directory.EnumerateFiles(shipped, "*" + LoopManager.LoopFileSuffix, SearchOption.AllDirectories))
                    if (_loops.LoadFile(f) is { } loop)
                        known.Add(new KnownRoute(loop.Name + " (shipped with MudPlay)", Rooms(loop.Waypoints)));
        }
        return known;
    }

    // Read and sort the files. roomsMdFor gives the Rooms.md to place a file's rooms
    // with (the one beside it, or the install's). The map, the loops and the avoided
    // rooms are the UI thread's alone (GMCP and a set switch change them there), so
    // the scan runs on it and hands it back through breathe every few dozen
    // milliseconds, to keep the client responsive through an install's hundreds.
    public async Task<IReadOnlyList<MpBatchItem>> ScanAsync(IReadOnlyList<string> files,
        Func<string, MegaMudRoomsFile?> roomsMdFor, IReadOnlyList<KnownRoute> known, Func<Task> breathe)
    {
        ArgumentNullException.ThrowIfNull(breathe);
        List<MpBatchItem> items = new();
        System.Diagnostics.Stopwatch since = System.Diagnostics.Stopwatch.StartNew();
        foreach (string path in files)
        {
            if (since.ElapsedMilliseconds >= 40)
            {
                await breathe();
                since.Restart();
            }
            MpLoopFile file;
            MegaMudRoomsFile? roomsMd;
            try
            {
                file = MpFileParser.ParseFile(path);
                roomsMd = roomsMdFor(path);
            }
            catch (Exception ex) when (ex is MpFileFormatException or IOException or UnauthorizedAccessException)
            {
                items.Add(new MpBatchItem(path, null, null) { State = MpBatchState.Unreadable, Reason = ex.Message });
                continue;
            }
            MpBatchItem item = new(path, file, roomsMd)
            {
                Name = MpFileImporter.LoopName(file, path),
                Folder = file.Start.Group.Trim(),
            };
            items.Add(item);
            if (!file.IsLoop)
            {
                item.State = MpBatchState.NotALoop;
                item.Reason = "a path, not a loop: it ends in another room than it starts";
                item.Release();
                continue;
            }
            IReadOnlyList<MpTranslation> candidates = _importer.TranslateCandidates(file, roomsMd);
            if (candidates.Count == 0)
            {
                item.State = MpBatchState.NeedsStart;
                item.Reason = "no room on the map matches its start room";
                continue;
            }
            Classify(item, candidates[0], known);
        }
        _log?.Info("MpImporter", $"batch of {items.Count} file(s): " + string.Join(", ",
            items.GroupBy(i => i.State).Select(g => $"{g.Count()} {g.Key}")));
        return items;
    }

    // Translate a loop from the start room the user gave it and sort it again.
    public void PlaceStart(MpBatchItem item, RoomKey start, IReadOnlyList<KnownRoute> known)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.File is null) return;
        Classify(item, _importer.Translate(item.File, start, null, item.RoomsMd), known);
        _log?.Info("MpImporter", $"{Path.GetFileName(item.Path)}: start set to {start} — {item.State}, {item.Reason}");
    }

    private void Classify(MpBatchItem item, MpTranslation t, IReadOnlyList<KnownRoute> known)
    {
        MpLoopFile file = item.File!;
        item.Translation = t;
        List<LoopWaypoint> waypoints = MpFileImporter.Waypoints(t.Rows.Select(r =>
            r.Room is { } k ? MpFileImporter.DefaultWaypoint(file.Steps[r.Index], k, r.PassageKnown) : null));
        item.Waypoints = waypoints;

        HashSet<RoomKey> rooms = Rooms(waypoints);
        if (rooms.Count > 0 && known.FirstOrDefault(k => Share(rooms, k.Rooms) >= SameRouteShare) is { } same)
        {
            item.State = MpBatchState.AlreadyHave;
            item.Reason = $"MudPlay already has it: '{same.Name}'";
            item.Release();
            return;
        }

        List<string> wrong = new();
        if (t.Blanks > 0 || t.Drift > 0 || !t.Closes) wrong.Add(t.Summary);
        if (file.Problems.Count > 0) wrong.Add($"{file.Problems.Count} problem(s) reading the file");
        if (waypoints.Count < 2) wrong.Add("fewer than two rooms");
        else if (_loops.ExpandWaypoints(waypoints, _filter).UnreachableSegments.Count is > 0 and var cut)
            wrong.Add($"{cut} leg(s) MudPlay can't walk");
        item.State = wrong.Count == 0 ? MpBatchState.Ready : MpBatchState.NeedsReview;
        item.Reason = wrong.Count == 0 ? t.Summary : string.Join("; ", wrong);
    }

    // Save a ready loop under name. A loop already of that name is saved over, so a
    // refused or failed write leaves it as it was, and its favourite and run settings
    // stay with the name. A MegaMUD group that can't be a folder here puts the loop at
    // the top instead. MegaMUD's stash points go to the loaded character, as the
    // review window adds them. False when it wasn't saved.
    public bool Save(MpBatchItem item, string name, bool replace)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.File is null || item.Waypoints is not { Count: >= 2 } waypoints) return false;
        string folder = item.Folder;
        if (_loops.WhyNotFolder(folder) is { } whyNot)
        {
            _log?.Warn("MpImporter", $"{Path.GetFileName(item.Path)}: group '{folder}' can't be a loop folder ({whyNot}); saved at the top");
            folder = string.Empty;
        }
        Loop loop = new(name, waypoints) { Notes = MpFileImporter.Notes(item.File), Folder = folder };
        if (!_loops.Save(loop))
        {
            _log?.Warn("MpImporter", $"{Path.GetFileName(item.Path)}: '{name}' wasn't saved");
            return false;
        }
        if (_filter is not null && item.Translation is { } t)
            foreach (MpTranslatedRow row in t.Rows)
                if (row.Room is { } k && item.File.Steps[row.Index].Flags.HasFlag(MpStepFlags.Stash) && !_filter.IsStash(k))
                    _filter.MarkStash(k);
        _log?.Info("MpImporter", $"imported {Path.GetFileName(item.Path)} as '{name}' ({waypoints.Count} rooms)"
            + (replace ? ", replacing the loop of that name" : ""));
        item.Release();
        return true;
    }

    private static HashSet<RoomKey> Rooms(IEnumerable<LoopWaypoint> waypoints) =>
        waypoints.Select(w => w.Key).Where(k => !k.Equals(default(RoomKey))).ToHashSet();

    private static double Share(HashSet<RoomKey> a, IReadOnlySet<RoomKey> b)
    {
        if (b.Count == 0) return 0;
        int both = a.Count(b.Contains);
        return (double)both / (a.Count + b.Count - both);
    }
}
