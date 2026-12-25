using CommunityToolkit.Mvvm.ComponentModel;

namespace MudPlay.ViewModels.DebuffWatchdog;

// One bar under "On <boss>": how much of a debuff's time is left, or why it is down.
public sealed partial class DebuffTimerRowViewModel : ObservableObject
{
    public DebuffTimerRowViewModel(string code, string name)
    {
        Code = code;
        Name = name;
    }

    public string Code { get; }
    public string Name { get; }

    // 0..1 of the debuff's full time still to run.
    [ObservableProperty] private double _fraction;
    [ObservableProperty] private string _timeText = string.Empty;
}
