using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.ViewModels.Navigation;
using MudPlay.Views;
using MudPlay.Views.CharacterWorkshop;

namespace MudPlay.ViewModels.CharacterWorkshop;

// ROOMBA section — Roomba Mode's control surface. Lists the character's labeled
// gang-house rooms one row per sort rule (add via the map's "Toggle: Roomba Room"
// right-click or this tab's Add Room box; this tab edits + removes rules and
// starts/stops the sweep) with a live per-room Status, a phase readout, and a
// double-click room-inventory view.
// The per-move record + end-of-run summary live in the separate Roomba Log window.
public sealed partial class GhManagementSectionViewModel : WorkshopSectionViewModel
{
    private readonly GhRoomLabelStore _labels;
    private readonly GhSweepManager _sweep;
    private readonly RoomGraphManager _roomGraph;
    private readonly GhItemLocationStore _items;
    private readonly GhManagedRoomStore _managed;
    private Control? _view;
    private RoombaLogWindow? _logWindow;
    private RoombaMasterListWindow? _masterListWindow;
    // The grid's highlighted rows, pushed over from the view — what Edit / Remove act on.
    private readonly List<GhRoomLabelRowViewModel> _selectedRows = new();
    // Re-entry guard for the Actively-Manage sibling sync below.
    private bool _syncingManage;

    public const string SectionId = "ghmanagement";
    public override string Id => SectionId;
    public override string Title => "Roomba";
    public override Control View => _view ??= new GhManagementSectionView { DataContext = this };

    public ObservableCollection<GhRoomLabelRowViewModel> Rooms { get; } = new();

    [ObservableProperty] private string _phaseText = "Idle";
    // Start was pressed with NO room set to Actively Manage. Replaces the "Idle"
    // phase label with a red "Select rooms to actively manage" prompt (see the view)
    // so it's obvious why nothing happened. Cleared when a room is checked or a
    // sweep actually starts.
    [ObservableProperty] private bool _startBlockedNoRooms;
    // A refused Start's reason (null = none), shown as a warning line on the tab so
    // clicking Start with too few labeled rooms (etc.) isn't a silent no-op.
    [ObservableProperty] private string? _startHint;

    // True when a sweep stopped with work left, so Resume can carry on from its
    // queue instead of re-walking the whole circuit to rediscover it.
    [ObservableProperty] private bool _canResume;

