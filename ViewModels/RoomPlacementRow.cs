using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Game.Map;

namespace MudPlay.ViewModels;

// One row of RoomPlacementDialogViewModel: what wants a room, and the room typed for it.
public sealed partial class RoomPlacementRow(string what, string detail, Func<RoomKey, string?> roomName) : ObservableObject
{
    public string What { get; } = what;
    public string Detail { get; } = detail;
    [ObservableProperty] private string _roomText = string.Empty;
    [ObservableProperty] private bool _skip;

    // The typed room's name, so a wrong number shows before OK.
    public string RoomNameText =>
        RoomKey.TryParseWire(RoomText.Trim(), out RoomKey k) ? roomName(k) ?? "not on the map" : string.Empty;

    partial void OnRoomTextChanged(string value) => OnPropertyChanged(nameof(RoomNameText));
}
