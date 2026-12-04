using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.GameData;
using MudPlay.Services;

namespace MudPlay.ViewModels.CharacterWorkshop;

// The Manage bosses window's Find bosses to add: the game data's boss monsters
// (GameLimit 1) the list doesn't track, to tick and hand back as rows. Every one of
// them is a boss to the engine, shopkeepers and trainers included, so the grid opens
// filtered to those worth some exp; the filters are the user's to change.
public sealed partial class FindBossesDialogViewModel : ObservableObject, IDialogViewModel<IReadOnlyList<BossCandidate>>
{
    public event Action<IReadOnlyList<BossCandidate>?>? CloseRequested;

    private readonly List<FindBossRowViewModel> _all;

    public DataGridCollectionView Rows { get; }

    [ObservableProperty] private string _filterText = string.Empty;
    [ObservableProperty] private string _minExpText = "1000";
    [ObservableProperty] private string _minRespawnText = "0";
    [ObservableProperty] private string _summary = string.Empty;

    public string Heading { get; }

    public FindBossesDialogViewModel(IReadOnlyList<BossCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        _all = candidates.Select(c => new FindBossRowViewModel(c)).ToList();
        foreach (FindBossRowViewModel row in _all) row.PropertyChanged += OnRowChanged;
        Rows = new DataGridCollectionView(_all);
        Heading = _all.Count == 0
            ? "Every boss monster in the loaded game data is already on the list."
            : $"{_all.Count} boss monster(s) in the loaded game data aren't on the list. Tick the ones to add.";
        ApplyFilter();
    }

    partial void OnFilterTextChanged(string value) => ApplyFilter();
    partial void OnMinExpTextChanged(string value) => ApplyFilter();
    partial void OnMinRespawnTextChanged(string value) => ApplyFilter();

    // Name or room text, at least the exp and respawn hours typed; a blank or
    // unreadable number doesn't filter.
    private void ApplyFilter()
    {
        string q = FilterText.Trim();
        long minExp = long.TryParse(MinExpText.Trim(), NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out long e) ? e : 0;
        int minHours = int.TryParse(MinRespawnText.Trim(), out int h) ? h : 0;
        Rows.Filter = o => o is FindBossRowViewModel r
                           && r.Exp >= minExp && r.RegenHours >= minHours
                           && (q.Length == 0
                               || r.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                               || r.RoomsText.Contains(q, StringComparison.OrdinalIgnoreCase));
        UpdateSummary();
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FindBossRowViewModel.IsPicked)) UpdateSummary();
    }

    private IEnumerable<FindBossRowViewModel> Shown => Rows.Cast<FindBossRowViewModel>();

    private void UpdateSummary()
    {
        int picked = _all.Count(r => r.IsPicked);
        Summary = $"{Shown.Count()} of {_all.Count} shown · {picked} ticked";
        AddCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void PickShown()
    {
        foreach (FindBossRowViewModel row in Shown.ToList()) row.IsPicked = true;
    }

    [RelayCommand]
    private void ClearPicks()
    {
        foreach (FindBossRowViewModel row in _all) row.IsPicked = false;
    }

    private bool CanAdd() => _all.Any(r => r.IsPicked);

    // Ticked rows a filter now hides still count, as the summary says.
    [RelayCommand(CanExecute = nameof(CanAdd))]
    private void Add() => CloseRequested?.Invoke(_all.Where(r => r.IsPicked).Select(r => r.Candidate).ToList());

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(null);
}
