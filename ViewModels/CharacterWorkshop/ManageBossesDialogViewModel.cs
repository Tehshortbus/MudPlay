using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game;
using MudPlay.Game.GameData;
using MudPlay.Models.Profile;
using MudPlay.Services;

namespace MudPlay.ViewModels.CharacterWorkshop;

// Modeless editor for the boss list on the active realm — add / edit / remove
// entries (name, rooms, respawn type, flags). Loads the realm's bosses into
// editable rows; on Save it merges them back over the full catalog (the other
// realm's bosses are preserved) and writes the overlay delta. Cancel / X discards.
// A filter box narrows the grid by boss name or room. Find bosses to add offers the
// game data's boss monsters the list doesn't track yet, to add as rows.
public sealed partial class ManageBossesDialogViewModel : ObservableObject, IDialogViewModel<bool>
{
    public event Action<bool>? CloseRequested;

    // Raised when Add boss appends a fresh row, so the view can scroll it into view
    // and drop the caret into it — the row lands at the end of a long grid and the
    // user shouldn't have to hunt for it.
    public event Action<ManageBossRowViewModel>? RowAdded;

    private readonly BossStore _bosses;
    private readonly GameDataCache _gameData;
    private readonly RealmType _realm;
    private readonly ObservableCollection<ManageBossRowViewModel> _allRows = new();
    private readonly LogService? _log;

    // The open finder, so a re-press of its button raises or closes it instead of
    // opening a second one.
    private FindBossesDialogViewModel? _finder;
    private bool _closed;

    // The grid binds this filtered view; Add / Remove / Save operate on the backing
    // collection so a live filter never hides an edit from the save.
    public DataGridCollectionView Rows { get; }

    [ObservableProperty] private ManageBossRowViewModel? _selectedRow;
    [ObservableProperty] private string _filterText = string.Empty;

    public string HeaderText => $"Manage bosses — {(_realm == RealmType.ParaMud ? "ParaMUD" : "Stock")}";

    public ManageBossesDialogViewModel(BossStore bosses, GameDataCache gameData, LogService? log = null)
    {
        ArgumentNullException.ThrowIfNull(bosses);
        ArgumentNullException.ThrowIfNull(gameData);
        _bosses = bosses;
        _gameData = gameData;
        _realm = gameData.ActiveRealm;
        _log = log;

        foreach (BossDef def in _bosses.ResolveForRealm(_realm)
                     .OrderBy(b => b.Name, StringComparer.OrdinalIgnoreCase))
            _allRows.Add(new ManageBossRowViewModel(def, BossCatalog.ResolveRegenHours(_gameData, def)));

        Rows = new DataGridCollectionView(_allRows);
    }

    // Filter by boss name OR room substring (case-insensitive); empty clears it.
    partial void OnFilterTextChanged(string value)
    {
        string q = value.Trim();
        Rows.Filter = q.Length == 0
            ? null
            : o => o is ManageBossRowViewModel r
                   && (r.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                       || r.Rooms.Contains(q, StringComparison.OrdinalIgnoreCase));
    }

    [RelayCommand]
    private void AddRow()
    {
        FilterText = string.Empty;   // clear any filter so the new blank row is visible
        var probe = new BossDef();
        _bosses.PutOn(probe, _realm);
        var row = new ManageBossRowViewModel
        {
            InStock = probe.InStock,
            InParadigm = probe.InParadigm,
            InAnomaly = probe.InAnomaly == true,
        };
        _allRows.Add(row);
        SelectedRow = row;
        RowAdded?.Invoke(row);
    }

    [RelayCommand]
    private void RemoveRow(ManageBossRowViewModel? row)
    {
        row ??= SelectedRow;
        if (row is not null) _allRows.Remove(row);
    }

    [RelayCommand]
    private void Save()
    {
        var merged = new List<BossDef>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (ManageBossRowViewModel row in _allRows)
        {
            BossDef d = row.ToDef();
            if (d.Name.Length == 0) continue;           // drop blank rows
            if (seen.Add(d.Name)) merged.Add(d);
        }
        // Preserve bosses that belong only to the other realm (not shown here).
        foreach (BossDef b in _bosses.Resolve())
        {
            if (!_bosses.IsOn(b, _realm) && seen.Add(b.Name)) merged.Add(b);
        }
        _bosses.Save(merged);
        Close(true);
    }

