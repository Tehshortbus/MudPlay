using System.Text;
using System.Text.RegularExpressions;
using MudPlay.Game.Remote;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Services.Discord;

namespace MudPlay.Game.Discord;

// Decides whether a moment posts to Discord and where, and writes it as the card
// Discord shows: the moment's title, a colour for its group, the details, and the
// character and BBS:realm in the footer. Holds no network code: post hands the
// card to the sender's queue, which returns at once.
//
// UI thread only, like the signals that feed it.
//
// Settings are read through a delegate once and kept until Invalidate, so a moment
// on a busy path (every kill counts toward the kill milestone) never re-parses the
// profile or decrypts a webhook address. Chat lines are gathered for ChatBatchWindow
// and posted as one card per channel, so a busy gossip channel is a post every few
// seconds rather than one a line, which Discord would hold back.
public sealed class DiscordNotifier
{
    public static readonly TimeSpan ChatBatchWindow = TimeSpan.FromSeconds(5);
    private const int ChatBatchFlushAt = 3500;

    // The character the posts are for, and the BBS:realm it plays on.
    public readonly record struct Identity(string Character, string Where);

    private readonly Func<DiscordSettings> _settings;
    private readonly Func<string, string?> _unprotect;
    private readonly Action<string, string, DiscordPost> _post;
    private readonly Func<Identity> _identity;
    private readonly Func<TimeSpan, Action, IDisposable> _arm;
    private readonly Func<DateTimeOffset> _clock;
    private readonly LogService? _log;

    private Resolved? _cached;
    private int _kills;
    private DateTimeOffset? _statusFrom;
    private readonly Dictionary<string, StringBuilder> _chat = new(StringComparer.Ordinal);
    private IDisposable? _chatFlush;

    private sealed record Destination(string Name, string Url, string MentionUserId, string PostAs);

    private sealed record Resolved(DiscordSettings Settings, IReadOnlyList<Destination> Destinations, IReadOnlyList<Regex> Watched);

    // post takes the destination's name (for the log), its webhook address and the
    // card. unprotect opens a saved address (PasswordProtector.Unprotect). arm runs
    // a tick once after a delay; disposing what it returns cancels it.
    public DiscordNotifier(
        Func<DiscordSettings> settings, Func<string, string?> unprotect, Action<string, string, DiscordPost> post,
        Func<Identity> identity, Func<TimeSpan, Action, IDisposable>? arm = null,
        Func<DateTimeOffset>? clock = null, LogService? log = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(unprotect);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(identity);
        _settings = settings;
        _unprotect = unprotect;
        _post = post;
        _identity = identity;
        _arm = arm ?? DispatcherTicks.Once;
        _clock = clock ?? (static () => DateTimeOffset.Now);
        _log = log;
    }

    // The saved settings changed, or another character loaded.
    public void Invalidate() => _cached = null;

    // The destinations a post can go to: named, with an address that opens and is
    // Discord's. For the bug report, which never shows the address.
    public IReadOnlyList<string> UsableDestinations => Current.Destinations.Select(d => d.Name).ToList();

    private Resolved Current => _cached ??= Resolve(_settings());

