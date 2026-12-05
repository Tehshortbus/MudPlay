using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace MudPlay.ViewModels.Navigation;

// One chip: a set, lit while it's on. Click puts it on or takes it off; its right-click
// edits or deletes the set.
public sealed partial class AvoidSetChipViewModel : ObservableObject
{
    private readonly Func<bool> _toggle;
    private readonly Action _edit;
    private readonly Action _delete;

    public AvoidSetChipViewModel(string name, bool isOn, bool isAvailable, string tip, Func<bool> toggle, Action edit, Action delete)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        IsOn = isOn;
        IsAvailable = isAvailable;
        Tip = tip;
        _toggle = toggle ?? throw new ArgumentNullException(nameof(toggle));
        _edit = edit ?? throw new ArgumentNullException(nameof(edit));
        _delete = delete ?? throw new ArgumentNullException(nameof(delete));
    }

    public string Name { get; }

    public bool IsOn { get; }

    // The loaded game data has at least one of its rooms.
    public bool IsAvailable { get; }

    public string Tip { get; }

    [RelayCommand]
    private void Toggle() => _toggle();

    [RelayCommand]
    private void Edit() => _edit();

    [RelayCommand]
    private void Delete() => _delete();
}
