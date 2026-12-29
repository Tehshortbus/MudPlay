using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Discord;
using MudPlay.Services.Discord;

namespace MudPlay.ViewModels.Settings;

// One Discord destination on the Discord tab: its name (what the moments pick it
// by), the webhook address (shown masked unless Show is ticked), who a mention
// pings and the name posts go out under. Send test posts a card to it as it stands
// on screen, saved or not.
public sealed partial class DiscordDestinationRowViewModel : ObservableObject
{
    private readonly Action<DiscordDestinationRowViewModel, string, string> _renamed;
    private readonly Action _changed;
    private readonly Func<DiscordDestinationRowViewModel, Task<string?>> _test;
    private readonly Action<DiscordDestinationRowViewModel> _remove;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UrlProblem), nameof(HasUrlProblem))]
    private string _name;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UrlProblem), nameof(HasUrlProblem))]
    [NotifyCanExecuteChangedFor(nameof(SendTestCommand))]
    private string _webhookUrl;
    [ObservableProperty] private bool _showUrl;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UrlProblem), nameof(HasUrlProblem))]
    private string _mentionUserId;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UrlProblem), nameof(HasUrlProblem))]
    private string _postAs;
    [ObservableProperty] private string _testResult = string.Empty;

    // Another destination has this row's name, so the moments can't tell them
    // apart. Set by the tab, which sees every row.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UrlProblem), nameof(HasUrlProblem))]
    private bool _nameTaken;

    public DiscordDestinationRowViewModel(string name, string webhookUrl, string mentionUserId, string postAs,
        Action<DiscordDestinationRowViewModel, string, string> renamed, Action changed,
        Func<DiscordDestinationRowViewModel, Task<string?>> test, Action<DiscordDestinationRowViewModel> remove)
    {
        _name = name;
        _webhookUrl = webhookUrl;
        _mentionUserId = mentionUserId;
        _postAs = postAs;
        _renamed = renamed;
        _changed = changed;
        _test = test;
        _remove = remove;
    }

    // What is wrong with the row as typed, shown under it: the first problem only.
    public string UrlProblem =>
        string.IsNullOrWhiteSpace(Name) ? "Give this destination a name: the moments below pick it by name."
        : NameTaken ? "Another destination has this name. Give each one its own, so the moments can tell them apart."
        : string.IsNullOrWhiteSpace(WebhookUrl) ? "Paste the channel's webhook address to post here (How do I get a webhook address?, above)."
        : !DiscordWebhookSender.IsWebhookUrl(WebhookUrl) ? "That isn't a Discord webhook address. It starts https://discord.com/api/webhooks/ — use Copy Webhook URL in Discord."
        : MentionUserId.Trim().Length > 0 && !DiscordNotifier.IsUserId(MentionUserId.Trim())
            ? "A Discord user id is a long number, like 123456789012345678 (Developer Mode → right-click the user → Copy User ID)."
        : !DiscordNotifier.IsPostName(PostAs)
            ? "Discord refuses a post name holding \"discord\" or \"clyde\"; posts go out under the character's name instead."
        : string.Empty;

    public bool HasUrlProblem => UrlProblem.Length > 0;

    private bool CanSendTest() => DiscordWebhookSender.IsWebhookUrl(WebhookUrl);

    [RelayCommand(CanExecute = nameof(CanSendTest))]
    private async Task SendTest()
    {
        TestResult = "Sending…";
        string? error = await _test(this);
        TestResult = error ?? "Sent. Look in the channel.";
    }

    [RelayCommand]
    private void Remove() => _remove(this);

    partial void OnNameChanged(string? oldValue, string newValue)
    {
        _renamed(this, oldValue ?? string.Empty, newValue);
        _changed();
    }

    partial void OnWebhookUrlChanged(string value)
    {
        TestResult = string.Empty;
        _changed();
    }

    partial void OnMentionUserIdChanged(string value) => _changed();
    partial void OnPostAsChanged(string value) => _changed();
}
