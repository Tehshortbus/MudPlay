using System.Collections.Generic;
using MudPlay.Services;

namespace MudPlay.Models.Profile;

// Settings → Discord: where the client posts (the destinations, each a Discord
// webhook) and which moments it posts, each to the destination it names. A moment
// with no entry here is off, so a moment added later needs no migration. Persists
// as the "Discord" entry in CharacterProfile.Settings; DiscordNotifier reads it
// through a delegate and keeps it until told it changed.
public sealed class DiscordSettings
{
    // Master switch: off posts nothing, the trigger and event messages included.
    public bool Enabled { get; set; } = true;

    public List<DiscordDestinationSettings> Destinations { get; set; } = new();

    // Keyed by moment id (Game.Discord.DiscordEvents).
    public Dictionary<string, DiscordEventSettings> Events { get; set; } = new();

    // Item names the Watched items moment posts for, as the game prints them. A *
    // stands for any run of characters.
    public List<string> WatchedItems { get; set; } = new();
}

// One place to post. The webhook address is a key to the channel — anyone holding
// it can post there — so it is kept encrypted like the BBS passwords, never in the
// clear (PasswordProtector).
public sealed class DiscordDestinationSettings
{
    public string Name { get; set; } = string.Empty;
    public string EncryptedWebhookUrl { get; set; } = string.Empty;

    // A Discord user's numeric id. A moment ticked to mention pings them.
    public string MentionUserId { get; set; } = string.Empty;

    // The name the posts appear under; blank is the character's name.
    public string PostAs { get; set; } = string.Empty;
}

// One moment as the user set it. Every is the size of the counted moments (every N
// kills / laps) and the status report's interval in minutes; unused by the rest.
public sealed class DiscordEventSettings
{
    public bool Enabled { get; set; }
    public string Destination { get; set; } = string.Empty;
    public bool Mention { get; set; }
    [SettingRange(0, 1_000_000)]
    public int Every { get; set; }
}
