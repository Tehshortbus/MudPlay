using Avalonia.Threading;
using MudPlay.Game.Map;
using MudPlay.Game.Map.MpFile;
using MudPlay.Services;

namespace MudPlay.ViewModels.Navigation;

// Runs a batch of .mp files through MpBatchImport with the user, for the Navigation
// window's import and the MegaMUD install import alike:
//   1. loops whose start room couldn't be found are listed to place or skip;
//   2. the loops ready as they are are saved, a name already taken asked about
//      (Skip / Replace / Skip all / Replace all);
//   3. the rest are counted and listed for the user to pick which to resolve, then
//      each picked one opens in the review window, one after another.
// Every step waits on the user, and the active game data can change meanwhile. The
// loops were translated on the map of the set the batch began on, so a switch stops
// the batch rather than saving them into another set.
public sealed class MpBatchImportFlow(
    DialogService dialogs, MpBatchImport batch, MpFileImporter importer, RoomGraphManager graph,
    LoopManager loops, MovementFilter? filter, LogService? log, ImportConflicts conflicts)
{
    // set is the game data the files are for: the batch stops if another is active.
    public async Task<MpBatchReport> RunAsync(IReadOnlyList<string> files, Func<string, MegaMudRoomsFile?> roomsMdFor, string? set)
    {
        MpBatchReport report = new() { Files = files.Count };
        bool Switched()
        {
            if (set is not null && loops.SetName == set && graph.ActiveSet == set) return false;
            report.StoppedBecause = "the active game data changed";
            return true;
        }
        if (Switched()) return Finish(report);

        IReadOnlyList<KnownRoute> known = batch.KnownRoutes();
        IReadOnlyList<MpBatchItem> items = await batch.ScanAsync(files, roomsMdFor, known,
            async () => await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background));
        report.Paths = items.Count(i => i.State == MpBatchState.NotALoop);
        report.Unreadable = items.Count(i => i.State == MpBatchState.Unreadable);
        if (Switched()) return Finish(report);

        Dictionary<MpBatchItem, RoomKey> givenStarts = new();
        List<MpBatchItem> unplaced = items.Where(i => i.State == MpBatchState.NeedsStart).ToList();
        if (unplaced.Count > 0)
        {
            RoomPlacementDialogViewModel place = new(
                "Place loop start rooms",
                $"{unplaced.Count} loop(s) start in a room MudPlay couldn't find on the map. Type each one's start room as map/room, or tick Skip.",
                unplaced.Select(i => ($"{Path.GetFileName(i.Path)} — {i.Name}", StartDescription(i))),
                RoomName);
            IReadOnlyList<RoomKey?> rooms = await dialogs.OpenWindowAsync<RoomPlacementDialogViewModel, IReadOnlyList<RoomKey?>>(place)
                                            ?? unplaced.Select(_ => (RoomKey?)null).ToList();
            if (Switched()) return Finish(report);
            for (int i = 0; i < unplaced.Count; i++)
            {
                if (rooms[i] is not { } start) continue;
                givenStarts[unplaced[i]] = start;
                batch.PlaceStart(unplaced[i], start, known);
            }
        }
        report.StartsSkipped = items.Count(i => i.State == MpBatchState.NeedsStart);
        report.AlreadyHave = items.Count(i => i.State == MpBatchState.AlreadyHave);

        // Another client may have saved loops since: read the folder once, so a name
        // it took is asked about.
        loops.TakeInOutsideChanges();
        HashSet<string> savedNow = new(StringComparer.OrdinalIgnoreCase);
        foreach (MpBatchItem item in items.Where(i => i.State == MpBatchState.Ready))
        {
            string name = item.Name;
            bool replace = false;
            // Two files of the batch with one name: the later is numbered, not asked about.
            if (savedNow.Contains(name)) name = loops.NumberedName(name);
            else if (loops.Get(name) is not null)
            {
                replace = await conflicts.ReplaceAsync("loop", "Loop name taken",
                    $"MudPlay already has a loop named '{name}', with another route. Replace it with the one from {Path.GetFileName(item.Path)}?");
                if (Switched()) return Finish(report);
                if (!replace)
                {
                    report.NameSkipped++;
                    continue;
                }
            }
            if (batch.Save(item, name, replace))
            {
                savedNow.Add(name);
                report.Saved++;
            }
            else report.Failed++;
        }

        List<MpBatchItem> needReview = items.Where(i => i.State == MpBatchState.NeedsReview).ToList();
        report.NeedReview = needReview.Count;
        if (needReview.Count > 0)
        {
            PickListDialogViewModel pick = new(
                "Loops to resolve",
                $"{needReview.Count} loop(s) didn't come across cleanly. Tick the ones to resolve now: each opens in the import review, one after another. The rest are left out.",
                "Resolve",
                needReview.Select(i => ($"{i.Name}  ({Path.GetFileName(i.Path)})", i.Reason)));
            IReadOnlyList<int> chosen = await dialogs.OpenWindowAsync<PickListDialogViewModel, IReadOnlyList<int>>(pick) ?? [];
            foreach (int index in chosen)
            {
                if (Switched()) return Finish(report);
                MpBatchItem item = needReview[index];
                AppServices? app = AppServices.CurrentOrNull;
                MpImportReviewViewModel review = new(item.Path, item.File!, item.RoomsMd, importer, graph, loops, filter, log,
                    app?.MapComparison, app is null ? null : app.NavigateToRoom,
                    givenStarts.TryGetValue(item, out RoomKey start) ? start : null);
                Loop? accepted = await dialogs.OpenWindowAsync<MpImportReviewViewModel, Loop?>(review);
                if (accepted is null) continue;
                report.Reviewed++;
                if (item.Folder.Length > 0 && loops.WhyNotFolder(item.Folder) is null) loops.Move(accepted.Name, item.Folder);
            }
        }
        return Finish(report);
    }

    private MpBatchReport Finish(MpBatchReport report)
    {
        if (report.StoppedBecause is { } why) log?.Warn("MpImporter", $"batch import stopped: {why}");
        log?.Info("MpImporter", $"batch import: {report.Summary}");
        return report;
    }

    private string? RoomName(RoomKey key) => graph.GetRoom(key)?.Name;

    private static string StartDescription(MpBatchItem item)
    {
        MpLoopFile file = item.File!;
        string named = item.RoomsMd?.ByCode(file.Start.Code)?.Name is { Length: > 0 } fromRooms ? fromRooms : file.Start.Name;
        return $"Starts at {file.Start.Code} '{named}' ({file.Start.Group}); {item.Reason}.";
    }
}
