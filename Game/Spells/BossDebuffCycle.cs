using System.ComponentModel;
using System.Text;
using MudPlay.Game.Map;
using MudPlay.Services;
using MudPlay.Services.Patterns;

namespace MudPlay.Game.Spells;

// The Debuff Watchdog's cycle: from the room next to a boss, put its debuffs on it one
// combat round at a time (GAME_MECHANICS "Debuffs on a boss — cycling them on from the
// next room"). On each round it steps in, casts the longest-lasting debuff not yet up
// (at the boss, or at the room for an area spell), and steps straight back out, until
// every debuff ticked is up. The success line lands a debuff (BossDebuffTimers); a cast
// that shows none is tried again on a later round, up to MaxCastTries.
//
// In a party, a leader disbands first, since its steps would drag the party in, and
// re-invites the party when done; a follower runs it as it stands and asks its leader
// for a re-invite. A member still running its own cycle when the leader is done is left
// for its own ask. Each cycling member says DebuffingSignal at the start, and
// CompleteLine or StoppedLine at the end, so a leader knows who is still at it.
//
// The engines keep out of the way while it runs: AppServices suppresses combat and
// holds party invites (HoldsInvites) on it.
public sealed class BossDebuffCycle : IDisposable
{
    public const string LogSource = BossDebuffTimers.LogSource;
    public const string DebuffingSignal = "@debuffing";
    public const string CompleteLine = "Debuffing complete.";
    public const string StoppedLine = "Debuffing stopped.";

    // Casts of one debuff with no success line before the cycle leaves it off.
    public const int MaxCastTries = 4;
    // Rounds a step in may fail before the cycle stops.
    public const int MaxEnterTries = 3;
    // How long a follower watches for its leader's invite after asking.
    public static readonly TimeSpan RejoinWindow = TimeSpan.FromMinutes(2);
    // How long the invites wait on a `par` asked for them.
    public static readonly TimeSpan ParAnswerWait = TimeSpan.FromSeconds(10);
    // A party left this recently still counts as ours: a leader disbands as it starts
    // its own cycle, often moments before its followers start theirs.
    public static readonly TimeSpan RecentPartyWindow = TimeSpan.FromMinutes(5);
    // A debuff with less than this left counts as down.
    public static readonly TimeSpan CastAgainUnder = BossDebuffKeepUp.RecastAhead;
    // How long a cast's success line is waited for: until about the next round.
    public static readonly TimeSpan WatchWindow = TimeSpan.FromSeconds(5);

    private enum Step { Idle, Outside, Entering, Leaving }

    private readonly RoomTracker _tracker;
    private readonly CastCoordinator _cast;
    private readonly BossDebuffTimers _timers;
    private readonly PartyState _party;
    private readonly ChatRouter _chat;
    private readonly Func<RoomKey, Room?> _roomAt;
    private readonly Func<int, string?> _bossHere;
    private readonly Func<DateTimeOffset> _now;
    private readonly Func<bool> _isHeld;
    private readonly Func<IReadOnlyCollection<string>> _playersHere;
    private readonly LogService? _log;
    private readonly IDisposable _inviteSub;
    private Action<byte[]>? _wire;

    private Step _step;
    private int _monster;
    private string _boss = string.Empty;
    private RoomKey _outside;
    private RoomKey _bossRoom;
    private Direction _in;
    private Direction _out;
    private List<BossDebuffSpell> _debuffs = new();
    private readonly Dictionary<string, int> _tries = new(StringComparer.OrdinalIgnoreCase);
    private BossDebuffSpell? _current;
    private int _enterTries;

    private List<string> _roster = new();
    private readonly HashSet<string> _heldInvites = new(StringComparer.OrdinalIgnoreCase);
    // After a cycle abandoned held in the boss's room: members to invite once they are
    // in the room with us (the game invites only a player in the same room).
    private readonly HashSet<string> _inviteOnArrival = new(StringComparer.OrdinalIgnoreCase);
    private bool _waitForArrivals;
    // Invites waiting on the `par` asked at _parAskedAt; each member is invited once a cycle.
    private readonly HashSet<string> _inviteAfterPar = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _invited = new(StringComparer.OrdinalIgnoreCase);
    private DateTimeOffset? _parAskedAt;
    private Func<string, bool>? _askPar;
    private readonly HashSet<string> _othersCycling = new(StringComparer.OrdinalIgnoreCase);
    private string? _lastLeader;
    private DateTimeOffset _leftPartyAt = DateTimeOffset.MinValue;
    private string? _rejoinLeader;
    private DateTimeOffset _rejoinUntil = DateTimeOffset.MinValue;
    private bool _disposed;

