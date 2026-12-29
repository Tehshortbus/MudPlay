using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Game.Discord;
using MudPlay.Models.Profile;

namespace MudPlay.ViewModels.Settings;

// One moment on the Discord tab: whether it posts, to which destination (blank is
// the first one), whether it pings the destination's user, and for the counted
// moments and the status report how often.
public sealed partial class DiscordEventRowViewModel : ObservableObject
{
    private readonly Action _changed;

    public DiscordEvent Event { get; }
    public string Label => Event.Label;
    public string Description => Event.Description;
    public bool HasEvery => Event.HasEvery;
    public string EveryUnit => Event.Id == DiscordEvents.StatusReport ? "minutes" : Event.Id == DiscordEvents.KillMilestone ? "kills" : "laps";

    // The destinations' names, shared by every row and kept in step by the tab.
    public ObservableCollection<string> Destinations { get; }

    [ObservableProperty] private bool _enabled;
    [ObservableProperty] private string? _destination;
    [ObservableProperty] private bool _mention;
    [ObservableProperty] private int _every;

    public DiscordEventRowViewModel(DiscordEvent moment, DiscordEventSettings set, ObservableCollection<string> destinations, Action changed)
    {
        Event = moment;
        Destinations = destinations;
        _changed = changed;
        Load(set);
    }

    public void Load(DiscordEventSettings set)
    {
        Enabled = set.Enabled;
        Destination = Destinations.FirstOrDefault(d => d.Equals(set.Destination, StringComparison.OrdinalIgnoreCase));
        Mention = set.Mention;
        Every = set.Every > 0 ? set.Every : Event.DefaultEvery;
    }

    public DiscordEventSettings ToSettings() => new()
    {
        Enabled = Enabled,
        Destination = Destination ?? string.Empty,
        Mention = Mention,
        Every = HasEvery ? Math.Max(1, Every) : 0,
    };

    // Exactly the catalogue default, so nothing need be saved.
    public bool IsDefault => !Enabled && string.IsNullOrEmpty(Destination) && !Mention && (!HasEvery || Every == Event.DefaultEvery);

    partial void OnEnabledChanged(bool value) => _changed();
    partial void OnDestinationChanged(string? value) => _changed();
    partial void OnMentionChanged(bool value) => _changed();
    partial void OnEveryChanged(int value) => _changed();
}
