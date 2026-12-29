using System.Collections.ObjectModel;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Discord;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Services.Discord;
using MudPlay.Views.Settings;

namespace MudPlay.ViewModels.Settings;

// "Discord" tab — a master switch, the destinations (each a Discord webhook), one
// row per moment the client can post with the destination it goes to, and the
// watched-item list. Persists as the "Discord" entry in CharacterProfile.Settings,
// storing only the moments changed from their defaults; the webhook addresses are
// saved encrypted. DiscordNotifier reads it once it is told it changed.
public sealed partial class DiscordSectionViewModel : SettingsSectionViewModel
{
    public const string TabKey = "Discord";

    private readonly ProfileService _profile;
    private readonly Func<string, string> _protect;
    private readonly Func<string, string?> _unprotect;
    private readonly Func<string, string, DiscordPost, Task<string?>> _sendTest;
    private readonly Func<DiscordNotifier.Identity> _identity;
    private readonly Action _applied;
    private bool _suppressDirty;
    private bool _dirty;

    public override string Id => "discord";
    public override string Title => "Discord";
    public override bool IsDirty => _dirty;
    protected override Control BuildView() => new DiscordSectionView { DataContext = this };

    public override IEnumerable<string> SearchableLabels =>
        new[] { "Discord", "Webhook", "Notification", "Alert", "Mention", "Ping", "Status report", "Watched items" }
            .Concat(DiscordEvents.All.Select(e => e.Label));

    public bool HasProfile => _profile.Current is not null;

    [ObservableProperty] private bool _discordEnabled = true;
    [ObservableProperty] private string _watchedItemsText = string.Empty;

    public ObservableCollection<DiscordDestinationRowViewModel> Destinations { get; } = new();
    public bool HasNoDestinations => Destinations.Count == 0;

    // The destinations' names in their order, which every moment row picks from.
    private readonly ObservableCollection<string> _names = new();

    public IReadOnlyList<DiscordEventGroup> Groups { get; }
    private readonly List<DiscordEventRowViewModel> _rows = new();

    public DiscordSectionViewModel() : this(
        AppServices.Current.Profile, AppServices.Current.Passwords.Protect, AppServices.Current.Passwords.Unprotect,
        AppServices.Current.DiscordSender.SendNowAsync, AppServices.Current.DiscordIdentity,
        AppServices.Current.Discord.Invalidate) { }

