using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.ViewModels;

// Asked which way the map draws an exit the game took by a typed command rather
// than a direction ("borrow skiff"): the command says nothing of where the room
// lies. Teleport saves it as a jump to another area; closing it, or Not an exit,
// draws none.
public sealed partial class DirectionPickDialogViewModel : ObservableObject, IDialogViewModel<Direction?>
{
    public event Action<Direction?>? CloseRequested;

    public string Title { get; }
    public string Body { get; }

    public DirectionPickDialogViewModel(string title, string body)
    {
        Title = title;
        Body = body;
    }

    [RelayCommand]
    private void Pick(string token)
    {
        if (DirectionExtensions.TryFromToken(token, out Direction dir)) CloseRequested?.Invoke(dir);
    }

    // A jump to another area: saved as a teleport, drawn as no line.
    [RelayCommand]
    private void Teleport() => CloseRequested?.Invoke(Direction.Teleport);

    [RelayCommand]
    private void NotAnExit() => CloseRequested?.Invoke(null);
}
