using MudPlay.Models.Settings;
using MudPlay.ViewModels;

namespace MudPlay.Services;

// Routes "are you sure?" prompts through a single per-action API so the many
// call sites (window close, disconnect command, settings apply, list-row
// deletes) all check the same flag and surface the same dialog. Each method
// short-circuits to true when its corresponding Settings flag is off, so callers
// can always await and act on the bool without branching on the setting
// themselves.
//
// Owns the live ConfirmSettings mirror that AppServices hydrates from
// SettingsService on startup and on every Global-tier write — the BBS section's
// confirm checkboxes feed in through that same path.
public sealed class ConfirmService
{
    private readonly DialogService _dialogs;

    // Live mirror of the persisted Global-tier confirm flags.
    public ConfirmSettings Settings { get; private set; } = new();

    public ConfirmService(DialogService dialogs)
    {
        ArgumentNullException.ThrowIfNull(dialogs);
        _dialogs = dialogs;
    }

    // Replace the live settings — called by AppServices on profile / global-settings change.
    public void ApplyFrom(ConfirmSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Settings = settings;
    }

    // Prompt before the app exits. Returns true if the close should proceed
    // (either the setting is off or the user clicked Yes). Asked only for a close
    // the user started (window X, File → Quit); a shutdown the client starts
    // itself doesn't call it.
    public Task<bool> ConfirmExitAsync()
        => Settings.ConfirmExit
            ? PromptAsync("Exit MudPlay", "Are you sure you want to exit?", "Exit")
            : Task.FromResult(true);

    // Prompt before a user-initiated disconnect. App-initiated disconnects
    // (carrier-lost auto-reconnect cycle, remote @hangup, the low-HP emergency
    // hang-up) must NOT call this — only the toolbar / hotkey / menu paths the
    // user triggered should.
    public Task<bool> ConfirmHangupAsync()
        => Settings.ConfirmHangup
            ? PromptAsync("Disconnect", "Are you sure you want to disconnect from the BBS?", "Disconnect")
            : Task.FromResult(true);

    // Prompt before the Settings window's OK / Apply writes the changes.
    public Task<bool> ConfirmSaveAsync()
        => Settings.ConfirmSaveSettings
            ? PromptAsync("Save settings", "Save your changes?", "Save")
            : Task.FromResult(true);

    // Prompt before a destructive delete. what names the thing being removed so
    // the dialog reads naturally ("Are you sure you want to delete loop "Arena"?").
    public Task<bool> ConfirmDeleteAsync(string what)
        => Settings.ConfirmDeletes
            ? PromptAsync("Delete", $"Are you sure you want to delete {what}?", "Delete")
            : Task.FromResult(true);

    // Generic Yes/No prompt for one-off cases that don't have a dedicated
    // Settings.Confirm* toggle (e.g. "apply changes to the running loop now?").
    // Always prompts — there's no per-call skip flag — so callers that need a
    // user-controllable skip should add their own bool setting and gate on it.
    public Task<bool> ConfirmAsync(string title, string body, string yesLabel = "Yes")
        => PromptAsync(title, body, yesLabel);

    // The same, with both buttons named for what they do.
    public Task<bool> ChooseAsync(string title, string body, string yesLabel, string noLabel)
        => PromptAsync(title, body, yesLabel, noLabel);

    // Asked when Esc would close a window with unsaved edits; always asked, since
    // the alternative is losing them silently. Closing the prompt keeps editing.
    public async Task<UnsavedChangesChoice> AskUnsavedChangesAsync(string what, IReadOnlyList<string> changed)
        => await _dialogs.OpenWindowAsync<UnsavedChangesDialogViewModel, UnsavedChangesChoice>(new(what, changed));

    private async Task<bool> PromptAsync(string title, string body, string yesLabel, string noLabel = "No")
    {
        ConfirmDialogViewModel vm = new(title, body, yesLabel: yesLabel, noLabel: noLabel);
        return await _dialogs.OpenWindowAsync<ConfirmDialogViewModel, bool>(vm);
    }
}
