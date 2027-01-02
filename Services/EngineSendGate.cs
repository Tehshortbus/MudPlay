namespace MudPlay.Services;

// Pause switch for every engine-driven wire send. Held while the app is in a flow
// that mustn't be polluted by automatic commands — and more than one such flow can
// overlap, so it tracks a SET of named holds rather than a single flag and stays
// locked until every hold is released. Current holders:
//   - Game.SuicidePasswordTracker, around each password-entry prompt (a stray par
//     poll mid-flow would become the password).
//   - Game.PlayerDroppedGate, while the local character is mortally wounded (HP <=
//     0): the game rejects every action command with "You may not do that while you
//     are mortally wounded!", so engine sends are pure noise until we recover.
//   - Game.TrainerScreenGate, while the `train stats` / character-creation form
//     owns the keyboard: the form's first field is the Family Name, so any stray
//     engine send types into it and Enter corrupts the character's last name. The
//     auto-trainer's CP allocation is the one exception — it rides the raw sender
//     (below), not the wrapped path, so it can still fill in the stat plan.
// MainWindowViewModel wraps every engine's SetWireSender callback through
// WrapEngineSender, so a raised hold silently no-ops every engine until cleared.
//
// User-typed input does NOT go through the wrapped path — it flows from
// TerminalControl -> LocalInputBuffer -> directly into
// MainWindowViewModel.SendUserInput. So even while held, the user can still type
// (their password, a manual command) normally; only background engines are gated.
//
// A couple of automatic sends must survive a hold, so they're bound to a separate,
// un-wrapped sender rather than the wrapped path: the emergency low-HP hangup
// (HealthManager.SetHangupWireSender — hanging up is still allowed at 0 HP or
// below, exactly when the mortally-wounded hold is up) and the auto-trainer's CP
// allocation (AutoTrainManager on the raw SendUserInput — it's the one automation
// permitted while the TrainerScreenGate hold silences everything else).
//
// Single-threaded: every holder flips these on the UI thread (router handlers and
// PlayerState.PropertyChanged both marshal upstream), and the wrapper reads on the
// same thread, so the plain HashSet needs no lock.
public sealed class EngineSendGate
{
    private readonly HashSet<string> _holds = new(StringComparer.Ordinal);

    // The last command the client actually put on the wire (a non-locked engine
    // send) and the sender that sent it, so a confusion fumble — which eats the
    // just-sent command without executing it — can re-send it (ReplayLastClientCommand).
    // Only CLIENT sends are tracked: user-typed input never flows through the wrapped
    // path (see the class comment), so re-firing only ever repeats the client's own
    // automatic commands, never something the user typed.
    private byte[]? _lastClientCommand;
    private Action<byte[]>? _replaySender;
    private string? _lastClientSender;

    // How many times in a row the last client command has been re-sent for a fumble.
    // Past MaxReplaysInARow it is let go: each re-send that fails prints a failure
    // line that asks for the next, so an effect the game data doesn't show failing
    // every command could otherwise re-send it for as long as the effect lasts
    // (report paradigm-20270102-104110). Ten straight fumbles is a one-in-a-thousand
    // run even at a 50% confusion.
    public int ReplaysOfLastCommand { get; private set; }
    public const int MaxReplaysInARow = 10;
    private bool _letLastCommandGo;

    // Sneak keeping (Game.Stealth.SneakGuard): a command that can wait is taken for
    // later while a sneak is being kept, and every sent command is reported so a
    // sneak-breaking one marks the sneak broken. Null until AppServices wires them.
    private Func<string, bool>? _takeForLater;
    private Action<string>? _sent;

    public void SetSneakHooks(Func<string, bool> takeForLater, Action<string> sent)
    {
        _takeForLater = takeForLater;
        _sent = sent;
    }

    // True while any hold is active — engine wire-sends drop on the floor.
    public bool IsLocked => _holds.Count > 0;

    // Fired when the LAST hold clears (locked → unlocked). Lets an engine whose
    // send was silently dropped while the gate was up re-drive it — e.g. the walker
    // re-sends a move step swallowed during the trainer-menu hold rather than
    // stalling forever with a route drawn and nothing on the wire.
    public event Action? Released;

    // Raise a named hold. Idempotent per reason.
    public void Hold(string reason)
    {
        ArgumentException.ThrowIfNullOrEmpty(reason);
        _holds.Add(reason);
    }

