using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.ViewModels;

// What an import couldn't place on the map (a MegaMUD GOTO, a loop's start room):
// one row each, for the user to type the room as map/room or tick Skip. OK returns
// a room per row, null where skipped; closing the window skips them all.
public sealed partial class RoomPlacementDialogViewModel : ObservableObject, IDialogViewModel<IReadOnlyList<RoomKey?>>
{
    private readonly Func<RoomKey, string?> _roomName;

    public event Action<IReadOnlyList<RoomKey?>>? CloseRequested;

    // roomName gives a room's name, or null when it isn't on the map.
    public RoomPlacementDialogViewModel(string title, string intro, IEnumerable<(string What, string Detail)> rows,
        Func<RoomKey, string?> roomName)
    {
        Title = title;
        Intro = intro;
        _roomName = roomName;
        foreach ((string what, string detail) in rows) Rows.Add(new RoomPlacementRow(what, detail, roomName));
    }

    public string Title { get; }
    public string Intro { get; }
    public ObservableCollection<RoomPlacementRow> Rows { get; } = new();
    [ObservableProperty] private string _error = string.Empty;

    [RelayCommand]
    private void SkipEvery()
    {
        foreach (RoomPlacementRow r in Rows) r.Skip = true;
    }

    [RelayCommand]
    private void Ok()
    {
        List<RoomKey?> rooms = new();
        foreach (RoomPlacementRow r in Rows)
        {
            if (r.Skip || r.RoomText.Trim().Length == 0)
            {
                rooms.Add(null);
                continue;
            }
            if (!RoomKey.TryParseWire(r.RoomText.Trim(), out RoomKey k) || _roomName(k) is null)
            {
                Error = $"'{r.RoomText}' ({r.What}) isn't a room in the map data: type map/room, e.g. 1/2150, or tick Skip.";
                return;
            }
            rooms.Add(k);
        }
        CloseRequested?.Invoke(rooms);
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(Rows.Select(_ => (RoomKey?)null).ToList());
}