    [RelayCommand]
    private void Cancel() => Close(false);

    private void Close(bool saved)
    {
        _closed = true;
        if (_finder is { } finder) finder.CancelCommand.Execute(null);
        CloseRequested?.Invoke(saved);
    }

    // Compare the rows as they stand, unsaved edits included, with the loaded game
    // data's boss monsters and offer the ones nothing here tracks.
    [RelayCommand]
    private async Task FindBosses()
    {
        DialogService dialogs = AppServices.Current.Dialogs;
        if (_finder is { } open && dialogs.RaiseOrCloseIfOpen(open)) return;

        IReadOnlyList<BossCandidate> found = BossCatalog.FindUntracked(_gameData, _allRows.Select(r => r.ToDef()));
        _log?.Info("Bosses", $"find bosses to add: {found.Count} boss monster(s) in '{_gameData.ActiveSet}' not on the list");
        _finder = new FindBossesDialogViewModel(found);
        IReadOnlyList<BossCandidate>? picked;
        try { picked = await dialogs.OpenWindowAsync<FindBossesDialogViewModel, IReadOnlyList<BossCandidate>>(_finder); }
        finally { _finder = null; }
        if (picked is { Count: > 0 } && !_closed) AddFound(picked);
    }

    // Add the picked bosses as rows, unsaved like any other edit. A boss the list
    // already holds for another realm comes back as that entry, ticked for this one;
    // the rest are new entries on their own record. A name already on the list gets
    // the boss's room (else its number) after it, keeping the game's name to match on.
    internal void AddFound(IReadOnlyList<BossCandidate> picked)
    {
        ArgumentNullException.ThrowIfNull(picked);
        FilterText = string.Empty;
        var names = new HashSet<string>(_allRows.Select(r => r.Name.Trim()), StringComparer.OrdinalIgnoreCase);
        List<BossDef> elsewhere = _bosses.Resolve().Where(b => !_bosses.IsOn(b, _realm)).ToList();
        ManageBossRowViewModel? last = null;
        foreach (BossCandidate c in picked)
        {
            BossDef def = elsewhere.FirstOrDefault(b => b.MonsterNumber == c.Number
                              && !names.Contains(b.Name))
                          ?? elsewhere.FirstOrDefault(b => b.MonsterNumber is null && !names.Contains(b.Name)
                              && string.Equals(b.MatchName, c.Name, StringComparison.OrdinalIgnoreCase))
                          ?? NewBoss(c, names);
            bool isNew = !elsewhere.Contains(def);
            _bosses.PutOn(def, _realm);
            names.Add(def.Name);
            last = new ManageBossRowViewModel(def, BossCatalog.ResolveRegenHours(_gameData, def), isNew);
            _allRows.Add(last);
            _log?.Info("Bosses", isNew
                ? $"find bosses to add: added {def.Name} (#{c.Number}, {c.RegenHours} h, rooms {(def.Rooms.Count == 0 ? "none" : string.Join(" ", def.Rooms))})"
                : $"find bosses to add: {def.Name} (#{c.Number}) was on the list for another realm, now ticked for this one too");
        }
        if (last is null) return;
        SelectedRow = last;
        RowAdded?.Invoke(last);
    }

    private static BossDef NewBoss(BossCandidate c, HashSet<string> taken)
    {
        string game = c.Name.ToLowerInvariant();
        string name = game;
        if (taken.Contains(name)) name = $"{game} ({(c.Rooms.Count > 0 ? c.Rooms[0] : "#" + c.Number)})";
        if (taken.Contains(name)) name = $"{game} (#{c.Number})";
        return new BossDef
        {
            Name = name,
            GameName = name == game ? string.Empty : c.Name,
            MonsterNumber = c.Number,
            Rooms = c.Rooms.ToList(),
        };
    }
}