    // roomAt: the map's room for a key; bossHere: the name a boss (by Monsters number)
    // shows in this room, null when it isn't listed; playersHere: the given names of the
    // players the room lists with us.
    public BossDebuffCycle(RoomTracker tracker, CastCoordinator cast, BossDebuffTimers timers, PartyState party,
        ChatRouter chat, MessageRouter router, Func<RoomKey, Room?> roomAt, Func<int, string?> bossHere,
        Func<DateTimeOffset>? now = null, LogService? log = null, Func<bool>? isHeld = null,
        Func<IReadOnlyCollection<string>>? playersHere = null)
    {
        _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        _cast = cast ?? throw new ArgumentNullException(nameof(cast));
        _timers = timers ?? throw new ArgumentNullException(nameof(timers));
        _party = party ?? throw new ArgumentNullException(nameof(party));
        _chat = chat ?? throw new ArgumentNullException(nameof(chat));
        ArgumentNullException.ThrowIfNull(router);
        _roomAt = roomAt ?? throw new ArgumentNullException(nameof(roomAt));
        _bossHere = bossHere ?? throw new ArgumentNullException(nameof(bossHere));
        _now = now ?? (() => DateTimeOffset.Now);
        _log = log;
        _isHeld = isHeld ?? (() => false);
        _playersHere = playersHere ?? (() => Array.Empty<string>());
        _tracker.StateChanged += OnRoomChanged;
        _tracker.PlayerDeathObserved += OnDeath;
        _chat.EntryClassified += OnChat;
        _party.PropertyChanged += OnPartyChanged;
        _inviteSub = router.Subscribe(KnownPatterns.PartyInviteReceived, OnInvited);
        NoteParty();
    }

    public bool Active => _step != Step.Idle;
    public string BossName => _boss;
    public BossDebuffPartyRole Role { get; private set; }

    // What the cycle is doing, in a few words, for the window and the bug report.
    public string Status { get; private set; } = "idle";

    // Fires when the cycle starts, moves on a step, or ends.
    public event Action? Changed;

    public void SetWireSender(Action<byte[]> sender) => _wire = sender ?? throw new ArgumentNullException(nameof(sender));

    // How a leader asks `par` before it re-invites: true when a reply is coming (sent, or
    // one already on its way or due), false when none can be asked now.
    public void SetPartyListCheck(Func<string, bool> askPar) =>
        _askPar = askPar ?? throw new ArgumentNullException(nameof(askPar));

    // Start the cycle on a boss from where the character stands, which must be a room
    // with a plain exit into one of bossRooms. Returns why it can't, or null once it has
    // started; the first step in goes on the next combat round.
    public string? Start(int monsterNumber, string bossName, IReadOnlyList<RoomKey> bossRooms,
        IReadOnlyList<BossDebuffSpell> debuffs)
    {
        ArgumentNullException.ThrowIfNull(bossRooms);
        ArgumentNullException.ThrowIfNull(debuffs);
        if (Active) return $"already debuffing {_boss}";
        if (_wire is null) return "not connected";
        if (debuffs.Count == 0) return "no debuffs are ticked for this boss";
        if (_tracker.State.CurrentRoom is not { } here || _tracker.State.Confidence != RoomConfidence.Confirmed)
            return "where you are isn't known";
        if (!FindDoorway(here, bossRooms, out Direction inward, out Direction outward, out RoomKey bossRoom))
            return $"you aren't in a room next to {bossName}'s";

        _monster = monsterNumber;
        _boss = bossName.Trim();
        _outside = here.Key;
        _bossRoom = bossRoom;
        _in = inward;
        _out = outward;
        _debuffs = debuffs.OrderByDescending(d => d.Lasts).ToList();
        _tries.Clear();
        _heldInvites.Clear();
        _inviteOnArrival.Clear();
        _inviteAfterPar.Clear();
        _invited.Clear();
        _parAskedAt = null;
        _current = null;
        _enterTries = 0;
        _step = Step.Outside;
        StartParty();
        _log?.Info(LogSource, $"cycle started on {_boss} from {_outside} (in {inward.ToToken()}, out {outward.ToToken()}, "
            + $"{Role.ToString().ToLowerInvariant()}): {string.Join(", ", _debuffs.Select(d => $"{d.Code} {(int)d.Lasts.TotalSeconds}s"))}");
        SetStatus("waiting for the round");
        return null;
    }

