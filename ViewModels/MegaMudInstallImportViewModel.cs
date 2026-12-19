using System.Collections.ObjectModel;
using System.Text;
using System.Text.Json;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;
using MudPlay.Game.Map.MpFile;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.ViewModels.Navigation;

namespace MudPlay.ViewModels;

// Game Data → Import MegaMUD install…: point it at a MegaMUD folder, see what it
// holds and how it meets MudPlay, untick what to leave, and import. Characters
// start ticked; MudPlay's own characters (for the GOTOs and avoided rooms) start
// unticked. Settings, GOTOs and loops go to the active game data.
public sealed partial class MegaMudInstallImportViewModel : ObservableObject, IDialogViewModel<bool>
{
    private readonly AppServices _services;
    private MegaMudInstallImporter.ScanResult? _scan;
    private MegaMudInstallImporter? _importer;
    private string? _scanSet;

    public event Action<bool>? CloseRequested;

    public MegaMudInstallImportViewModel(AppServices services, string installPath)
    {
        _services = services;
        _installPath = installPath;
        Rescan();
    }

    [ObservableProperty] private string _installPath;
    [ObservableProperty] private string _scanText = string.Empty;
    [ObservableProperty] private string _resultText = string.Empty;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _hasScan;

    [ObservableProperty] private bool _importBoards = true;
    [ObservableProperty] private bool _importSettings = true;
    [ObservableProperty] private bool _importGotos = true;
    [ObservableProperty] private bool _importLoops = true;

    public ObservableCollection<string> Boards { get; } = new();
    public ObservableCollection<PickListRow> Characters { get; } = new();
    public ObservableCollection<PickListRow> OtherCharacters { get; } = new();
    [ObservableProperty] private string _loopsText = string.Empty;
    [ObservableProperty] private string _gameDataText = string.Empty;

