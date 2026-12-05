namespace MudPlay.Game.Combat;

// Divides the session's in-game wall-clock time across the player's activities
// for the Time Analysis panel (a reproduction of the MegaMUD Time Analysis
// screen): how long spent waiting, moving, attacking, resting for HP, and
// resting for mana, plus the overlay time spent blinded, poisoned, diseased,
// confused, and held (movement-prevented). Produces a TimeAnalysisStats
// snapshot the window binds.
//
// The five activity buckets are mutually exclusive — at any instant the player
// is in exactly one — so they partition the session and sum to "time on". A
// priority resolves overlap: combat > movement (a move on its way, or the window
// after a room change) > resting > waiting. Blinded /
// poisoned / diseased / confused / held are overlays measured independently: an
// affliction runs concurrently with whatever you're doing (you stay poisoned
// through a fight), so folding it into the activity partition would swallow
// real combat or resting time and misrepresent the session.
//
// The tracker is a self-settling state machine, not a polling timer. It caches
// the latest activity inputs and, on each input change (and at Snapshot),
// attributes the wall-clock slice since the last settle to the bucket that was
// active across it. The one time-dependent edge is "moving": a room change
// opens a short MovementWindow during which the player counts as travelling;
// when it lapses with no further input the slice splits, the head landing in
// Moving and the tail in whatever resting / waiting state currently holds — so
// a long idle after a hop doesn't over-count movement, with no periodic tick
// required.
//
// Waiting is also split by why the character stood still (NoteWaitCause: a hold
// on movement, a pause, nothing running), so the panel can show what the total is
// made of. The cause is an input like the others: the slice is booked to the one
// that held across it.
//
// Inputs are pushed in via the Note* methods rather than subscribed here, since
// they span four sources (PlayerState, ConditionTracker, RoomTracker, the
// movement holds);
// AppServices wires those events to the forwarders. Every Note* call and
// Snapshot runs on the marshalled dispatch thread (the sources all fire there),
// so the counters are lock-free, matching CombatSessionTracker. The clock is
// injectable.
//
// The tracker is gated on being in-game: it stays disarmed (accruing nothing)
// until NoteInGame — wired to the first in-game prompt of the session — arms
// it, and Suspend re-disarms it on disconnect / character switch. So BBS-menu
// and offline time never count, and TimeOn equals the activity partition's sum
// rather than raw wall-clock.
public sealed class TimeAnalysisTracker
{
    // How long after a room change the player still counts as travelling. Bounds
    // the movement tail when the next input is far off.
    public static readonly TimeSpan MovementWindow = TimeSpan.FromSeconds(3);

    private enum Activity { Waiting, Moving, Attacking, RestingHp, RestingMa }

    // The independent affliction overlays, in snapshot order. Each is a
    // concurrent in/out timer — index into the _afflictionOn / _afflictionSince
    // / _afflictionTotal arrays.
    private enum Affliction { Blinded, Poisoned, Diseased, Confused, Held }

    private const int AfflictionCount = 5;

    private readonly Func<DateTimeOffset> _clock;

    private DateTimeOffset _lastSettle;

    // Gate: time accrues only while in-game. Disarmed until the first in-game
    // prompt of the session (NoteInGame) and re-disarmed on disconnect /
    // character switch (Suspend), so BBS-menu and offline spans never count.
    private bool _started;

    // Latest activity inputs (cached so a settle can classify the slice that
    // just ended before the new value takes effect for the next slice).
    private bool _inCombat;
    private PlayerPosition _position;
    private int _hp, _maxHp, _ma, _maxMa;
    private DateTimeOffset? _lastRoomChangeAt;
    private bool _moveInFlight;
    private string _waitCause = NothingRunning;

    // Activity partition (sums to TimeOn).
    private TimeSpan _waiting, _moving, _attacking, _restingHp, _restingMa;
    private int _rests;
    // Waiting by cause; sums to _waiting.
    private readonly Dictionary<string, TimeSpan> _waitingBy = new(StringComparer.Ordinal);

    // The cause before any is noted, and when nothing holds and nothing runs.
    public const string NothingRunning = "nothing running";

    // Affliction overlays — each its own little in/out timer, indexed by
    // Affliction. Parallel arrays keep the five overlays uniform: _afflictionOn
    // is the live state, _afflictionSince the instant it last switched on, and
    // _afflictionTotal the accumulated time while on.
    private readonly bool[] _afflictionOn = new bool[AfflictionCount];
    private readonly DateTimeOffset[] _afflictionSince = new DateTimeOffset[AfflictionCount];
    private readonly TimeSpan[] _afflictionTotal = new TimeSpan[AfflictionCount];

