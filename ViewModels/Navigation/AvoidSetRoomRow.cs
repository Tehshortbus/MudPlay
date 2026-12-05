using MudPlay.Game.Map;

namespace MudPlay.ViewModels.Navigation;

// One room of the avoided-room set being edited (AvoidSetEditorDialogViewModel).
public sealed record AvoidSetRoomRow(RoomKey Key, string Name)
{
    public string KeyText => Key.ToString();
}