    private Resolved Resolve(DiscordSettings settings)
    {
        List<Destination> destinations = new();
        foreach (DiscordDestinationSettings d in settings.Destinations)
        {
            string? url = string.IsNullOrEmpty(d.EncryptedWebhookUrl) ? null : _unprotect(d.EncryptedWebhookUrl);
            if (!DiscordWebhookSender.IsWebhookUrl(url))
            {
                if (!string.IsNullOrEmpty(d.EncryptedWebhookUrl))
                    _log?.Warn("Discord", $"{DisplayName(d.Name)}: its webhook address can't be read or isn't Discord's; nothing posts there.");
                continue;
            }
            destinations.Add(new Destination(DisplayName(d.Name), url!.Trim(), d.MentionUserId.Trim(), d.PostAs.Trim()));
        }
        List<Regex> watched = settings.WatchedItems
            .Where(w => !string.IsNullOrWhiteSpace(w))
            .Select(w => new Regex("^" + Regex.Escape(w.Trim()).Replace(@"\*", ".*") + "$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            .ToList();
        return new Resolved(settings, destinations, watched);
    }

    private static string DisplayName(string name) => string.IsNullOrWhiteSpace(name) ? "(unnamed)" : name.Trim();

    // A moment's setting: the user's entry, or off at its catalogue default. An
    // Every of 0 (a file written by hand) is the moment's default, never "each one".
    public static DiscordEventSettings SettingFor(DiscordSettings settings, DiscordEvent moment) =>
        settings.Events.TryGetValue(moment.Id, out DiscordEventSettings? set)
            ? set.Every > 0 || !moment.HasEvery ? set : new DiscordEventSettings
            {
                Enabled = set.Enabled, Destination = set.Destination, Mention = set.Mention, Every = moment.DefaultEvery,
            }
            : new DiscordEventSettings { Every = moment.DefaultEvery };

    // On and with somewhere to go.
    public bool IsOn(string eventId) => Target(eventId, null) is not null;

    private (Destination Where, DiscordEventSettings Set, DiscordEvent Moment)? Target(string eventId, string? destination)
    {
        if (DiscordEvents.Find(eventId) is not { } moment) return null;
        Resolved current = Current;
        if (!current.Settings.Enabled || current.Destinations.Count == 0) return null;
        DiscordEventSettings set = SettingFor(current.Settings, moment);
        if (!set.Enabled) return null;
        Destination where = Named(current, destination) ?? Named(current, set.Destination) ?? current.Destinations[0];
        return (where, set, moment);
    }

    private static Destination? Named(Resolved current, string? name) =>
        string.IsNullOrWhiteSpace(name) ? null
        : current.Destinations.FirstOrDefault(d => d.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));

    // Post the moment, if Discord and the moment are on.
    public void Notify(string eventId, string title, string? text = null, IReadOnlyList<DiscordPost.Field>? fields = null) =>
        Send(eventId, null, title, text, fields);

    private void Send(string eventId, string? destination, string title, string? text, IReadOnlyList<DiscordPost.Field>? fields)
    {
        if (Target(eventId, destination) is not { } target) return;
        DiscordPost post = Build(target.Moment, target.Where, target.Set.Mention, title, text, fields);
        _log?.Debug("Discord", $"{eventId} → {target.Where.Name}: {title}");
        _post(target.Where.Name, target.Where.Url, post);
    }

    private DiscordPost Build(DiscordEvent moment, Destination where, bool mention, string title, string? text,
        IReadOnlyList<DiscordPost.Field>? fields)
    {
        Identity who = _identity();
        string? userId = mention && IsUserId(where.MentionUserId) ? where.MentionUserId : null;
        return new DiscordPost(
            Content: userId is null ? null : $"<@{userId}>",
            Username: PostName(where.PostAs, who.Character),
            Embeds: [new DiscordPost.Embed(title, text, ColourOf(moment.Group), fields, Footer(who), _clock().ToString("o"))],
            AllowedMentions: userId is null ? DiscordPost.Mentions.None : new DiscordPost.Mentions([], [userId]));
    }

    // The Send test button's card, posted to the destination as it stands on screen.
    public static DiscordPost TestPost(string postAs, string mentionUserId, Identity who, DateTimeOffset now)
    {
        string? userId = IsUserId(mentionUserId.Trim()) ? mentionUserId.Trim() : null;
        return new DiscordPost(
            Content: userId is null ? null : $"<@{userId}>",
            Username: PostName(postAs.Trim(), who.Character),
            Embeds: [new DiscordPost.Embed("MudPlay test message",
                userId is null
                    ? "This destination works. Tick moments on Settings → Discord to post them here."
                    : "This destination works, and the mention above pings the user it names.",
                ColourOf(DiscordEvents.Status), null, Footer(who), now.ToString("o"))],
            AllowedMentions: userId is null ? DiscordPost.Mentions.None : new DiscordPost.Mentions([], [userId]));
    }

    public static bool IsUserId(string? id) => id is { Length: >= 15 and <= 25 } && id.All(char.IsAsciiDigit);

    // Discord refuses a whole post whose name holds "discord" or "clyde", so such a
    // Post as is passed over for the character's name.
    private static string PostName(string postAs, string character) =>
        postAs.Length > 0 && IsPostName(postAs) ? postAs
        : character.Length > 0 && IsPostName(character) ? character
        : "MudPlay";

    public static bool IsPostName(string name) =>
        !name.Contains("discord", StringComparison.OrdinalIgnoreCase) && !name.Contains("clyde", StringComparison.OrdinalIgnoreCase);

    private static DiscordPost.Footer Footer(Identity who) =>
        new(string.Join(" · ", new[] { who.Character, who.Where }.Where(s => s.Length > 0)) is { Length: > 0 } text
            ? text : "MudPlay");

    private static int ColourOf(string group) => group switch
    {
        DiscordEvents.Danger => 0xE74C3C,
        DiscordEvents.Connection => 0x95A5A6,
        DiscordEvents.Progress => 0x2ECC71,
        DiscordEvents.Bosses => 0x9B59B6,
        DiscordEvents.Status => 0x3498DB,
        DiscordEvents.Items => 0xF1C40F,
        DiscordEvents.Chat => 0x1ABC9C,
        DiscordEvents.Remote => 0xE67E22,
        _ => 0x7289DA,
    };

    // ----- Counted moments ---------------------------------------------------

    // A monster died: the kill milestone on every Nth kill since the character loaded.
    public void NoteKill()
    {
        _kills++;
        NoteCount(_kills, DiscordEvents.KillMilestone, $"{_kills:N0} kills", "since this character was loaded");
    }

    // A loop lap finished: the loop milestone on every Nth lap of the running loop.
    public void NoteLap(int completedLaps, string? loopName) =>
        NoteCount(completedLaps, DiscordEvents.LoopMilestone, $"{completedLaps:N0} laps",
            loopName is { Length: > 0 } ? $"of {loopName}" : null);

    private void NoteCount(int count, string eventId, string title, string? text)
    {
        if (count <= 0 || DiscordEvents.Find(eventId) is not { } moment) return;
        int every = SettingFor(Current.Settings, moment).Every;
        if (every > 0 && count % every == 0) Notify(eventId, title, text);
    }

    // Another character loaded: its own settings, kills from zero, and the status
    // report's clock from the next tick.
    public void ResetCounts()
    {
        _kills = 0;
        _statusFrom = null;
        Invalidate();
    }

    // The connection started again: the status report's interval starts over from
    // the next in-game tick, so a report never lands the moment the game is entered.
    public void RestartStatusClock() => _statusFrom = null;

    // ----- Status report ------------------------------------------------------

    // The in-game clock ticked. The first tick starts the report's interval; once
    // it has passed, status builds the card's fields and the report posts.
    public void Tick(Func<IReadOnlyList<DiscordPost.Field>> status)
    {
        if (!IsOn(DiscordEvents.StatusReport))
        {
            _statusFrom = null;
            return;
        }
        DateTimeOffset now = _clock();
        if (_statusFrom is not { } from)
        {
            _statusFrom = now;
            return;
        }
        int minutes = Math.Max(1, SettingFor(Current.Settings, DiscordEvents.Find(DiscordEvents.StatusReport)!).Every);
        if (now - from < TimeSpan.FromMinutes(minutes)) return;
        _statusFrom = now;
        Notify(DiscordEvents.StatusReport, "Status report", null, status());
    }

    // ----- Watched items ------------------------------------------------------

    // An item reached the pack: how says by what means ("picked up", "bought",
    // "handed over by Bob").
    public void ItemObtained(string name, int count, string how)
    {
        if (!IsOn(DiscordEvents.WatchedItem) || string.IsNullOrWhiteSpace(name) || how.Length == 0) return;
        if (!Current.Watched.Any(w => w.IsMatch(name.Trim()))) return;
        string what = count > 1 ? $"{count} × {name.Trim()}" : name.Trim();
        Notify(DiscordEvents.WatchedItem, what, $"{char.ToUpperInvariant(how[0])}{how[1..]}.");
    }

    // ----- Chat -----------------------------------------------------------------

    public static string? ChatEventFor(ChatLogEntry entry) => entry.Channel switch
    {
        // An "@" telepath is a remote command, not someone talking.
        ChatChannel.TelepathIncoming when !entry.Message.TrimStart().StartsWith('@') => DiscordEvents.Telepath,
        ChatChannel.Gangpath when !entry.Message.TrimStart().StartsWith('@') => DiscordEvents.Gangpath,
        ChatChannel.Gossip => DiscordEvents.Gossip,
        ChatChannel.Broadcast when !entry.Message.TrimStart().StartsWith('@') => DiscordEvents.Broadcast,
        ChatChannel.Server => DiscordEvents.ServerNotice,
        _ => null,
    };

    public void ChatHeard(ChatLogEntry entry)
    {
        if (ChatEventFor(entry) is not { } eventId || !IsOn(eventId)) return;
        // Our own line echoed back on a shared channel is not news.
        if (entry.Speaker is null || entry.Speaker.Equals("You", StringComparison.OrdinalIgnoreCase)
            || entry.Speaker.Equals(_identity().Character, StringComparison.OrdinalIgnoreCase)) return;
        if (!_chat.TryGetValue(eventId, out StringBuilder? lines)) _chat[eventId] = lines = new StringBuilder();
        if (lines.Length > 0) lines.Append('\n');
        lines.Append("**").Append(Escape(entry.Speaker)).Append("**: ").Append(Escape(entry.Message.Trim()));
        if (lines.Length >= ChatBatchFlushAt) FlushChat();
        else _chatFlush ??= _arm(ChatBatchWindow, FlushChat);
    }

    private void FlushChat()
    {
        _chatFlush?.Dispose();
        _chatFlush = null;
        foreach ((string eventId, StringBuilder lines) in _chat.ToList())
        {
            if (lines.Length == 0) continue;
            Notify(eventId, DiscordEvents.Find(eventId)!.Label, lines.ToString());
            lines.Clear();
        }
    }

    // Player text shown as it was typed, not as Discord formatting.
    private static string Escape(string text)
    {
        StringBuilder sb = new(text.Length);
        foreach (char c in text)
        {
            if (c is '\\' or '*' or '_' or '~' or '`' or '|' or '>' or '#' or '[' or ']') sb.Append('\\');
            sb.Append(c);
        }
        return sb.ToString();
    }

    // ----- Remote commands -----------------------------------------------------

    public void RemoteCommandHeard(RemoteCommandHeard heard)
    {
        if (!IsOn(DiscordEvents.RemoteCommand)) return;
        string command = heard.Args.Count > 0 ? $"{heard.Command} {string.Join(' ', heard.Args)}" : heard.Command;
        Notify(DiscordEvents.RemoteCommand, heard.Ran ? $"{heard.Sender} ran {heard.Command}" : $"{heard.Sender}'s {heard.Command} refused",
            heard.Why is { Length: > 0 } why ? Escape(why) : null,
            [
                new DiscordPost.Field("Command", Escape(command)),
                new DiscordPost.Field("Channel", TransferChannels.NameOf(heard.Channel)),
            ]);
    }

    // ----- Trigger and event messages --------------------------------------------

    // A Trigger or Event with a Discord message fired. destination is the one it
    // names, if any; else the Trigger and event messages row's own.
    public void Message(string source, string text, string? destination)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Send(DiscordEvents.TriggersAndEvents, destination, source, text.Trim(), null);
    }
}