    // Raised after any input updates the tallies, so the Time Analysis VM can
    // refresh. Fires on the dispatch thread.
    public event Action? Changed;

    public TimeAnalysisTracker(Func<DateTimeOffset>? clock = null)
    {
        _clock = clock ?? (static () => DateTimeOffset.Now);
        DateTimeOffset now = _clock();
        _lastSettle = now;
        _position = PlayerPosition.Standing;
        for (int i = 0; i < AfflictionCount; i++) _afflictionSince[i] = now;
    }

    // Push the player's combat / position / vitals (all carried on the same
    // PlayerState source). Pool levels distinguish resting for HP from resting
    // for mana.
    public void NotePlayerState(
        bool inCombat, PlayerPosition position, int hp, int maxHp, int ma, int maxMa)
    {
        Settle(_clock());
        if (_started && IsResting(position) && !IsResting(_position)) _rests++;
        _inCombat = inCombat;
        _position = position;
        _hp = hp; _maxHp = maxHp; _ma = ma; _maxMa = maxMa;
        Changed?.Invoke();
    }

    // Push the local player's affliction state (from ConditionTracker). Each
    // flag is an overlay timer, independent of the activity partition and of one
    // another. held is the movement-prevented condition.
    public void NoteAfflictions(
        bool blinded, bool poisoned, bool diseased, bool confused, bool held)
    {
        DateTimeOffset now = _clock();
        Settle(now);
        SetAffliction(Affliction.Blinded, blinded, now);
        SetAffliction(Affliction.Poisoned, poisoned, now);
        SetAffliction(Affliction.Diseased, diseased, now);
        SetAffliction(Affliction.Confused, confused, now);
        SetAffliction(Affliction.Held, held, now);
        Changed?.Invoke();
    }

    // Flip one overlay's live state; a fresh on-edge stamps the start instant so
    // Settle accrues from here. (Settle has already drained the time up to now
    // for any overlay that was already on, so no time is lost on a toggle.)
    private void SetAffliction(Affliction a, bool on, DateTimeOffset now)
    {
        int i = (int)a;
        if (on && !_afflictionOn[i]) _afflictionSince[i] = now;
        _afflictionOn[i] = on;
    }

    // Mark that the player just moved to a new room — opens the MovementWindow
    // during which they count as travelling.
    public void NoteRoomChanged()
    {
        DateTimeOffset now = _clock();
        Settle(now);
        _lastRoomChangeAt = now;
        Changed?.Invoke();
    }

    // Why the character is standing still now, for the Waiting breakdown. Settles
    // the slice so far to the cause that held across it.
    public void NoteWaitCause(string cause)
    {
        if (string.IsNullOrWhiteSpace(cause) || cause == _waitCause) return;
        Settle(_clock());
        _waitCause = cause;
    }

    // A move has gone out and the game hasn't yet shown where it landed (the room
    // tracker's Pending). That second or so is travel: a loop that moves on the
    // moment a fight ends would otherwise book it to Waiting after every kill.
    public void NoteMoveInFlight(bool inFlight)
    {
        if (inFlight == _moveInFlight) return;
        Settle(_clock());
        _moveInFlight = inFlight;
        Changed?.Invoke();
    }

    // Arm the tracker: the player reached the in-game prompt, so begin
    // attributing wall-clock time. Idempotent within a session — only the first
    // call after construction / Suspend takes effect, so it's safe to wire to
    // every prompt observation. Re-anchors the settle cursor to now, excluding
    // the preceding BBS-menu / offline span.
    public void NoteInGame()
    {
        if (_started) return;
        DateTimeOffset now = _clock();
        _started = true;
        _lastSettle = now;
        for (int i = 0; i < AfflictionCount; i++) _afflictionSince[i] = now;
        Changed?.Invoke();
    }

    // Disarm the tracker, freezing the tallies where they stand — called on
    // disconnect and at the character-switch boundary. Accrued totals survive (a
    // play session spans reconnects); accrual simply pauses until the next
    // in-game prompt re-arms it via NoteInGame.
    public void Suspend()
    {
        Settle(_clock());   // capture time up to the pause point (no-op if already disarmed)
        _started = false;
        Changed?.Invoke();
    }

