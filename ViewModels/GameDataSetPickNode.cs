using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Services;

namespace MudPlay.ViewModels;

// One line of the Manage Game Data Sets pick list: a kind of data, a group within it
// (a loop's folder, an edit's table), or one item. Ticking a line ticks everything
// under it; a line whose items are partly ticked shows as mixed.
public sealed partial class GameDataSetPickNode : ObservableObject
{
    public string Label { get; }
    public string? Hint { get; }
    public GameDataSetItem? Item { get; }
    public ObservableCollection<GameDataSetPickNode> Children { get; } = new();

    private GameDataSetPickNode? _parent;
    private bool _settingFromAbove;

    [ObservableProperty]
    private bool? _isChecked = true;

    public GameDataSetPickNode(string label, string? hint = null, GameDataSetItem? item = null)
    {
        Label = label;
        Hint = hint;
        Item = item;
    }

    public void Add(GameDataSetPickNode child)
    {
        child._parent = this;
        Children.Add(child);
    }

    // A line with nothing under it and no item of its own has nothing to tick.
    public bool HasItems => Item is not null || Children.Count > 0;

    public int ItemCount => Item is not null ? 1 : Children.Sum(c => c.ItemCount);

    // Beside a kind or group: how many items it holds.
    public string Amount => Item is not null ? string.Empty
        : ItemCount == 0 ? "none in this set"
        : ItemCount == 1 ? "1 item"
        : $"{ItemCount} items";

    public IEnumerable<GameDataSetItem> TickedItems()
    {
        if (Item is not null)
        {
            if (IsChecked == true) yield return Item;
            yield break;
        }
        foreach (GameDataSetPickNode child in Children)
            foreach (GameDataSetItem item in child.TickedItems())
                yield return item;
    }

    partial void OnIsCheckedChanged(bool? value)
    {
        if (value is bool all)
            foreach (GameDataSetPickNode child in Children)
            {
                child._settingFromAbove = true;
                child.IsChecked = all;
                child._settingFromAbove = false;
            }
        if (!_settingFromAbove) _parent?.FollowChildren();
    }

    // Ticked when every line under it is, clear when none is, mixed otherwise.
    private void FollowChildren()
    {
        bool? state = Children.All(c => c.IsChecked == true) ? true
            : Children.All(c => c.IsChecked == false) ? false
            : null;
        // A ticked or clear state passed back down finds every child already holding it.
        IsChecked = state;
    }
}