    // Release a named hold. Fires Released once the last hold clears.
    public void Release(string reason)
    {
        ArgumentException.ThrowIfNullOrEmpty(reason);
        if (_holds.Remove(reason) && _holds.Count == 0)
            Released?.Invoke();
    }

    // Wrap an engine's raw Action<byte[]> wire-sender so it short-circuits while any
    // hold is active.
    //
    // routeSteps marks the walker's and the loop's sender. What they send is a step
    // of the route, and a step can't wait for sneak keeping: a spoken password that
    // opens an exit (`say gazmuldduhaz`) reads like say-channel chatter, was taken
    // for later, and the move behind it met "There is no exit in that direction!"
    // (report paradigm-20261007-225617). Such a send still goes out and is still
    // reported, so the sneak it ends is taken again before the next move.
    public Action<byte[]> WrapEngineSender(Action<byte[]> rawSender, bool routeSteps = false)
    {
        ArgumentNullException.ThrowIfNull(rawSender);
        return bytes =>
        {
            string command = System.Text.Encoding.Latin1.GetString(bytes).TrimEnd('\r', '\n');
            SentCommandTrail.Origin origin = routeSteps ? SentCommandTrail.Origin.RouteStep
                : _sendingUserCommand ? SentCommandTrail.Origin.UserRelayed
                : SentCommandTrail.Origin.Engine;
            if (IsLocked)
            {
                // Dropped, not queued: the sender is told nothing. The trail and
                // the count are the only record that it tried.
                DroppedCount++;
                LastDropped = (DateTimeOffset.Now, command, _senderLabel);
                Trail?.Record(command, origin, _senderLabel, SentCommandTrail.Outcome.Dropped,
                    "send gate held: " + string.Join(", ", _holds));
                return;
            }
            if (!routeSteps && _takeForLater?.Invoke(command) == true)
            {
                Trail?.Record(command, origin, _senderLabel, SentCommandTrail.Outcome.HeldForLater, "sneak keeping");
                return;
            }
            // Before the send: what the send itself causes (a replay, an observer's
            // own command) then lands after it in the trail, as on the wire.
            Trail?.Record(command, origin, _senderLabel, SentCommandTrail.Outcome.Sent);
            if (command.Length == 0) BareEntersSent++;
            SendAsClient(rawSender, bytes);
            _sent?.Invoke(command);
            // Remember the just-sent client command so a confusion fumble can re-fire
            // it. The replay goes back through THIS sender (they all funnel to the same
            // SendUserInput), so re-firing lands on the wire exactly as the original did.
            _lastClientCommand = bytes;
            _replaySender = rawSender;
            _lastClientSender = _senderLabel;
            ReplaysOfLastCommand = 0;
            _letLastCommandGo = false;
        };
    }

    // True while a wrapped sender is putting a command on the wire: the command comes
    // from the client, whether an engine decided it or the user set it up (see
    // MarkUserCommands). What the user types at the terminal never comes through
    // the wrapper, and the few engine senders that go round it to get past a hold
    // (the trainer form, the hang-up, `sys goto`) send no gear.
    public bool SendingClientCommand { get; private set; }

    private void SendAsClient(Action<byte[]> sender, byte[] bytes)
    {
        bool outer = SendingClientCommand;
        SendingClientCommand = true;
        try { sender(bytes); }
        finally { SendingClientCommand = outer; }
    }

    // ----- Who sent it, for the sent-command trail ------------------------

    // Where every command through a wrapped sender is recorded. Null until
    // AppServices wires it.
    public SentCommandTrail? Trail { get; set; }

    // The holds now up, for a bug report: a send gate that is held explains a
    // client that sends nothing.
    public IReadOnlyCollection<string> Holds => _holds.ToArray();

    // How many bare Enters the wrapped senders have put on the wire. Each one
    // re-displays the room, so an engine that wants the room shown can tell one
    // already went out since the moment it cares about.
    public int BareEntersSent { get; private set; }

    // How many commands a hold has dropped this session, and the last of them.
    public int DroppedCount { get; private set; }
    public (DateTimeOffset At, string Command, string? Sender)? LastDropped { get; private set; }

    private string? _senderLabel;

    // The sender's name, read as a command of its goes by. Null between sends,
    // and for a command no named sender put out (typed input).
    public string? CurrentSender => _senderLabel;