    // The user stopped it.
    public void Stop()
    {
        // Also called on a character change, so a wait for members to come in ends too.
        _inviteOnArrival.Clear();
        _inviteAfterPar.Clear();
        _parAskedAt = null;
        if (!Active) return;
        Finish(complete: false, "stopped");
    }

    // A party invite asked of us while the cycle runs as leader is held for the end:
    // an invite now would put the member in the party our next step drags into the room.
    public bool HoldsInvite(string given)
    {
        if (!Active || Role != BossDebuffPartyRole.Leader || string.IsNullOrWhiteSpace(given)) return false;
        if (_heldInvites.Add(given.Trim()))
            _log?.Info(LogSource, $"held {given}'s invite request until the cycle is done");
        return true;
    }

    // Held in the boss's room, the cycle gives up there and then: it can't step out, and
    // every other cast it holds back (heals, cures) is wanted now (user, 2026-12-25).
    // The Leaving step's next-round check catches a hold no condition line reported.
    public void CheckHeld()
    {
        if (!Active || !_isHeld() || _tracker.State.CurrentRoom?.Key != _bossRoom) return;
        AbandonHeld();
    }

    private void AbandonHeld()
    {
        _log?.Warn(LogSource, $"held in {_boss}'s room: abandoning the cycle so the usual casts can go");
        Finish(complete: false, $"held in {_boss}'s room", held: true);
    }

    public void OnCombatTick()
    {
        ParAnswerOverdue();
        if (!Active) return;
        RoomKey? at = _tracker.State.CurrentRoom?.Key;
        if (at == _bossRoom && _isHeld()) { AbandonHeld(); return; }
        switch (_step)
        {
            case Step.Outside:
                NextRound();
                break;
            case Step.Entering:
                // The step in hasn't landed in a whole round.
                if (at == _bossRoom) { CastAndLeave(); break; }
                if (at == _outside && ++_enterTries < MaxEnterTries) { _step = Step.Outside; NextRound(); break; }
                Finish(complete: false, at == _outside
                    ? $"couldn't step into {_boss}'s room in {MaxEnterTries} tries"
                    : "lost track of where you are");
                break;
            case Step.Leaving:
                if (at == _outside) { _step = Step.Outside; NextRound(); break; }
                // Still in the boss's room a round after the step out: held.
                if (at == _bossRoom) { AbandonHeld(); break; }
                Finish(complete: false, "lost track of where you are");
                break;
        }
    }

    public string Describe()
    {
        if (!Active) return $"idle; members seen cycling: {(_othersCycling.Count == 0 ? "none" : string.Join(", ", _othersCycling))}"
            + $"; to invite when they come into the room: {(_inviteOnArrival.Count == 0 ? "none" : string.Join(", ", _inviteOnArrival))}";
        return $"{Status} — {_boss} from {_outside} (in {_in.ToToken()}, out {_out.ToToken()}), step {_step}, role {Role}, "
            + $"casting {(_current?.Code ?? "(none)")}, tries [{string.Join(", ", _tries.Select(kv => $"{kv.Key} {kv.Value}"))}], "
            + $"roster [{string.Join(", ", _roster)}], invites held [{string.Join(", ", _heldInvites)}], "
            + $"members seen cycling [{string.Join(", ", _othersCycling)}]";
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _tracker.StateChanged -= OnRoomChanged;
        _tracker.PlayerDeathObserved -= OnDeath;
        _chat.EntryClassified -= OnChat;
        _party.PropertyChanged -= OnPartyChanged;
        _inviteSub.Dispose();
    }

    // ----- The round ---------------------------------------------------------