    // The user picks the install folder: MegaMUD can live anywhere, so the picker
    // opens at the drive it's usually on (C:\, or the Wine prefix's drive_c) and
    // leaves the folder to them. Null when the picker is cancelled.
    public static async Task<string?> PickInstallFolderAsync()
    {
        if (Avalonia.Application.Current?.ApplicationLifetime
            is not Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime { MainWindow: { } main })
            return null;
        string drive = OperatingSystem.IsWindows()
            ? @"C:\"
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".wine", "drive_c");
        FolderPickerOpenOptions options = new()
        {
            Title = "Pick the MegaMUD install folder",
            AllowMultiple = false,
        };
        if (Directory.Exists(drive) && await main.StorageProvider.TryGetFolderFromPathAsync(drive) is { } start)
            options.SuggestedStartLocation = start;
        IReadOnlyList<IStorageFolder> picked = await main.StorageProvider.OpenFolderPickerAsync(options);
        return picked.Count == 0 ? null : picked[0].Path.LocalPath;
    }

    [RelayCommand]
    private async Task BrowseAsync()
    {
        if (IsBusy || await PickInstallFolderAsync() is not { } path || IsBusy) return;
        InstallPath = path;
        Rescan();
    }

    // An import in progress works from the scan it started with: reading the folder
    // again under it would leave the ticks it reads out of step with its lists.
    [RelayCommand]
    private void Rescan()
    {
        if (IsBusy) return;
        try
        {
            ReadInstall();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            _scan = null;
            HasScan = false;
            ScanText = $"The folder couldn't be read: {ex.Message}";
            _services.Log.Error("MegaMudImport", $"reading '{InstallPath}' failed: {ex}");
        }
    }

    private void ReadInstall()
    {
        _scan = null;
        Boards.Clear();
        Characters.Clear();
        OtherCharacters.Clear();
        ResultText = string.Empty;
        HasScan = false;
        if (_services.GameData.ActiveSet is not { Length: > 0 } set)
        {
            ScanText = "No game data is active: import an .mdb first (Game Data → Import .mdb…).";
            return;
        }
        if (MegaMudInstall.Open(InstallPath.Trim()) is not { } install)
        {
            ScanText = "That isn't a MegaMUD folder: it has no Default or Chars folder.";
            return;
        }
        _importer = NewImporter(set);
        _scanSet = set;
        _scan = _importer.Scan(install);
        foreach (MegaMudInstallImporter.Board b in _scan.Boards) Boards.Add($"{b.MegaMudName} — {b.Note}");
        foreach (MegaMudInstallImporter.Character c in _scan.Characters)
            Characters.Add(new PickListRow(c.Name, c.Note) { IsChecked = c.MudPlayBbs is not null });
        foreach (ProfileRef r in _scan.OtherCharacters)
            OtherCharacters.Add(new PickListRow($"{r.Name} — on '{r.Bbs}'", string.Empty));
        LoopsText = $"{_scan.PathFiles.Count} .mp file(s) in the install. Only loops are imported (paths are refused), "
            + "and only the ones MudPlay doesn't already have.";
        GameDataText = $"Item and monster settings, GOTOs and loops go to the active game data, '{set}'.";
        ScanText = $"{_scan.Boards.Count} BBS(es), {_scan.Characters.Count} character(s)."
            + (_scan.Problems.Count > 0 ? " Problems: " + string.Join("; ", _scan.Problems) : "");
        HasScan = true;
    }

    private MegaMudInstallImporter NewImporter(string set)
    {
        AppServices s = _services;
        string? Name(string table, int n) =>
            s.GameData.GetTable(table)?.FindByNumber(n) is { } row && row.TryGetProperty("Name", out GameValue v) ? v.GetString() : null;
        return new MegaMudInstallImporter(
            s.Profile, s.Bbs, s.Resolver, s.Favorites, s.Movement, s.RoomGraph, s.Passwords,
            n => s.ItemOverlaySeed.GetOverlay(n), n => s.MonsterOverlaySeed.GetOverlay(n),
            n => Name("Items", n), n => Name("Monsters", n),
            s.GameDataSetOf, set, s.Settings.Current.DefaultGameDataSet,
            s.Log, s.WriteTerminalNotice);
    }

    [RelayCommand]
    private async Task ImportAsync()
    {
        if (_scan is not { } scan || _importer is null || IsBusy) return;
        // The scan placed everything on the game data active then.
        if (_services.GameData.ActiveSet != _scanSet)
        {
            Rescan();
            ResultText = "The active game data changed since the folder was read: it was read again. Check it, then import.";
            return;
        }
        IsBusy = true;
        try
        {
            ImportConflicts conflicts = ImportConflictDialogViewModel.Asking(_services.Dialogs);
            List<MegaMudInstallImporter.Character> chosen = scan.Characters
                .Where((c, i) => Characters[i].IsChecked).ToList();
            List<ProfileRef> others = scan.OtherCharacters.Where((r, i) => OtherCharacters[i].IsChecked).ToList();
            IReadOnlyList<string> report = await _importer.ImportAsync(scan,
                new MegaMudInstallImporter.Choices(ImportBoards, chosen, ImportSettings, ImportGotos, others),
                conflicts, PlaceAsync);
            StringBuilder text = new();
            foreach (string line in report) text.AppendLine(line);
            ResultText = text.ToString();

            if (ImportLoops && scan.PathFiles.Count > 0)
            {
                MpBatchReport loops = await ImportLoopsAsync(scan, conflicts);
                text.AppendLine("Loops: " + loops.Summary);
                ResultText = text.ToString();
            }
            _services.Log.Info("MegaMudImport", "import finished: " + ResultText.Replace(Environment.NewLine, " | "));
        }
        // What was written before the failure stays: each part saves as it goes.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            _services.Log.Error("MegaMudImport", $"import failed: {ex}");
            ResultText += (ResultText.Length > 0 ? Environment.NewLine : "")
                + $"The import stopped: {ex.Message} What it brought across before that is kept; see the program log.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task<IReadOnlyList<RoomKey?>> PlaceAsync(IReadOnlyList<(string What, string Detail)> rows)
    {
        RoomPlacementDialogViewModel place = new(
            "Place GOTOs",
            $"{rows.Count} MegaMUD GOTO(s) or avoided room(s) couldn't be found on the map. Type each one's room as map/room, or tick Skip.",
            rows, k => _services.RoomGraph.GetRoom(k)?.Name);
        return await _services.Dialogs.OpenWindowAsync<RoomPlacementDialogViewModel, IReadOnlyList<RoomKey?>>(place)
               ?? rows.Select(_ => (RoomKey?)null).ToList();
    }

    private Task<MpBatchReport> ImportLoopsAsync(MegaMudInstallImporter.ScanResult scan, ImportConflicts conflicts)
    {
        AppServices s = _services;
        // A loop's rooms are named from the Rooms.md of its own level folder, else
        // the install's Default one.
        MegaMudRoomsFile? defaults = MegaMudRoomsFile.FindBeside(Path.Combine(scan.Install.DefaultDir, "x.mp"));
        Dictionary<string, MegaMudRoomsFile?> beside = new(StringComparer.OrdinalIgnoreCase);
        MegaMudRoomsFile? RoomsMdFor(string mp)
        {
            string dir = Path.GetDirectoryName(mp) ?? string.Empty;
            if (!beside.TryGetValue(dir, out MegaMudRoomsFile? found))
                beside[dir] = found = MegaMudRoomsFile.FindBeside(mp) ?? defaults;
            return found;
        }
        MpBatchImportFlow flow = new(s.Dialogs, new MpBatchImport(s.MpImporter, s.Loops, s.Movement, s.Log),
            s.MpImporter, s.RoomGraph, s.Loops, s.Movement, s.Log, conflicts);
        return flow.RunAsync(scan.PathFiles, RoomsMdFor, _scanSet);
    }

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke(!string.IsNullOrEmpty(ResultText));
}
