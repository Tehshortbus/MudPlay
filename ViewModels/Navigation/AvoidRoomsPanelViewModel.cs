using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.ViewModels.Navigation;

// The Navigation window's AVOID / STASH ROOMS section, between CURRENT NAV and GOTO:
// chips that put whole sets of avoided rooms on and off (AvoidRoomSets), and buttons to
// the avoid / stash rooms editor (which lists each room and the chip, if any, that put it
// there) and to the set editor (user, 2026-12-04).
public sealed partial class AvoidRoomsPanelViewModel : ObservableObject, IDisposable
{
    private readonly AvoidRoomSets _sets;
    private readonly MovementFilter _filter;
    private readonly RoomGraphManager _graph;
    private readonly Action _openRooms;
    private readonly Action<string?> _openSets;
    // Asks the player a yes/no question (title, body, the yes button's label).
    private readonly Func<string, string, string, Task<bool>> _confirm;

    public AvoidRoomsPanelViewModel(AvoidRoomSets sets, MovementFilter filter, RoomGraphManager graph,
        Action openRooms, Action<string?> openSets, Func<string, string, string, Task<bool>> confirm)
    {
        _sets = sets ?? throw new ArgumentNullException(nameof(sets));
        _filter = filter ?? throw new ArgumentNullException(nameof(filter));
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _openRooms = openRooms ?? throw new ArgumentNullException(nameof(openRooms));
        _openSets = openSets ?? throw new ArgumentNullException(nameof(openSets));
        _confirm = confirm ?? throw new ArgumentNullException(nameof(confirm));
        _filter.AvoidedChanged += Refresh;
        _graph.GraphReloaded += Refresh;
        _sets.Store.Changed += Refresh;
        Refresh();
    }

    public ObservableCollection<AvoidSetChipViewModel> Chips { get; } = new();

    public bool HasChips => Chips.Count > 0;

    [RelayCommand]
    private void OpenRooms() => _openRooms();

    [RelayCommand]
    private void OpenSets() => _openSets(null);

    private void Refresh()
    {
        Chips.Clear();
        foreach (AvoidRoomSet set in _sets.All)
        {
            IReadOnlyList<RoomKey> rooms = set.RoomsIn(_graph);
            Chips.Add(new AvoidSetChipViewModel(set.Name, _sets.IsOn(set), rooms.Count > 0, Tip(set, rooms),
                () => ToggleSet(set), () => _openSets(set.Name), () => _ = DeleteAsync(set)));
        }
        OnPropertyChanged(nameof(HasChips));
    }

    private bool ToggleSet(AvoidRoomSet set)
    {
        bool toggled = _sets.Toggle(set);
        if (toggled) Guides.GuideActions.Report(Guides.GuideActions.AvoidSetToggled);
        return toggled;
    }

    private async Task DeleteAsync(AvoidRoomSet set)
    {
        if (!await _confirm("Delete set", $"Delete the \"{set.Name}\" set? Rooms it put on stay avoided until you remove them."
                + (AvoidRoomSet.BuiltIns.Any(b => b.Name.Equals(set.Name, StringComparison.OrdinalIgnoreCase))
                    ? " Restore built-in sets in Create / edit sets… brings it back." : string.Empty), "Delete").ConfigureAwait(true)) return;
        _sets.Store.Delete(set.Name);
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
        _graph.GraphReloaded -= Refresh;
        _sets.Store.Changed -= Refresh;
    }
}