    // sendTest posts a card straight away and answers null or what went wrong;
    // applied tells the notifier its kept copy of the settings is out of date.
    public DiscordSectionViewModel(ProfileService profile, Func<string, string> protect, Func<string, string?> unprotect,
        Func<string, string, DiscordPost, Task<string?>> sendTest, Func<DiscordNotifier.Identity> identity, Action applied)
    {
        ArgumentNullException.ThrowIfNull(profile);
        _profile = profile;
        _protect = protect;
        _unprotect = unprotect;
        _sendTest = sendTest;
        _identity = identity;
        _applied = applied;

        _suppressDirty = true;
        foreach (DiscordEvent moment in DiscordEvents.All)
            _rows.Add(new DiscordEventRowViewModel(moment, new DiscordEventSettings { Every = moment.DefaultEvery }, _names, MarkDirty));
        Groups = _rows.GroupBy(r => r.Event.Group).Select(g => new DiscordEventGroup(g.Key, g.ToList())).ToList();
        _suppressDirty = false;
        Destinations.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasNoDestinations));
        Reload();

        _profile.ProfileLoaded += OnProfileChanged;
        _profile.ProfileClosed += Reload;
        OnDispose(() =>
        {
            _profile.ProfileLoaded -= OnProfileChanged;
            _profile.ProfileClosed -= Reload;
        });
    }

    public override string? SaveWarning =>
        Destinations.Any(d => d.WebhookUrl.Trim().Length > 0 && !DiscordWebhookSender.IsWebhookUrl(d.WebhookUrl))
            ? "A destination's webhook address isn't a Discord webhook address, so nothing will post there."
        : Destinations.Any(d => d.NameTaken)
            ? "Two destinations share a name, so the moments that pick it all go to the first of them."
        : null;

    [RelayCommand]
    private void AddDestination()
    {
        int n = Destinations.Count + 1;
        while (Destinations.Any(d => d.Name.Trim().Equals($"Discord {n}", StringComparison.OrdinalIgnoreCase))) n++;
        AddRow($"Discord {n}", string.Empty, string.Empty, string.Empty);
        MarkDirty();
    }

    private void AddRow(string name, string url, string mention, string postAs)
    {
        DiscordDestinationRowViewModel row = new(name, url, mention, postAs, OnRenamed, MarkDirty, SendTest, RemoveRow);
        Destinations.Add(row);
        _names.Add(name);
        CheckNames();
    }

    private static bool SameName(string a, string b) => a.Trim().Equals(b.Trim(), StringComparison.OrdinalIgnoreCase);

    private void CheckNames()
    {
        foreach (DiscordDestinationRowViewModel row in Destinations)
            row.NameTaken = row.Name.Trim().Length > 0 && Destinations.Any(d => d != row && SameName(d.Name, row.Name));
    }

    // A rename carries the moments that went to the old name with it.
    private void OnRenamed(DiscordDestinationRowViewModel row, string oldName, string newName)
    {
        int index = Destinations.IndexOf(row);
        if (index < 0) return;
        // While another destination shares the old name, the moments on it may be that
        // one's: they stay put rather than be carried off.
        bool shared = Destinations.Any(d => d != row && d.Name == oldName);
        List<DiscordEventRowViewModel> following = shared ? new() : _rows.Where(r => r.Destination == oldName).ToList();
        _names[index] = newName;
        foreach (DiscordEventRowViewModel r in following) r.Destination = newName;
        CheckNames();
    }

    private void RemoveRow(DiscordDestinationRowViewModel row)
    {
        int index = Destinations.IndexOf(row);
        if (index < 0) return;
        foreach (DiscordEventRowViewModel r in _rows.Where(r => r.Destination == row.Name)) r.Destination = null;
        _names.RemoveAt(index);
        Destinations.RemoveAt(index);
        CheckNames();
        MarkDirty();
    }

    private async Task<string?> SendTest(DiscordDestinationRowViewModel row)
    {
        DiscordPost post = DiscordNotifier.TestPost(row.PostAs, row.MentionUserId, _identity(), DateTimeOffset.Now);
        string? error = await _sendTest(row.Name.Trim(), row.WebhookUrl.Trim(), post);
        AppServices.CurrentOrNull?.Log.Info("Discord", error is null
            ? $"Test message sent to {row.Name.Trim()}."
            : $"Test message to {row.Name.Trim()} not sent: {error}");
        return error;
    }

    public override void Apply()
    {
        if (_profile.Current is not { } profile) return;
        DiscordSettings dto = new()
        {
            Enabled = DiscordEnabled,
            Destinations = Destinations.Select(d => new DiscordDestinationSettings
            {
                Name = d.Name.Trim(),
                EncryptedWebhookUrl = d.WebhookUrl.Trim().Length == 0 ? string.Empty : _protect(d.WebhookUrl.Trim()),
                MentionUserId = d.MentionUserId.Trim(),
                PostAs = d.PostAs.Trim(),
            }).ToList(),
            WatchedItems = WatchedItemsText.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
        };
        foreach (DiscordEventRowViewModel row in _rows)
            if (!row.IsDefault) dto.Events[row.Event.Id] = row.ToSettings();

        profile.Settings ??= new();
        profile.Settings[TabKey] = SettingsSection.ToElement(dto);
        _profile.Save();
        _applied();
        ClearDirty();
    }

    public override void Discard() => Reload();

    private void OnProfileChanged(CharacterProfile _) => Reload();

    private void Reload()
    {
        DiscordSettings settings = SettingsSection.Read<DiscordSettings>(_profile.Current, TabKey);
        _suppressDirty = true;
        DiscordEnabled = settings.Enabled;
        Destinations.Clear();
        _names.Clear();
        foreach (DiscordDestinationSettings d in settings.Destinations)
        {
            string url = string.IsNullOrEmpty(d.EncryptedWebhookUrl) ? string.Empty : _unprotect(d.EncryptedWebhookUrl) ?? string.Empty;
            AddRow(d.Name, url, d.MentionUserId, d.PostAs);
        }
        foreach (DiscordEventRowViewModel row in _rows) row.Load(DiscordNotifier.SettingFor(settings, row.Event));
        WatchedItemsText = string.Join('\n', settings.WatchedItems);
        _suppressDirty = false;
        ClearDirty();
        OnPropertyChanged(nameof(HasProfile));
    }

    private void ClearDirty()
    {
        _dirty = false;
        OnPropertyChanged(nameof(IsDirty));
    }

    private void MarkDirty()
    {
        if (_suppressDirty || _dirty) return;
        _dirty = true;
        OnPropertyChanged(nameof(IsDirty));
    }

    partial void OnDiscordEnabledChanged(bool value) => MarkDirty();
    partial void OnWatchedItemsTextChanged(string value) => MarkDirty();
}
