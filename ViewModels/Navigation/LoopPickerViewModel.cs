using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;

namespace MudPlay.ViewModels.Navigation;

// Picks one loop of the library from its folder tree, as the Navigation window files
// the loops, with a search over their names and folders. A search keeps the folders
// that hold a match, opened, so where a loop is saved still shows; with none, the
// folders rest as the player left them open or shut. picked receives the loop's name,
// or null for none (the caller's own default, which noneLabel names).
public sealed partial class LoopPickerViewModel : ObservableObject
{
    private readonly IReadOnlyList<Loop> _loops;
    private readonly Action<string?> _picked;
    private readonly ObservableCollection<object> _tree = new();
    private readonly NavFlatList _flat = new();
    private readonly HashSet<string> _expandOverrides = new(StringComparer.OrdinalIgnoreCase);
    private bool _wasFiltering;

    public LoopPickerViewModel(IReadOnlyList<Loop> loops, string? current, string noneLabel, Action<string?> picked)
    {
        _loops = loops ?? throw new ArgumentNullException(nameof(loops));
        _picked = picked ?? throw new ArgumentNullException(nameof(picked));
        NoneLabel = noneLabel;
        _current = current;
        Rebuild();
        // The folder of the loop already picked starts open, so it is seen where it is.
        if (current is not null && _loops.FirstOrDefault(l => l.Name.Equals(current, StringComparison.OrdinalIgnoreCase)) is { } loop
            && loop.Folder.Length > 0)
        {
            NavTreeBuilder.ExpandPath(_tree, loop.Folder);
            _flat.Rebuild(_tree);
        }
    }

    public string NoneLabel { get; }

    public ObservableCollection<NavFlatRow> Rows => _flat.Rows;

    public bool HasLoops => _loops.Count > 0;

    public bool HasNoMatches => HasLoops && Rows.Count == 0;

    // The loop picked, null for none.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentText), nameof(IsNone))]
    private string? _current;

    public bool IsNone => Current is null;

    // What is picked, with where the loop is saved, or a loop no longer in the library.
    public string CurrentText => Current is not { } name ? NoneLabel
        : _loops.FirstOrDefault(l => l.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } loop
            ? (loop.Folder.Length > 0 ? $"{loop.Folder} / {loop.Name}" : loop.Name)
            : $"{name} (not in the library)";

    [ObservableProperty] private string _searchText = string.Empty;

    partial void OnSearchTextChanged(string value) => Rebuild();

    [RelayCommand]
    private void ToggleFolder(NavFolderNodeViewModel? folder)
    {
        if (folder is not null) _flat.ToggleFolder(folder);
    }

    [RelayCommand]
    private void Pick(LoopRowViewModel? row)
    {
        if (row is null) return;
        Current = row.Name;
        _picked(row.Name);
    }

    [RelayCommand]
    private void PickNone()
    {
        if (Current is null) return;
        Current = null;
        _picked(null);
    }

    private void Rebuild()
    {
        string filter = SearchText.Trim();
        bool filtering = filter.Length > 0;
        IEnumerable<LoopRowViewModel> rows = _loops
            .Where(l => !filtering || l.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || l.Folder.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .Select(l => new LoopRowViewModel(l));
        NavTreeBuilder.Sync(_tree, rows, static r => r.Source.Folder, Array.Empty<string>(),
            defaultExpanded: false, _expandOverrides, harvest: !_wasFiltering, forceExpandAll: filtering);
        _flat.Rebuild(_tree);
        _wasFiltering = filtering;
        OnPropertyChanged(nameof(HasNoMatches));
    }
}
