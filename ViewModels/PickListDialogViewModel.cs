using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Services;

namespace MudPlay.ViewModels;

// A ticked list to choose from: OK returns the indexes of the ticked rows, in order;
// closing the window, or Cancel, returns none.
public sealed partial class PickListDialogViewModel : ObservableObject, IDialogViewModel<IReadOnlyList<int>>
{
    public event Action<IReadOnlyList<int>>? CloseRequested;

    public PickListDialogViewModel(string title, string intro, string okLabel,
        IEnumerable<(string Label, string Detail)> rows, bool ticked = true)
    {
        Title = title;
        Intro = intro;
        OkLabel = okLabel;
        foreach ((string label, string detail) in rows) Rows.Add(new PickListRow(label, detail) { IsChecked = ticked });
    }

    public string Title { get; }
    public string Intro { get; }
    public string OkLabel { get; }
    public ObservableCollection<PickListRow> Rows { get; } = new();

    [RelayCommand]
    private void TickAll(bool? on)
    {
        foreach (PickListRow r in Rows) r.IsChecked = on ?? true;
    }

    [RelayCommand]
    private void Ok() =>
        CloseRequested?.Invoke(Rows.Select((r, i) => (r, i)).Where(p => p.r.IsChecked).Select(p => p.i).ToList());

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(Array.Empty<int>());
}
