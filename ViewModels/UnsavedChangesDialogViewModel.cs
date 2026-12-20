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

    public UnsavedChangesDialogViewModel(string what, IReadOnlyList<string> changed)
    {
        Title = $"Close {what}";
        Body = changed.Count == 0
            ? $"{what} has changes that are not saved."
            : $"{what} has changes that are not saved in: {string.Join(", ", changed)}.";
    }

    [RelayCommand] private void Save() => CloseRequested?.Invoke(UnsavedChangesChoice.Save);
    [RelayCommand] private void Discard() => CloseRequested?.Invoke(UnsavedChangesChoice.Discard);
    [RelayCommand] private void KeepEditing() => CloseRequested?.Invoke(UnsavedChangesChoice.KeepEditing);
}
