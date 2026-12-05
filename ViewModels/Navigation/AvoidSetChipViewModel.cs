using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;

namespace MudPlay.ViewModels.Navigation;

// One chip: a set, lit while it's on. Click puts it on or takes it off; a set of the
// player's own can be deleted.
public sealed partial class AvoidSetChipViewModel : ObservableObject
{
    private readonly Func<bool> _toggle;
    private readonly Action? _delete;

    public AvoidSetChipViewModel(AvoidRoomSet set, bool isOn, bool isAvailable, string tip, Func<bool> toggle, Action? delete)
    {
        ArgumentNullException.ThrowIfNull(set);
        Name = set.Name;
        IsOn = isOn;
        IsAvailable = isAvailable;
        Tip = tip;
        _toggle = toggle ?? throw new ArgumentNullException(nameof(toggle));
        _delete = delete;
    }

    public string Name { get; }

    public bool IsOn { get; }

    // The loaded game data has at least one of its rooms.
    public bool IsAvailable { get; }

    public string Tip { get; }

    public bool CanDelete => _delete is not null;

    [RelayCommand]
    private void Toggle() => _toggle();

    [RelayCommand]
    private void Delete() => _delete?.Invoke();
}
