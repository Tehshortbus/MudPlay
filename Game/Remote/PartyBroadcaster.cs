using System.Text;

namespace MudPlay.Game.Remote;

// One-to-many @-command sender. Telepaths an @-command to every non-self
// PartyMember in PartyState.Members. Provides the BroadcastExpReset sugar method,
// sent when a loop reaches its first waypoint.
//
// Self is skipped — there's no point telepathing ourselves. Members without a
// known name are skipped. The broadcaster is silent (no-op) when not in a party,
// when no wire-sender is bound, or when AutoExpResetEnabled is false for the
// BroadcastExpReset entry-point specifically. Generic Broadcast doesn't consult
// the toggle — callers can decide their own gating.
//
// Wire format per recipient: /<name> @Reset — the same telepath shape the engine
// uses for replies.
public sealed class PartyBroadcaster
{
    private readonly PartyState _party;
    private Action<byte[]>? _wireSender;

    // User-facing toggle for the Auto-Exp-Reset behaviour. Default true; Settings.
    // Party flips it.
    public bool AutoExpResetEnabled { get; set; } = true;

    // The checks Settings → Talk telepaths to every member. Any other check (AskParty) is
    // said once to the room for the members standing in it, and telepathed only to the
    // rest: one line in place of one per member, which also keeps under the game's talk
    // throttle. Sneaking or hidden a check is always telepathed, since speaking ends either.
    public IReadOnlySet<PartyCheck> ChecksByTelepath { get; set; } = new HashSet<PartyCheck>();
    // Given names of the players the room shows; null when the room isn't read.
    public Func<IReadOnlyCollection<string>>? PlayersHere { get; set; }
    public Func<bool>? Stealthed { get; set; }

    public PartyBroadcaster(PartyState party)
    {
        ArgumentNullException.ThrowIfNull(party);
        _party = party;
    }

    // Bind the wire-sender. MainWindowVM supplies SendUserInput.
    public void SetWireSender(Action<byte[]> sender)
    {
        ArgumentNullException.ThrowIfNull(sender);
        _wireSender = sender;
    }

    // Broadcast @Reset to every non-self party member. Sent when a loop reaches its
    // first waypoint, so every member's session stats re-anchor to the new circuit.
    // Silent if the AutoExpResetEnabled toggle is off, if not in a party,
    // or if no wire-sender is bound.
    public void BroadcastExpReset()
    {
        if (!AutoExpResetEnabled) return;
        Broadcast("@Reset");
    }

    // Generic broadcast. Telepaths atCommand to every non-self party member.
    // Caller is responsible for any feature-flag gating before invoking —
    // BroadcastExpReset is the only entry-point with built-in gating.
    //
    // skipInvited excludes invited-not-joined rows: they can't answer an @-command
    // yet (not in the party), so probes that expect a reply (e.g. @level) pass
    // true. @Reset / @wealth leave it false — a stray telepath to a pending
    // invitee is harmless there and there's no reply to wait on.
    public void Broadcast(string atCommand, bool skipInvited = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(atCommand);
        if (_wireSender is null) return;
        if (!_party.IsInParty) return;
        foreach (PartyMember m in _party.Members)
        {
            if (m.IsSelf) continue;
            if (skipInvited && m.IsInvited) continue;
            if (string.IsNullOrEmpty(m.Name)) continue;
            // Playpen BBS telepath syntax: `/<given> <atCommand>`
            // (slash + given name). The verbose `t` / `tel` / `tell`
            // forms are all interpreted as `say`; "Given Family"
            // recipients are rejected — given name only.
            string given = GivenName(m.Name);
            byte[] bytes = Encoding.Latin1.GetBytes($"/{given} {atCommand}\r");
            _wireSender(bytes);
        }
    }

    // A check that expects each member's answer: said to the room for those in it, telepathed
    // to the others (see ChecksByTelepath). Their answers come back on the same channel, a
    // directed say or a telepath.
    public void AskParty(PartyCheck check, string atCommand, bool skipInvited = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(atCommand);
        if (_wireSender is null || !_party.IsInParty) return;
        HashSet<string>? here = ChecksByTelepath.Contains(check) || Stealthed?.Invoke() == true || PlayersHere?.Invoke() is not { } shown
            ? null
            : new HashSet<string>(shown, StringComparer.OrdinalIgnoreCase);
        List<string> away = new();
        bool anyHere = false;
        foreach (PartyMember m in _party.Members)
        {
            if (m.IsSelf || (skipInvited && m.IsInvited) || string.IsNullOrEmpty(m.Name)) continue;
            string given = GivenName(m.Name);
            if (here?.Contains(given) == true) anyHere = true;
            else away.Add(given);
        }
        if (anyHere) _wireSender(Encoding.Latin1.GetBytes($".{atCommand}\r"));
        foreach (string given in away)
            _wireSender(Encoding.Latin1.GetBytes($"/{given} {atCommand}\r"));
    }

    private static string GivenName(string name)
    {
        int space = name.IndexOf(' ');
        return space >= 0 ? name[..space] : name;
    }
}
