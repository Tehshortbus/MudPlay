using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Services;

namespace MudPlay.ViewModels;

// One clash an import found with what MudPlay already has: Skip or Replace this one,
// or Skip all / Replace all for every clash of the kind still to come. Closing the
// window skips it.
public sealed partial class ImportConflictDialogViewModel : ObservableObject, IDialogViewModel<ImportConflictAnswer>
{
    public event Action<ImportConflictAnswer>? CloseRequested;

    public ImportConflictDialogViewModel(string title, string body, string replaceLabel = "Replace", int remaining = 0)
    {
        Title = title;
        Body = body;
        ReplaceLabel = replaceLabel;
        ReplaceAllLabel = replaceLabel + " all";
        RemainingText = remaining > 1 ? $"{remaining} clashes of this kind are left, this one included." : string.Empty;
    }

    // An ImportConflicts that asks through this dialog.
    public static ImportConflicts Asking(DialogService dialogs) =>
        new((title, body, replaceLabel, remaining) =>
            dialogs.OpenWindowAsync<ImportConflictDialogViewModel, ImportConflictAnswer>(
                new ImportConflictDialogViewModel(title, body, replaceLabel, remaining)));

    public string Title { get; }
    public string Body { get; }
    public string ReplaceLabel { get; }
    public string ReplaceAllLabel { get; }
    public string RemainingText { get; }
    public bool HasRemaining => RemainingText.Length > 0;

    [RelayCommand] private void Skip() => CloseRequested?.Invoke(ImportConflictAnswer.Skip);
    [RelayCommand] private void Replace() => CloseRequested?.Invoke(ImportConflictAnswer.Replace);
    [RelayCommand] private void SkipAll() => CloseRequested?.Invoke(ImportConflictAnswer.SkipAll);
    [RelayCommand] private void ReplaceAll() => CloseRequested?.Invoke(ImportConflictAnswer.ReplaceAll);
}