    private void NextRound()
    {
        BossDebuffSpell? next = null;
        foreach (BossDebuffSpell d in _debuffs)
        {
            if ((_timers.Remaining(_boss, d.Code) ?? TimeSpan.Zero) >= CastAgainUnder) continue;
            int tries = _tries.GetValueOrDefault(d.Code);
            if (tries >= MaxCastTries) continue;
            if (tries > 0)
                _log?.Info(LogSource, $"{d.Code} on {_boss}: not up after {tries} cast{(tries == 1 ? "" : "s")}, trying again");
            next = d;
            break;
        }
        if (next is not { } spell)
        {
            List<string> gaveUp = _debuffs.Where(d => _tries.GetValueOrDefault(d.Code) >= MaxCastTries
                && (_timers.Remaining(_boss, d.Code) ?? TimeSpan.Zero) < CastAgainUnder).Select(d => d.Code).ToList();
            if (gaveUp.Count > 0)
                _log?.Warn(LogSource, $"left off {_boss}: {string.Join(", ", gaveUp)} (no success line in {MaxCastTries} casts)");
            Finish(complete: true, gaveUp.Count == 0 ? "every debuff is up" : $"done, but {string.Join(", ", gaveUp)} never landed");
            return;
        }
        _current = spell;
        _step = Step.Entering;
        SetStatus($"stepping in to cast {spell.Name}");
        SendMove(_in);
    }

    private void CastAndLeave()
    {
        if (_current is not { } spell) { _step = Step.Leaving; SendMove(_out); return; }
        string? shown = _bossHere(_monster);
        if (shown is null) _log?.Info(LogSource, $"{_boss} isn't listed in its room yet: casting at its name");
        string? target = spell.AtRoom ? null : shown ?? _boss;
        _tries[spell.Code] = _tries.GetValueOrDefault(spell.Code) + 1;
        bool sent = _cast.TryCast(spell.Code, target, bypassRoundCooldown: true, bypassRecastInterval: true, betweenRound: true);
        if (sent) _timers.Expect(_boss, spell, WatchWindow);
        else _log?.Info(LogSource, $"{spell.Code} wasn't sent (the cast slot is held): stepping out to try next round");
        _step = Step.Leaving;
        SetStatus(sent ? $"cast {spell.Name}: stepping out" : "couldn't cast: stepping out");
        SendMove(_out);
    }

    private void OnRoomChanged(RoomTransition t)
    {
        if (!Active || t.NewConfidence != RoomConfidence.Confirmed || t.NewRoom is not { } now) return;
        if (_step == Step.Entering && now.Key == _bossRoom) { CastAndLeave(); return; }
        if (_step == Step.Leaving && now.Key == _outside)
        {
            _step = Step.Outside;
            SetStatus("waiting for the round");
            return;
        }
        if (now.Key != _outside && now.Key != _bossRoom)
            Finish(complete: false, $"moved to {now.Key}, away from {_boss}'s room");
    }

    private void OnDeath()
    {
        if (Active) Finish(complete: false, "you died");
    }

    private void SendMove(Direction dir)
    {
        _tracker.NoteMoveSent(dir);
        _wire?.Invoke(AutoWalkManager.EncodeMove(dir));
    }

    private bool FindDoorway(Room here, IReadOnlyList<RoomKey> bossRooms, out Direction inward, out Direction outward,
        out RoomKey bossRoom)
    {
        foreach ((Direction dir, RoomExit exit) in here.Exits)
        {
            if (!IsPlainStep(exit) || !bossRooms.Contains(exit.Target)) continue;
            if (_roomAt(exit.Target) is not { } inside) continue;
            foreach ((Direction back, RoomExit backExit) in inside.Exits)
            {
                if (backExit.Target != here.Key || !IsPlainStep(backExit)) continue;
                inward = dir;
                outward = back;
                bossRoom = exit.Target;
                return true;
            }
        }
        inward = outward = default;
        bossRoom = default;
        return false;
    }

    // A step the cycle can take in one move with nothing asked first: an open way or a
    // door, no stat, key, toll or text command.
    private static bool IsPlainStep(RoomExit exit) =>
        exit.Hint is RoomExitHint.None or RoomExitHint.Door
        && exit.StatRequirement == 0 && exit.KeyItemId == 0 && exit.TollGold == 0
        && (exit.TextCommands is null || exit.TextCommands.Count == 0);

    // ----- Party ---------------------------------------------------------------

