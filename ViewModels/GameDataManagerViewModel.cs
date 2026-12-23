using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Services;

namespace MudPlay.ViewModels;

// Game Data → "Manage Sets…". Two immediate-action sections over
// GameDataSetManager: copy / move the ticked items of a set's data (all of it, a
// kind, a group or single items) to another set, and delete a set (tables + loops). No staged Save — each button performs
// its op and reports via Status.
//
// All-windows-modeless rule: the destructive delete can't pop a confirm
// dialog, so it arms in place — the first click flips the button to "Click
// again to confirm"; the second click commits. Picking a different set to
// delete disarms it.
public sealed partial class GameDataManagerViewModel
    : ObservableObject, IDialogViewModel<bool>
{
    public event Action<bool>? CloseRequested;

    private readonly GameDataSetManager _manager;
    private readonly GameDataCache _cache;

    // Imported sets on disk, snapshotted on open and after each delete.
    public ObservableCollection<string> Sets { get; } = new();

    // What each kind of data holds and does on arrival, for its line's tooltip.
    private static readonly IReadOnlyDictionary<GameDataSetPart, string> Hints = new Dictionary<GameDataSetPart, string>
    {
        [GameDataSetPart.Loops] =
            "Loops, Auto-Lair setups and the nav folders they sit in. Added to the destination's; a loop of the same name is replaced.",
        [GameDataSetPart.Messages] =
            "Your changes to spell and condition messages and monster messages, one by one, and the flavor prefixes. Each joins the destination's edits, replacing its edit of the same message.",
        [GameDataSetPart.RecordOverrides] =
            "Your changes to items, monsters, spells, rooms and the other tables, one record at a time, at every level: all characters, each realm and each character. Each replaces the destination's edit of the same record at the same level.",
        [GameDataSetPart.Discovered] =
            "Items and monsters found in play that the game data lacked, one by one, and the set's discovered rooms (with its corrections) and shops, each as a whole. A record the destination's game data or its own discovered list already has is skipped.",
    };

    // The pick list: a line per kind of data, then its groups and items, built from
    // the source set.
    public ObservableCollection<GameDataSetPickNode> Parts { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCopyOrMove))]
    private string? _sourceSet;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCopyOrMove))]
    private string? _destSet;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDelete))]
    private string? _deleteSet;

    [ObservableProperty]
    private string _status = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DeleteButtonText))]
    private bool _confirmingDelete;

    // Enabled when both pickers hold a (different) set.
    public bool CanCopyOrMove =>
        !string.IsNullOrWhiteSpace(SourceSet)
        && !string.IsNullOrWhiteSpace(DestSet)
        && !string.Equals(SourceSet, DestSet, StringComparison.OrdinalIgnoreCase);

    public bool CanDelete => !string.IsNullOrWhiteSpace(DeleteSet);

    public string DeleteButtonText => ConfirmingDelete ? "Click again to confirm" : "Delete set";

    public GameDataManagerViewModel(GameDataSetManager manager, GameDataCache cache)
    {
        ArgumentNullException.ThrowIfNull(manager);
        ArgumentNullException.ThrowIfNull(cache);
        _manager = manager;
        _cache = cache;
        RefreshSets();
    }

    private void RefreshSets()
    {
        Sets.Clear();
        foreach (string s in _cache.AvailableSets) Sets.Add(s);
    }

    // Re-picking the delete target disarms a pending confirm so a stale
    // "click again" never deletes the wrong set.
    partial void OnDeleteSetChanged(string? value) => ConfirmingDelete = false;

    // List what the picked source holds, everything ticked.
    partial void OnSourceSetChanged(string? value) => RefreshItems();

    private void RefreshItems()
    {
        Parts.Clear();
        List<GameDataSetItem> items = string.IsNullOrWhiteSpace(SourceSet) ? []
            : GameDataSetManager.ItemsOf(SourceSet!, GameDataSetPart.Loops | GameDataSetPart.Messages
                                                     | GameDataSetPart.RecordOverrides | GameDataSetPart.Discovered);
        foreach ((GameDataSetPart part, string name) in GameDataSetManager.Parts)
        {
            GameDataSetPickNode node = new(char.ToUpperInvariant(name[0]) + name[1..], Hints[part]);
            foreach (IGrouping<string, GameDataSetItem> group in items.Where(i => i.Part == part).GroupBy(i => i.Group))
            {
                GameDataSetPickNode parent = node;
                if (group.Key.Length > 0)
                {
                    parent = new GameDataSetPickNode(group.Key);
                    node.Add(parent);
                }
                foreach (GameDataSetItem item in group) parent.Add(new GameDataSetPickNode(item.Label, item: item));
            }
            Parts.Add(node);
        }
    }

    private List<GameDataSetItem> TickedItems() => Parts.SelectMany(p => p.TickedItems()).ToList();

    [RelayCommand]
    private void SelectAll()
    {
        foreach (GameDataSetPickNode part in Parts) part.IsChecked = true;
    }

    [RelayCommand]
    private void SelectNone()
    {
        foreach (GameDataSetPickNode part in Parts) part.IsChecked = false;
    }

    [RelayCommand]
    private void CopyParts()
    {
        Status = _manager.Copy(SourceSet ?? string.Empty, DestSet ?? string.Empty, TickedItems()).Message;
        RefreshItems();
    }

    [RelayCommand]
    private void MoveParts()
    {
        Status = _manager.Move(SourceSet ?? string.Empty, DestSet ?? string.Empty, TickedItems()).Message;
        RefreshItems();
    }

    [RelayCommand]
    private void DeleteSelectedSet()
    {
        if (string.IsNullOrWhiteSpace(DeleteSet)) return;

        if (!ConfirmingDelete)
        {
            ConfirmingDelete = true;
            Status = $"Delete '{DeleteSet}' and its loops permanently? Click the button again to confirm.";
            return;
        }

        string target = DeleteSet!;
        GameDataSetManager.OpResult result = _manager.DeleteSet(target);
        ConfirmingDelete = false;
        Status = result.Message;

        if (!result.Ok) return;
        RefreshSets();
        if (string.Equals(SourceSet, target, StringComparison.OrdinalIgnoreCase)) SourceSet = null;
        if (string.Equals(DestSet, target, StringComparison.OrdinalIgnoreCase)) DestSet = null;
        DeleteSet = null;
    }

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke(false);
}