    // A sender that carries its owner's name into the trail. Wrap whatever the
    // engine is handed: a gate-wrapped sender, or a raw one that goes round the
    // gate (those have no other point where their command can be named).
    public Action<byte[]> Named(Action<byte[]> sender, string name)
    {
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentException.ThrowIfNullOrEmpty(name);
        return bytes =>
        {
            string? outer = _senderLabel;
            _senderLabel = name;
            try { sender(bytes); }
            finally { _senderLabel = outer; }
        };
    }

    // A wrapped sender for a source whose commands are the user's own, relayed by the
    // client: a macro, a trigger's response, an event's Command action. They hold and
    // drop like any wrapped send; the mark only says whose command it is.
    public Action<byte[]> MarkUserCommands(Action<byte[]> wrappedSender)
    {
        ArgumentNullException.ThrowIfNull(wrappedSender);
        return bytes =>
        {
            bool outer = _sendingUserCommand;
            _sendingUserCommand = true;
            try { wrappedSender(bytes); }
            finally { _sendingUserCommand = outer; }
        };
    }

    private bool _sendingUserCommand;

    // The line going by is the user's own doing: typed (no wrapped sender is
    // sending), or relayed from something they set up. False for what an engine
    // decided to send. An outbound observer that must act only on the user's
    // commands reads this as the line goes by: a gear command of theirs mid-fight
    // is answered with a re-attack, while the Equipment Manager's own swap has its
    // own (user, 2026-10-09).
    public bool SendingUsersOwnCommand => !SendingClientCommand || _sendingUserCommand;

    // The last client command as text, for a caller that has to judge it before
    // asking for the replay. Null before any client send.
    public string? LastClientCommandText => _lastClientCommand is { Length: > 0 } cmd
        ? System.Text.Encoding.Latin1.GetString(cmd).TrimEnd('\r', '\n')
        : null;

    // Re-send the last client command — a confusion fumble consumed it without it
    // executing (GAME_MECHANICS "Confusion fumbles"), so re-sending is what performs
    // the intended action. Driven by ConditionTracker.ActionFailed. No-op while a hold
    // is up, before any client send, or when the last command was a bare MOVEMENT step:
    // a fumbled move is already recovered by MovementRefusalDetector's revert + the
    // walker's own re-send, so re-firing it here would double-step and desync position.
    // (Combat weapon swings are re-sent by CombatManager with its engage bookkeeping;
    // CombatManager.HandleFumble only falls through to this for the non-weapon cases —
    // attack spells, item uses, and other client commands — and not for an attack the
    // game has already engaged.)
    public void ReplayLastClientCommand()
    {
        if (IsLocked) return;
        if (_lastClientCommand is not { Length: > 0 } cmd) return;
        if (_replaySender is not { } send) return;
        if (IsBareMovementCommand(cmd)) return;
        if (ReplaysOfLastCommand >= MaxReplaysInARow)
        {
            if (!_letLastCommandGo)
                Trail?.Record(LastClientCommandText!, SentCommandTrail.Origin.Engine, _lastClientSender,
                    SentCommandTrail.Outcome.Dropped, $"fumbled {MaxReplaysInARow + 1} times in a row: not re-sent again");
            _letLastCommandGo = true;
            return;
        }
        ReplaysOfLastCommand++;
        Trail?.Record(LastClientCommandText!, SentCommandTrail.Origin.Engine, _lastClientSender,
            SentCommandTrail.Outcome.Sent, "re-sent after a fumble ate it");
        SendAsClient(send, cmd);
        // Reported like the send it repeats: the fumbled one never ran, so this is
        // the one that ends a sneak.
        _sent?.Invoke(LastClientCommandText!);
    }

    // True when the bytes are just a bare movement direction (with its trailing CR) —
    // "n", "ne", "up", "south", etc. Door/item/attack commands ("bash n", "use x",
    // "a mob") are multi-token and never match, so they still re-fire.
    private static bool IsBareMovementCommand(byte[] bytes)
    {
        string cmd = System.Text.Encoding.Latin1.GetString(bytes).Trim().ToLowerInvariant();
        return cmd is "n" or "s" or "e" or "w" or "ne" or "nw" or "se" or "sw" or "u" or "d"
            or "north" or "south" or "east" or "west"
            or "northeast" or "northwest" or "southeast" or "southwest" or "up" or "down";
    }
}
