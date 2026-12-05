using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.ViewModels.Navigation;

// The Navigation window's AVOID / STASH ROOMS section, between CURRENT NAV and GOTO: the
// loaded character's avoided and stash rooms (the Game Data menu's editor, live here:
// each add and remove saves at once), and chips that put whole sets of avoided rooms
// on and off (AvoidRoomSets), built-in and the player's own.
public sealed partial class AvoidRoomsPanelViewModel : ObservableObject, IDisposable
{
    private readonly AvoidRoomSets _sets;
    private readonly MovementFilter _filter;
    private readonly RoomGraphManager _graph;
    // Asks the player a yes/no question (title, body, the yes button's label).
    private readonly Func<string, string, string, Task<bool>> _confirm;

    public AvoidRoomsPanelViewModel(AvoidRoomSets sets, MovementFilter filter, RoomGraphManager graph,
        Func<string, string, string, Task<bool>> confirm)
    {
        _confirm = confirm ?? throw new ArgumentNullException(nameof(confirm));
        _sets = sets ?? throw new ArgumentNullException(nameof(sets));
        _filter = filter ?? throw new ArgumentNullException(nameof(filter));
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _addKind = KindOptions[0];
        _filter.AvoidedChanged += Refresh;
        _filter.StashChanged += Refresh;
        _graph.GraphReloaded += Refresh;
        _sets.Store.Changed += Refresh;
        Refresh();
    }

    public ObservableCollection<AvoidSetChipViewModel> Chips { get; } = new();

    public ObservableCollection<AvoidRoomRow> Rooms { get; } = new();

    public bool HasRooms => Rooms.Count > 0;

    public IReadOnlyList<AvoidRoomKindOption> KindOptions { get; } = new[]
    {
        new AvoidRoomKindOption(AvoidRoomKind.Avoid, "Avoid"),
        new AvoidRoomKindOption(AvoidRoomKind.Stash, "Stash"),
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAdd))]
    private AvoidRoomKindOption _addKind;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AddNamePreview))]
    [NotifyPropertyChangedFor(nameof(CanAdd))]
    private string _addMap = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AddNamePreview))]
    [NotifyPropertyChangedFor(nameof(CanAdd))]
    private string _addRoom = string.Empty;

    public string AddNamePreview => !AvoidRoomRow.TryParseKey(AddMap, AddRoom, out RoomKey key) ? string.Empty
        : _graph.GetRoom(key)?.DisplayName ?? $"no room {key} in this game data";

    public bool CanAdd => AvoidRoomRow.TryParseKey(AddMap, AddRoom, out RoomKey key) && _graph.GetRoom(key) is not null
        && !(AddKind.Kind == AvoidRoomKind.Avoid ? _filter.IsAvoided(key) : _filter.IsStash(key));

    [RelayCommand]
    private void Add()
    {
        if (!CanAdd || !AvoidRoomRow.TryParseKey(AddMap, AddRoom, out RoomKey key)) return;
        if (AddKind.Kind == AvoidRoomKind.Avoid) _filter.MarkAvoided(key);
        else _filter.MarkStash(key);
        Guides.GuideActions.Report(AddKind.Kind == AvoidRoomKind.Avoid ? Guides.GuideActions.RoomAvoided : Guides.GuideActions.StashRoomMarked);
        AddMap = string.Empty;
        AddRoom = string.Empty;
    }

    [RelayCommand]
    private async Task RemoveAsync(AvoidRoomRow? row)
    {
        if (row is null) return;
        RoomKey key = new(row.Map, row.Room);
        if (row.Kind == AvoidRoomKind.Stash)
        {
            _filter.UnmarkStash(key);
            Guides.GuideActions.Report(Guides.GuideActions.StashRoomCleared);
            return;
        }
        if (_sets.TakingOffWarning(new[] { key }) is { } warning
            && !await _confirm("Avoided by a chip", warning, "Remove").ConfigureAwait(true)) return;
        _filter.UnmarkAvoided(key);
        Guides.GuideActions.Report(Guides.GuideActions.RoomUnavoided);
    }

    // ----- The player's own sets ---------------------------------------------------------

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveSetCommand))]
    private string _newSetName = string.Empty;

    // Why the last save didn't go through, empty when it did.
    [ObservableProperty] private string _saveSetError = string.Empty;

    public bool HasSaveSetError => SaveSetError.Length > 0;

    partial void OnSaveSetErrorChanged(string value) => OnPropertyChanged(nameof(HasSaveSetError));

    private bool CanSaveSet => NewSetName.Trim().Length > 0 && _filter.Avoided.Count > 0;

    // Saves the character's avoided rooms as a set every character can put on.
    [RelayCommand(CanExecute = nameof(CanSaveSet))]
    private void SaveSet()
    {
        SaveSetError = _sets.Store.Save(NewSetName, _filter.Avoided) ?? string.Empty;
        if (SaveSetError.Length == 0) NewSetName = string.Empty;
    }

    private void Refresh()
    {
        Rooms.Clear();
        foreach (RoomKey k in _filter.Avoided.OrderBy(k => k.Map).ThenBy(k => k.Room))
            Rooms.Add(new AvoidRoomRow(AvoidRoomKind.Avoid, k.Map, k.Room, NameOf(k)));
        foreach (RoomKey k in _filter.Stash.OrderBy(k => k.Map).ThenBy(k => k.Room))
            Rooms.Add(new AvoidRoomRow(AvoidRoomKind.Stash, k.Map, k.Room, NameOf(k)));
        OnPropertyChanged(nameof(HasRooms));

        Chips.Clear();
        foreach (AvoidRoomSet set in _sets.All)
        {
            IReadOnlyList<RoomKey> rooms = set.RoomsIn(_graph);
            Chips.Add(new AvoidSetChipViewModel(set, _sets.IsOn(set), rooms.Count > 0,
                Tip(set, rooms), () => ToggleSet(set), set.BuiltIn ? null : () => _sets.Store.Delete(set.Name)));
        }
        OnPropertyChanged(nameof(CanAdd));
        SaveSetCommand.NotifyCanExecuteChanged();
    }

    private bool ToggleSet(AvoidRoomSet set)
    {
        bool toggled = _sets.Toggle(set);
        if (toggled) Guides.GuideActions.Report(Guides.GuideActions.AvoidSetToggled);
        return toggled;
    }

    private string NameOf(RoomKey key) => _graph.GetRoom(key)?.DisplayName ?? "???";

    private string Tip(AvoidRoomSet set, IReadOnlyList<RoomKey> rooms)
    {
        string what = set.Area is { } area ? $"Avoids every way into the {area}" : "Avoids";
        return rooms.Count == 0
            ? $"{set.Name}: none of its rooms are in this game data"
            : $"{what}:\n" + string.Join("\n", rooms.Select(r => $"{r}  {NameOf(r)}"));
    }

    public void Dispose()
    {
        _filter.AvoidedChanged -= Refresh;
        _filter.StashChanged -= Refresh;
        _graph.GraphReloaded -= Refresh;
        _sets.Store.Changed -= Refresh;
    }
}