    // What Resume would pick up, shown beside the button so it's clear what's
    // being carried over rather than a bare enabled button.
    [ObservableProperty] private string? _resumeHint;
    // One-line "sweep finished" banner set from the SweepCompleted report; cleared
    // when the next sweep starts.
    [ObservableProperty] private string? _completionSummary;
    // The sweep the banner reports ended before it was done.
    private bool _lastSweepStopped;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SearchesEditable))]
    [NotifyPropertyChangedFor(nameof(CanEditSelection))]
    [NotifyPropertyChangedFor(nameof(CanRemoveSelection))]
    private bool _isRunning;

    // Edit takes exactly one row (it opens that room's picker); Remove takes any
    // number. Both stay out while a sweep is running — the circuit it's walking was
    // planned from these labels.
    public bool CanEditSelection => !IsRunning && _selectedRows.Count == 1;
    public bool CanRemoveSelection => !IsRunning && _selectedRows.Count > 0;

    // Double-click a room row → its current floor inventory (post-sweep, from the
    // final recon pass). Null title keeps the detail panel hidden.
    [ObservableProperty] private string? _roomContentsTitle;
    [ObservableProperty] private string _roomContentsText = string.Empty;

    // "Add room" input — a map/room number the user types to label a room without
    // going to the map (e.g. "1/384").
    [ObservableProperty] private string _addRoomInput = string.Empty;

    // Freshness readout for the item-location log backing @roomba — the newest
    // sighting's timestamp (from a local sweep or an adopted @roomba sync). Lets
    // you tell at a glance whether the gang-house data is current or stale.
    [ObservableProperty] private string _roombaDataTimestamp = string.Empty;

    // The per-room hidden-search count, editable here. _suppressSettingsWrite guards
    // the constructor's initial seed from the change hook that persists user edits.
    private bool _suppressSettingsWrite = true;
    [ObservableProperty] private int _searchesPerRoom;

    // Whether recon searches (`sea`) each room for hidden items. Off by default —
    // Roomba sorts the visible floor only unless the user opts in. BBS-wide
    // (shared by every character on this BBS).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SearchesEditable))]
    private bool _searchForHidden;

    // The searches-per-room count only matters while hidden-item search is on and
    // the sweep isn't running — grey the ticker out otherwise.
    public bool SearchesEditable => !IsRunning && SearchForHidden;

    public GhManagementSectionViewModel(GhRoomLabelStore labels, GhSweepManager sweep, RoomGraphManager roomGraph,
        GhItemLocationStore items, GhManagedRoomStore managed)
    {
        ArgumentNullException.ThrowIfNull(labels);
        ArgumentNullException.ThrowIfNull(sweep);
        ArgumentNullException.ThrowIfNull(roomGraph);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(managed);
        _labels = labels;
        _sweep = sweep;
        _roomGraph = roomGraph;
        _items = items;
        _managed = managed;

        SearchesPerRoom = _labels.SearchesPerRoom;
        SearchForHidden = _labels.SearchForHidden;
        _suppressSettingsWrite = false;

        _labels.Changed += RebuildRooms;
        // Fires on a character swap (the per-character managed set changed), so the
        // checkboxes re-reflect the new character's picks.
        _managed.Changed += RebuildRooms;
        _sweep.PhaseChanged += RefreshStatus;
        _sweep.SweepCompleted += OnSweepCompleted;
        _items.Changed += RefreshRoombaDataTimestamp;
        RebuildRooms();
        RefreshStatus();
        RefreshRoombaDataTimestamp();
    }

    // Newest sighting time in the item-location log, as a friendly local stamp.
    // Fires off the store's Changed event (sweep, sync merge, or BBS load), so it
    // stays in step with the data without a per-second ticker.
    private void RefreshRoombaDataTimestamp()
    {
        DateTimeOffset? newest = _items.LatestSeenAt;
        RoombaDataTimestamp = newest is { } at
            ? at.ToLocalTime().ToString("yyyy-MM-dd HH:mm")
            : "no data yet";
    }

    partial void OnSearchesPerRoomChanged(int value)
    {
        if (_suppressSettingsWrite) return;
        _labels.SetSearchesPerRoom(value);
    }

    partial void OnSearchForHiddenChanged(bool value)
    {
        if (_suppressSettingsWrite) return;
        _labels.SetSearchForHidden(value);
    }

    private void RebuildRooms()
    {
        Rooms.Clear();
        foreach (GhRoomLabel label in _labels.Labels.OrderBy(l => l.Map).ThenBy(l => l.Room))
        {
            RoomKey key = new(label.Map, label.Room);
            string? name = _roomGraph.GetRoom(key)?.Name;
            bool managed = _managed.IsManaged(key);
            // One row per sort rule; a room with none (a pure catch-all) keeps a
            // single placeholder row so it can still be seen, ticked and removed.
            if (label.Rules.Count == 0)
            {
                Rooms.Add(new GhRoomLabelRowViewModel(label, -1, name, managed, OnToggleManage, OnGotoRow));
                continue;
            }
            for (int i = 0; i < label.Rules.Count; i++)
                Rooms.Add(new GhRoomLabelRowViewModel(label, i, name, managed, OnToggleManage, OnGotoRow));
        }
        RefreshRoomStatuses();
    }

    // The view pushes the grid's highlighted rows here on SelectionChanged: Avalonia's
    // DataGrid.SelectedItems isn't bindable, and Edit / Remove act on the highlight
    // rather than on a row-local button.
    public void SetSelectedRows(IEnumerable<GhRoomLabelRowViewModel> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        _selectedRows.Clear();
        _selectedRows.AddRange(rows);
        NotifySelectionChanged();
    }

    private void NotifySelectionChanged()
    {
        OnPropertyChanged(nameof(CanEditSelection));
        OnPropertyChanged(nameof(CanRemoveSelection));
    }

    // Drops the highlighted RULES, not their rooms: a room keeps its other rules and
    // only leaves the list once it has nothing left to sort by — its last rule gone
    // and no catch-all flag to justify visiting it.
    [RelayCommand]
    private void RemoveSelected()
    {
        if (_selectedRows.Count == 0) return;

        foreach (IGrouping<RoomKey, GhRoomLabelRowViewModel> room in
                 _selectedRows.GroupBy(r => r.Key).ToList())
        {
            if (!_labels.TryGetLabel(room.Key, out GhRoomLabel label)) continue;

            HashSet<int> dropped = room.Select(r => r.RuleIndex).ToHashSet();
            List<GhCategoryRule> kept = label.Rules.Where((_, i) => !dropped.Contains(i)).ToList();
            // Removing a rules-less room's placeholder row removes the room itself.
            if (kept.Count == 0 && (dropped.Contains(-1) || !label.IsCatchAll))
            {
                _labels.ClearLabel(room.Key);
                _managed.SetManaged(room.Key, false);   // drop the per-character managed entry too
                continue;
            }
            _labels.SetLabel(room.Key, kept, label.IsCatchAll);
        }

        _selectedRows.Clear();
        NotifySelectionChanged();
    }

    // Edit the highlighted row's room in the same rule picker Add Room and the map's
    // right-click use, prefilled — so a mis-set rule is corrected in place instead of
    // being removed and re-added. Whole-room rather than rule-only on purpose: the
    // picker is also the only way to add a rule to an existing room or flip its
    // catch-all flag, and the row's own rule is right there to fix.
    [RelayCommand]
    private async Task EditSelectedAsync()
    {
        if (_selectedRows.Count != 1) return;
        if (await OpenLabelPickerAsync(_selectedRows[0].Key)) StartHint = null;
    }

    // A row's "Goto" button: open/focus the map and walk to that room now (the full
    // "Walk here" path — route picker for a gated/hazard crossing, GOTO history).
    private void OnGotoRow(RoomKey key) => AppServices.Current.GoWalkTo(key);

    // A row's "Actively Manage" checkbox toggled: persist it for THIS character, and
    // clear the no-rooms-selected prompt the moment the user opts a room in. The tick
    // belongs to the room, so the room's other rule rows follow the one that was
    // clicked — the store fires no Changed for a single toggle, by design.
    private void OnToggleManage(RoomKey key, bool on)
    {
        _managed.SetManaged(key, on);
        if (on) StartBlockedNoRooms = false;
        if (_syncingManage) return;
        _syncingManage = true;
        foreach (GhRoomLabelRowViewModel row in Rooms)
            if (row.Key.Equals(key)) row.ActivelyManaged = on;
        _syncingManage = false;
    }

    private bool AnyRoomActivelyManaged() => _managed.Any;

    private void RefreshStatus()
    {
        IsRunning = _sweep.Phase != GhSweepManager.SweepPhase.Idle;
        CanResume = _sweep.CanResume;
        // Always says something: a disabled button with no tooltip reads as broken
        // rather than as "nothing to resume right now".
        ResumeHint = _sweep.CanResume
            ? $"Carry on from the interrupted sweep — {_sweep.ResumableMoveCount} move(s) left, and the scan is skipped."
            : "Nothing to resume — this lights up when a sweep stops with work left to do.";
        bool inventoryOnly = _sweep.Mode == GhSweepManager.SweepMode.InventoryOnly;
        PhaseText = _sweep.Phase switch
        {
            GhSweepManager.SweepPhase.Reconning => inventoryOnly ? "Inventorying rooms…" : "Scanning rooms…",
            GhSweepManager.SweepPhase.Sorting => $"Sorting ({_sweep.MovedSoFar.Count} moved so far)",
            GhSweepManager.SweepPhase.FinalRecon => "Final scan…",
            _ => "Idle",
        };
        RefreshRoomStatuses();
    }

    private void RefreshRoomStatuses()
    {
        foreach (GhRoomLabelRowViewModel row in Rooms) row.Status = RoomStatus(row.Key);
    }

    private string RoomStatus(RoomKey key) => _sweep.Phase switch
    {
        GhSweepManager.SweepPhase.Reconning => "Scanning",
        GhSweepManager.SweepPhase.Sorting or GhSweepManager.SweepPhase.FinalRecon
            => _sweep.HasPendingPickupAt(key) ? "Cleaning" : "Complete",
        // Idle: blank until a run ends.
        _ => CompletionSummary is null ? string.Empty : _lastSweepStopped ? "Stopped" : "Complete",
    };

    [RelayCommand]
    private void Start() => BeginSweep(GhSweepManager.SweepMode.Sort);

    // Carry on from an interrupted sweep without re-scanning the circuit. The
    // scan is most of a sweep's cost in a large house, and an abort doesn't make
    // what it found wrong.
    [RelayCommand]
    private void Resume()
    {
        RoomContentsTitle = null;
        if (Services.AppServices.Current.RefuseStartForMasterSwitch("Roomba sweep")) return;
        if (_sweep.Resume()) { StartHint = null; CompletionSummary = null; }
        else StartHint = _sweep.LastStartError;
        RefreshStatus();
    }

    // Walks the same labeled circuit as Start (recon + hidden-item search per
    // the same settings) but never dispatches a get/drop — for a player who
    // wants @roomba's item-location log kept fresh without Roomba touching
    // (and potentially undoing) their own manual gang-house organization.
    [RelayCommand]
    private void StartInventory() => BeginSweep(GhSweepManager.SweepMode.InventoryOnly);

    // Shared Start / Start Inventory entry. With NO room set to Actively Manage,
    // surface the red "Select rooms to actively manage" prompt in the phase slot
    // instead of silently doing nothing; otherwise hand off to the sweep engine and
    // report any other refusal (already running, <2 managed, etc.) on the warning line.
    private void BeginSweep(GhSweepManager.SweepMode mode)
    {
        RoomContentsTitle = null;
        if (!AnyRoomActivelyManaged())
        {
            StartBlockedNoRooms = true;
            return;
        }
        StartBlockedNoRooms = false;
        // The sweep is a loop started by hand.
        if (Services.AppServices.Current.RefuseStartForMasterSwitch("Roomba sweep")) return;
        if (_sweep.Start(mode)) { StartHint = null; CompletionSummary = null; }
        else StartHint = _sweep.LastStartError;
    }

    // SweepCompleted fires on the UI thread (GhSweepManager is UI-thread-confined),
    // so setting the observables directly is safe.
    private void OnSweepCompleted(GhSweepReport report)
    {
        _lastSweepStopped = !report.Finished;
        string ended = report.Finished ? "complete" : $"stopped ({report.StoppedBecause})";
        CompletionSummary = _sweep.Mode == GhSweepManager.SweepMode.InventoryOnly
            ? $"Inventory scan {ended} — {_sweep.CircuitRoomCount} room(s) logged, nothing moved."
            : $"Sweep {ended} — {report.Moved.Count} move(s), {report.LeftInPlace.Count} left in place, "
              + $"{report.Stranded.Count} still carried.";
        RefreshRoomStatuses();
    }

    [RelayCommand]
    private void Stop() => _sweep.Stop("user stop from Roomba tab");

    // Invoked from the view's double-tap handler: show the room's current floor
    // inventory (from the final recon pass) in the detail panel.
    public void ShowRoomContents(GhRoomLabelRowViewModel row)
    {
        IReadOnlyList<string> items = _sweep.ObservedItemsAt(row.Key);
        RoomContentsTitle = $"{row.RoomName} ({row.RoomKeyText})";
        RoomContentsText = items.Count == 0
            ? "(nothing scanned here yet — run a sweep, or the floor is empty)"
            : string.Join("\n", items);
    }

    [RelayCommand]
    private void OpenRoombaLog()
    {
        if (_logWindow is { } open) { DialogService.RaiseOrClose(open); return; }
        _logWindow = new RoombaLogWindow { DataContext = new RoombaLogViewModel(_sweep) };
        _logWindow.Closed += (_, _) => _logWindow = null;
        _logWindow.Show();
    }

    // Master inventory across every room Roomba has ever scanned (item, room,
    // and outside market cross-reference), independent of any single sweep run.
    [RelayCommand]
    private void OpenMasterList()
    {
        if (_masterListWindow is { } open) { DialogService.RaiseOrClose(open); return; }
        AppServices svc = AppServices.Current;
        RoombaMasterListViewModel vm = new(svc.GhItemLocations, _labels, svc.ItemNames, svc.GameData, _roomGraph);
        _masterListWindow = new RoombaMasterListWindow { DataContext = vm };
        _masterListWindow.Closed += (_, _) => _masterListWindow = null;
        _masterListWindow.Show();
    }

    // Add a room to the Roomba list by typed map/room number — opens the same rule
    // picker the map right-click uses, so the user still sets the room's sort rules.
    [RelayCommand]
    private async Task AddRoomAsync()
    {
        if (!TryParseRoomKey(AddRoomInput, out RoomKey key))
        {
            StartHint = "Enter a room as map/number, e.g. 1/384.";
            return;
        }
        if (!await OpenLabelPickerAsync(key)) return;   // cancelled
        _managed.SetManaged(key, true);   // a room you add by hand is yours to sweep
        StartBlockedNoRooms = false;
        AddRoomInput = string.Empty;
        StartHint = null;
    }

    // Open the rule picker for key — prefilled when the room is already labeled — and
    // write the result back. False means the user cancelled. Shared by Add Room and
    // the table's Edit button so both reach the same editor.
    private async Task<bool> OpenLabelPickerAsync(RoomKey key)
    {
        string? name = _roomGraph.GetRoom(key)?.Name;
        _labels.TryGetLabel(key, out GhRoomLabel existing);
        GhRoomLabelPickerDialogViewModel picker = new(name ?? string.Empty, key.Map, key.Room, existing);
        GhRoomLabel? result = await AppServices.Current.Dialogs
            .OpenWindowAsync<GhRoomLabelPickerDialogViewModel, GhRoomLabel?>(picker);
        if (result is null) return false;
        _labels.SetLabel(key, result.Rules, result.IsCatchAll);
        return true;
    }

    // Parse "map/room" (also accepting space, comma, dash, or colon separators).
    private static bool TryParseRoomKey(string input, out RoomKey key)
    {
        key = default;
        if (string.IsNullOrWhiteSpace(input)) return false;
        string[] parts = input.Split(new[] { '/', ' ', ',', '-', ':' },
            System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries);
        if (parts.Length != 2) return false;
        if (!int.TryParse(parts[0], out int map) || !int.TryParse(parts[1], out int room)) return false;
        key = new RoomKey(map, room);
        return true;
    }

    public override void Dispose()
    {
        _labels.Changed -= RebuildRooms;
        _managed.Changed -= RebuildRooms;
        _sweep.PhaseChanged -= RefreshStatus;
        _sweep.SweepCompleted -= OnSweepCompleted;
        _items.Changed -= RefreshRoombaDataTimestamp;
        _logWindow?.Close();
        _masterListWindow?.Close();
    }
}
