using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Services;

namespace MudPlay.ViewModels;

// What the trainer dialog asks for: the levels a room trains, or the mark taken
// off. Null (Cancel, the window's X) changes nothing.
public sealed record TrainerMark(int MinLevel, int MaxLevel, bool Remove = false);

// Mark a room of the map as a trainer, with the levels it trains, as the game data
// has a trainer: a shop of type 8 with its lowest and highest level.
public sealed partial class TrainerMarkDialogViewModel : ObservableObject, IDialogViewModel<TrainerMark>
{
    public event Action<TrainerMark?>? CloseRequested;

    public string Title => "Mark as trainer";
    public string Body { get; }
    public bool IsMarked { get; }

    [ObservableProperty] private int _minLevel;
    [ObservableProperty] private int _maxLevel;

    public TrainerMarkDialogViewModel(string roomName, (int Min, int Max)? marked)
    {
        Body = $"Which levels does the trainer in {roomName} train? A character trains here to any level from the lowest "
            + "to the highest.";
        IsMarked = marked is not null;
        MinLevel = marked?.Min ?? 1;
        MaxLevel = marked?.Max ?? 10;
    }

    [RelayCommand] private void Save() => CloseRequested?.Invoke(new TrainerMark(MinLevel, Math.Max(MinLevel, MaxLevel)));
    [RelayCommand] private void Remove() => CloseRequested?.Invoke(new TrainerMark(0, 0, Remove: true));
    [RelayCommand] private void Cancel() => CloseRequested?.Invoke(null);
}
