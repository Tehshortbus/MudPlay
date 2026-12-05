using Avalonia.Controls;
using MudPlay.Services;
using MudPlay.ViewModels.Navigation;

namespace MudPlay.Views.Navigation;

public sealed partial class AvoidSetEditorDialog : Window
{
    // While this dialog is open the Navigation map's left-clicks come here first
    // (AppServices.TryCaptureMapRoom), so a clicked room joins or leaves the set being
    // edited; with map picking off the editor turns them down and the map has them.
    private Func<Game.Map.RoomKey, bool>? _capture;

    public AvoidSetEditorDialog()
    {
        InitializeComponent();
        Opened += (_, _) =>
        {
            if (DataContext is not AvoidSetEditorDialogViewModel vm) return;
            _capture = vm.OnMapRoomPicked;
            AppServices.CurrentOrNull?.SetMapRoomCaptureSink(_capture);
        };
        Closed += (_, _) =>
        {
            if (_capture is { } capture) AppServices.CurrentOrNull?.ClearMapRoomCaptureSink(capture);
        };
    }
}
