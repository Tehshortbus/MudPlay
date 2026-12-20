using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Services;

namespace MudPlay.ViewModels;

public enum UnsavedChangesChoice { KeepEditing, Save, Discard }

// Asked when Esc would close a window that holds unsaved edits. The window's X and
// Esc here both mean Keep editing: a second stray key must not lose the edits.
public sealed partial class UnsavedChangesDialogViewModel : ObservableObject, IDialogViewModel<UnsavedChangesChoice>
{
    public event Action<UnsavedChangesChoice>? CloseRequested;

    public string Title { get; }
    public string Body { get; }

    public UnsavedChangesDialogViewModel(string what)
    {
        Title = $"Close {what}";
        Body = $"{what} has changes that are not saved.";
    }

    [RelayCommand] private void Save() => CloseRequested?.Invoke(UnsavedChangesChoice.Save);
    [RelayCommand] private void Discard() => CloseRequested?.Invoke(UnsavedChangesChoice.Discard);
    [RelayCommand] private void KeepEditing() => CloseRequested?.Invoke(UnsavedChangesChoice.KeepEditing);
}