    private void StartParty()
    {
        _roster = new List<string>();
        if (_party.IsInParty && _party.SelfIsLeader)
        {
            Role = BossDebuffPartyRole.Leader;
            foreach (PartyMember m in _party.Members)
                if (!m.IsSelf && Recovery.CorpseRecoveryLines.GivenName(m.Name) is { Length: > 0 } g) _roster.Add(g);
            Send("disband party");
            _log?.Info(LogSource, $"disbanded the party for the cycle: {string.Join(", ", _roster)} to re-invite after");
        }
        else if (_party.IsInParty && Recovery.CorpseRecoveryLines.GivenName(_party.LeaderName) is { Length: > 0 } leader)
        {
            Role = BossDebuffPartyRole.Follower;
            _lastLeader = leader;
        }
        else if (_lastLeader is { Length: > 0 } recent && _now() - _leftPartyAt <= RecentPartyWindow)
        {
            Role = BossDebuffPartyRole.Follower;
            _log?.Info(LogSource, $"out of {recent}'s party since {_leftPartyAt.ToLocalTime():HH:mm:ss}: will ask {recent} for a re-invite after");
        }
        else Role = BossDebuffPartyRole.None;
        if (Role != BossDebuffPartyRole.None) Say(DebuffingSignal);
    }

    private void Finish(bool complete, string why, bool held = false)
    {
        _step = Step.Idle;
        _current = null;
        _log?.Info(LogSource, $"cycle on {_boss} {(complete ? "done" : "stopped")}: {why}");
        SetStatus(complete ? $"done: {why}" : $"stopped: {why}");
        if (Role == BossDebuffPartyRole.None) return;
        Say(complete ? CompleteLine : StoppedLine);
        if (Role == BossDebuffPartyRole.Leader) Reinvite(held);
        else AskForReinvite();
    }

    // The game invites only a player in the room with us (user, 2026-12-25). Done or
    // stopped, a member who isn't here is left to the user; held in the boss's room, a
    // member is invited when they come into the room with us.
    private void Reinvite(bool held)
    {
        List<string> cycling = new();
        List<string> wanted = new();
        foreach (string given in _roster.Concat(_heldInvites).Distinct(StringComparer.OrdinalIgnoreCase))
            (_othersCycling.Contains(given) ? cycling : wanted).Add(given);
        _heldInvites.Clear();
        _waitForArrivals = held;
        if (cycling.Count > 0) _log?.Info(LogSource, $"{string.Join(", ", cycling)} still debuffing, left to ask for an invite");
        InviteAfterPar(wanted, "re-inviting after the debuff cycle");
    }

    // The room's list of who is here changed: a member we are waiting for is here.
    public void OnRoomRoster()
    {
        ParAnswerOverdue();
        if (_inviteOnArrival.Count == 0 || Active) return;
        List<string> came = _playersHere().Where(_inviteOnArrival.Remove).ToList();
        if (came.Count == 0) return;
        _log?.Info(LogSource, $"{string.Join(", ", came)} came into the room");
        InviteAfterPar(came, $"{string.Join(", ", came)} came into the room");
    }

    // A leader asks `par` before it invites (user, 2026-12-25), so a member who is
    // already on the list, following or invited, isn't invited and told to join again.
    // One `par` answers every invite waiting on it.
    private void InviteAfterPar(IReadOnlyCollection<string> names, string why)
    {
        _inviteAfterPar.UnionWith(names);
        if (_inviteAfterPar.Count == 0 || _parAskedAt is not null) return;
        if (_party.IsInParty && _askPar?.Invoke(why) == true)
        {
            _parAskedAt = _now();
            _log?.Info(LogSource, $"asked `par` before inviting {string.Join(", ", _inviteAfterPar)}");
            return;
        }
        // No `par` to be had: the list is unconfirmed, and on Stock may still hold everyone
        // the disband took off it (the leader is told nothing), so it can't veto an invite.
        InviteChecked(trustList: false);
    }

    // A `par` reply was read: the party list is the game's now.
    public void OnParReplyRead()
    {
        if (_parAskedAt is null) return;
        _parAskedAt = null;
        InviteChecked(trustList: true);
    }