    // Point-in-time copy of the session's time breakdown, settled to the current
    // instant so the in-progress slice is included.
    public TimeAnalysisStats Snapshot()
    {
        DateTimeOffset now = _clock();
        Settle(now);
        return new TimeAnalysisStats(
            // In-game wall-clock is the activity partition's sum: time accrues
            // only while armed, so the partition already excludes BBS-menu and
            // offline spans. Deriving TimeOn from it keeps the buckets summing to
            // it by construction.
            TimeOn:    _waiting + _moving + _attacking + _restingHp + _restingMa,
            Waiting:   _waiting,
            Moving:    _moving,
            Attacking: _attacking,
            RestingHp: _restingHp,
            RestingMa: _restingMa,
            Blinded:   _afflictionTotal[(int)Affliction.Blinded],
            Poisoned:  _afflictionTotal[(int)Affliction.Poisoned],
            Diseased:  _afflictionTotal[(int)Affliction.Diseased],
            Confused:  _afflictionTotal[(int)Affliction.Confused],
            Held:      _afflictionTotal[(int)Affliction.Held])
        {
            WaitingBy = _waitingBy.Where(kv => kv.Value > TimeSpan.Zero)
                .OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => new WaitCauseTime(kv.Key, kv.Value)).ToArray(),
            Rests = _rests,
        };
    }

    // How many times Reset has run: what the figures were last read after counts
    // only while this stands (LapAverages).
    public int Resets { get; private set; }

    // Zero every counter and re-anchor the settle cursor — the @reset / "Reset
    // session" wipe, matching the other session trackers. Leaves the in-game arm
    // state untouched, so a reset taken mid-session keeps counting from now;
    // Suspend is the path that re-disarms for a fresh character / connection.
    public void Reset()
    {
        Resets++;
        DateTimeOffset now = _clock();
        _lastSettle = now;
        _waiting = _moving = _attacking = _restingHp = _restingMa = TimeSpan.Zero;
        _rests = 0;
        _waitingBy.Clear();
        _inCombat = false;
        _position = PlayerPosition.Standing;
        _hp = _maxHp = _ma = _maxMa = 0;
        _lastRoomChangeAt = null;
        _moveInFlight = false;
        for (int i = 0; i < AfflictionCount; i++)
        {
            _afflictionOn[i] = false;
            _afflictionSince[i] = now;
            _afflictionTotal[i] = TimeSpan.Zero;
        }
        Changed?.Invoke();
    }

    // Attribute the wall-clock slice [_lastSettle, now] to the activity bucket(s)
    // that held across it, and advance the affliction overlays. Splits at the
    // movement-window boundary — the only edge that changes the classification
    // by the passage of time alone.
    private void Settle(DateTimeOffset now)
    {
        if (!_started) return;   // accrue only while in-game (see NoteInGame)
        if (now <= _lastSettle) return;

        DateTimeOffset cursor = _lastSettle;
        while (cursor < now)
        {
            Activity a = Classify(cursor);
            DateTimeOffset sliceEnd = now;
            // A move in flight is travel until it lands, however long; only the
            // window after a room change runs out by itself.
            if (a == Activity.Moving && !_moveInFlight && _lastRoomChangeAt is { } moved)
            {
                DateTimeOffset windowEnd = moved + MovementWindow;
                if (windowEnd < sliceEnd) sliceEnd = windowEnd;
            }
            Add(a, sliceEnd - cursor);
            cursor = sliceEnd;
        }
        _lastSettle = now;

        for (int i = 0; i < AfflictionCount; i++)
        {
            if (!_afflictionOn[i]) continue;
            _afflictionTotal[i] += now - _afflictionSince[i];
            _afflictionSince[i] = now;
        }
    }

    // The active activity bucket at instant 'at', by priority: combat > movement
    // (a move in flight, or within the window) > resting > waiting. Afflictions are overlays and
    // deliberately absent here.
    private Activity Classify(DateTimeOffset at)
    {
        if (_inCombat) return Activity.Attacking;
        if (_moveInFlight) return Activity.Moving;
        if (_lastRoomChangeAt is { } moved && at - moved < MovementWindow)
            return Activity.Moving;
        // Meditating regains mana; plain resting regains HP first, then mana
        // once HP is topped — inferred from the observed pool gaps.
        if (_position == PlayerPosition.Meditating) return Activity.RestingMa;
        if (_position == PlayerPosition.Resting)
            return _hp < _maxHp ? Activity.RestingHp
                 : _ma < _maxMa ? Activity.RestingMa
                 : Activity.RestingHp;
        return Activity.Waiting;
    }

    private static bool IsResting(PlayerPosition p) =>
        p is PlayerPosition.Resting or PlayerPosition.Meditating;

    private void Add(Activity a, TimeSpan d)
    {
        switch (a)
        {
            case Activity.Waiting:
                _waiting += d;
                _waitingBy[_waitCause] = _waitingBy.GetValueOrDefault(_waitCause) + d;
                break;
            case Activity.Moving:    _moving    += d; break;
            case Activity.Attacking: _attacking += d; break;
            case Activity.RestingHp: _restingHp += d; break;
            case Activity.RestingMa: _restingMa += d; break;
        }
    }
}
