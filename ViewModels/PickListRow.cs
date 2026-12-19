using CommunityToolkit.Mvvm.ComponentModel;

namespace MudPlay.ViewModels;

// One row of a ticked list (PickListDialogViewModel, the MegaMUD install import).
public sealed partial class PickListRow(string label, string detail) : ObservableObject
{
    public string Label { get; } = label;
    public string Detail { get; } = detail;
    public bool HasDetail => Detail.Length > 0;
    [ObservableProperty] private bool _isChecked;
}