    // A `par` asked for that never came back: invite on what the room shows, since a
    // list the game didn't confirm may still hold the members the disband took off it.
    private void ParAnswerOverdue()
    {
        if (_parAskedAt is not { } asked || _now() - asked < ParAnswerWait) return;
        _parAskedAt = null;
        _log?.Warn(LogSource, $"no `par` reply in {ParAnswerWait.TotalSeconds:0} s: inviting the members in the room");
        InviteChecked(trustList: false);
    }

    private void InviteChecked(bool trustList)
    {
        HashSet<string> here = new(_playersHere(), StringComparer.OrdinalIgnoreCase);
        List<string> invited = new();
        List<string> listed = new();
        List<string> away = new();
        foreach (string given in _inviteAfterPar)
        {
            if (trustList && OnPartyList(given)) listed.Add(given);
            else if (!here.Contains(given))
            {
                if (_waitForArrivals) _inviteOnArrival.Add(given);
                else away.Add(given);
            }
            else if (_invited.Add(given)) { Invite(given); invited.Add(given); }
        }
        _inviteAfterPar.Clear();
        _log?.Info(LogSource, $"re-invited {(invited.Count == 0 ? "nobody" : string.Join(", ", invited))}"
            + (listed.Count == 0 ? "" : $"; {string.Join(", ", listed)} already on the party list")
            + (_inviteOnArrival.Count == 0 ? "" : $"; {string.Join(", ", _inviteOnArrival)} invited when they come into the room")
            + (away.Count == 0 ? "" : $"; {string.Join(", ", away)} not in the room, left to you"));
    }

    private bool OnPartyList(string given) => _party.Members.Any(m =>
        !m.IsSelf && string.Equals(Recovery.CorpseRecoveryLines.GivenName(m.Name), given, StringComparison.OrdinalIgnoreCase));

    private void Invite(string given)
    {
        Send($"invite {given}");
        Send($"/{given} @join");
    }

    private void AskForReinvite()
    {
        if (_party.IsInParty || _lastLeader is not { Length: > 0 } leader) return;
        Send($"/{leader} @invite");
        _rejoinLeader = leader;
        _rejoinUntil = _now() + RejoinWindow;
        _log?.Info(LogSource, $"asked {leader} for a re-invite");
    }

    private void OnInvited(MatchResult match)
    {
        if (match.Groups.Count == 0 || _rejoinLeader is not { } leader || _now() > _rejoinUntil) return;
        if (!string.Equals(Recovery.CorpseRecoveryLines.GivenName(match.Groups[0]), leader, StringComparison.OrdinalIgnoreCase)) return;
        _rejoinLeader = null;
        Send($"join {leader}");
        _log?.Info(LogSource, $"{leader} re-invited us: joined");
    }

    private void OnChat(ChatLogEntry entry)
    {
        if (entry.Channel != ChatChannel.Local || Recovery.CorpseRecoveryLines.GivenName(entry.Speaker) is not { Length: > 0 } speaker) return;
        string said = entry.Message.Trim();
        if (said.Equals(DebuffingSignal, StringComparison.OrdinalIgnoreCase))
        {
            if (_othersCycling.Add(speaker)) _log?.Info(LogSource, $"{speaker} is running a debuff cycle");
        }
        else if (said.Equals(CompleteLine, StringComparison.OrdinalIgnoreCase)
                 || said.Equals(StoppedLine, StringComparison.OrdinalIgnoreCase))
        {
            if (_othersCycling.Remove(speaker)) _log?.Info(LogSource, $"{speaker} is done debuffing");
        }
    }

    private void OnPartyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PartyState.IsInParty) or nameof(PartyState.LeaderName) or nameof(PartyState.SelfIsLeader))
            NoteParty();
    }

    // Remember whom we last followed and when we left, for a follower whose leader
    // disbands before its own cycle starts.
    private void NoteParty()
    {
        if (_party.IsInParty && !_party.SelfIsLeader && Recovery.CorpseRecoveryLines.GivenName(_party.LeaderName) is { Length: > 0 } leader)
        {
            _lastLeader = leader;
            _leftPartyAt = DateTimeOffset.MaxValue;
        }
        else if (_leftPartyAt == DateTimeOffset.MaxValue) _leftPartyAt = _now();
    }

    private void Send(string command) => _wire?.Invoke(Encoding.Latin1.GetBytes(command + "\r"));

    private void Say(string text) => Send("." + text);

    private void SetStatus(string status)
    {
        Status = status;
        Changed?.Invoke();
    }
}
