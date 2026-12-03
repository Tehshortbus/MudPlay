using System.Globalization;
using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// Carries one selected flag quest through its steps, from the Start button only.
//
// Every decision starts from a fresh server reading of the quest flag (QuestFlagSyncManager
// through QuestRunPorts.ReadFresh: `abil` on Paradigm and Anomaly, the god dump on Stock): the step to work is the first whose value is above
// the stage read, and a step counts as done only when a later read shows the flag moved.
// A death seen, experience, an item arriving or leaving, the saved Complete box and the
// journal's ticks prove nothing here — kill credit is presence in the room at the death,
// and only the flag says whether this character got it.
//
// The run drives the client's own services and nothing of its own: the walker (which
// fetches route keys on its way), the shop buy, the combat engine's @kill retarget. It
// never sends a command while the character is busy staying alive, never touches a walk
// another engine started, and Stop or Pause ends only its own walk and timers.
//
// Every wait is bounded and every retry goes back through a fresh read. A step tried
// MaxStepTries times without the flag moving pauses the run; a hand-in whose reply
// didn't move the flag is never repeated until a fresh inventory shows the items are
// still held — and if they are gone, the run fails rather than hand over more.
public sealed class QuestRunner
{
    public const string LogCategory = "QuestRunner";

    // After a command, before the flag read (the read's own `abil` is the barrier that
    // proves the command was taken in, this just lets the reply lines land first).
    public TimeSpan SettleWindow { get; set; } = TimeSpan.FromSeconds(1);
    // How often a wait looks again (a monster showing, a fight ending, the character idle).
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(2);
    // How long an NPC or a kill target may take to show before the run pauses.
    public TimeSpan PresenceWindow { get; set; } = TimeSpan.FromSeconds(30);
    // How long the run waits for combat / rest / flight to finish before it acts.
    public TimeSpan SurvivalWindow { get; set; } = TimeSpan.FromMinutes(5);
    public TimeSpan FightWindow { get; set; } = TimeSpan.FromMinutes(5);
    // How long a kill step's monster may stay listed with nothing fighting it before the
    // run reads the flag: a roster can list a monster already dead (a misread line), and
    // the kill may have counted.
    public TimeSpan QuietFightWindow { get; set; } = TimeSpan.FromSeconds(6);
    public TimeSpan TravelWindow { get; set; } = TimeSpan.FromMinutes(20);
    // How often, and how long apart, the run takes up again a walk the walker gave up
    // part-way before it pauses with the walker's reason. Moves the game keeps refusing
    // are often a condition that wears off (`You fumble in confusion!`, cast in the Dark
    // Temple on the way out with the chalice).
    public int MaxWalkRetries { get; set; } = 3;
    public TimeSpan WalkRetryWait { get; set; } = TimeSpan.FromSeconds(15);
    // How long the walker may stand idle, with no journey to the run's room standing,
    // before the run takes its walk to be over without a word it could go by.
    public TimeSpan WalkIdleWindow { get; set; } = TimeSpan.FromSeconds(10);
    // A buy's or a give's item to arrive.
    public TimeSpan ItemWindow { get; set; } = TimeSpan.FromSeconds(6);
    public TimeSpan InventoryWindow { get; set; } = TimeSpan.FromSeconds(6);
    public int MaxStepTries { get; set; } = 2;
    public int MaxGatherTries { get; set; } = 2;
    public int MaxReadTries { get; set; } = 2;
    // A hunt for a door key only monsters drop ends at whichever comes first: this many
    // kills of its droppers, or this long. At 20% a kill, 15 kills leave a run without the
    // key about one time in 30. A drop at a lower chance gets as many more kills and as
    // much longer (HuntScale), so a hunt at any chance comes up empty about as seldom.
    public int MaxKeyHuntKills { get; set; } = 15;
    public TimeSpan KeyHuntWindow { get; set; } = TimeSpan.FromMinutes(20);
    // A farm's loop left standing still this long, with nothing else moving the character
    // or keeping it busy, is started again by the run.
    public TimeSpan FarmIdleWindow { get; set; } = TimeSpan.FromSeconds(30);
    // How long the hunt looks round a lair it has walked into before it goes on to the
    // next: the room's list of who is here can trail the arrival by a moment. A lair fills
    // as the character walks in, so what isn't here by then isn't coming for the waiting.
    public TimeSpan LairGlanceWindow { get; set; } = TimeSpan.FromSeconds(2);
    // When a lair is worth walking into again, where the lair's own clock isn't known:
    // most lairs' slots are back within two minutes of the kill, and none sooner than 30 s.
    public TimeSpan LairRevisitWindow { get; set; } = TimeSpan.FromMinutes(2);
    public TimeSpan MinLairRevisit { get; set; } = TimeSpan.FromSeconds(30);

    private readonly QuestRunPorts _p;

    private QuestRunState _state = QuestRunState.Idle;
    private QuestRunPhase _phase;
    private QuestRunTarget? _target;
    private QuestRunPlan? _plan;
    // Where the character's evil points lay when the plan was laid out: it is laid out
    // again when they are read differently (a `who`, an evil act's dark cloud).
    private (double Lo, double Hi)? _planEvil;
    private QuestRunStep? _step;
    // The stage the step under way was begun from: its own move stays "7 → 8" once the
    // flag has reached 8.
    private int? _stepFrom;
    private int? _stage;
    private QuestFlagReading? _lastReading;
    private string _action = string.Empty;
    private string? _reason;

    // Bumped whenever the work a timer or a read was started for is over, so a stale
    // tick or a late reply is a no-op.
    private int _tick;
    private CancellationTokenSource _cts = new();

    private int _epoch;
    private string? _identity;
    private bool _needsRevalidation;

    private RoomKey? _walkTarget;
    private Action? _onArrive;
    // The leg of the run's walk the walker is on: the walk's own room, or the place of a
    // side trip the walker makes for it first (a giver's key, a summoned monster's).
    private RoomKey? _walkLeg;
    // Walks given up part-way and taken up again since the run last arrived somewhere.
    private int _walkRetries;
    // Set while the run itself is starting or stopping a walk: the walker raises Stopped
    // for the walk it supersedes, and that churn is ours, not someone taking over.
    private bool _drivingWalker;

    private readonly Dictionary<int, int> _stepTries = new();
    private readonly Dictionary<int, int> _gatherTries = new();
    // Items whose tries were fights (a kill source), for the pause that ends them.
    private readonly HashSet<int> _gatherByKill = new();

    // A door key being hunted (QuestKeyHunt): when each lair of its ground is next worth
    // walking into (a lair not listed hasn't been looked at yet), the kills so far, when
    // it began, the walk it is for and what carries on once the key is held.
    private QuestKeyHunt? _hunt;
    private readonly Dictionary<RoomKey, DateTimeOffset> _huntDue = new();
    private int _huntKills;
    private DateTimeOffset _lastHuntKill;
    private DateTimeOffset _huntStarted;
    private string _huntFor = string.Empty;
    private Action? _afterHunt;
    // The hunt's own bounds (KillBound, TimeBound), and the loop of the game data's it
    // farms its item on when there is one (QuestFarmLoop): the run walks to it, hands
    // the walking to the loop engine and watches. _farming while that loop is the run's
    // to stop; _stoppingFarm while the run itself is stopping it.
    private int _huntMaxKills;
    private TimeSpan _huntWindow;
    private QuestFarmLoop? _farm;
    private bool _farming;
    private bool _stoppingFarm;
    // Keys hunted this run: kept out of Auto-Sell / Auto-Discard while the run lasts, since
    // the way back through the door may want them again.
    private readonly HashSet<int> _huntedKeys = new();
    // What the run got to open a gate on a walk's way, and how many (one each for a party):
    // kept out of Auto-Sell / Auto-Discard while the run lasts, like a hunted key. A ring
    // farmed for an arch is worth selling, and a sell trip on the way there would sell it.
    private readonly Dictionary<int, int> _wayItems = new();
    // The teleports the player allowed this run's walks, as (room, landing) pairs, and the
    // ones a walk turned out to need since: the pause names them, and Resume agrees.
    private readonly HashSet<(RoomKey From, RoomKey To)> _allowedTeleports = new();
    private readonly List<QuestRunTeleport> _pendingTeleports = new();
    private QuestItemSource? _gathering;
    private int _gatherBaseline;
    private bool _gatherSent;
    private Dictionary<int, int> _handInBaseline = new();
    private Action? _onInventory;
    private int _readTries;
    private DateTimeOffset _fightStarted;
    private DateTimeOffset? _quietSince;
    private string _fighting = string.Empty;
    // Whether the run pointed the combat engine at the fight under way, or is watching one
    // the engine had already.
    private bool _fightEngaged;
    private QuestRunStep? _fightStep;
    // The run holds the walker's coin reserve for a buy it is walking to.
    private bool _reserving;
    // The flag value the quest's card showed reached at Start (QuestSectionViewModel.GuideStage).
    private int _guideStage;
    // The player agreed at Start to the evil acts the preview named (QuestRunPreview.EvilActs).
    private bool _evilAgreed;
    // Evil warnings this run switched off: the game's refusal showed them on, so on is
    // how the run leaves them when it ends.
    private bool _warningsOffByRun;

    // What Start disclosed: a run buys and hands over only these.
    private readonly Dictionary<int, long> _disclosedBuys = new();
    private readonly HashSet<int> _disclosedHandIns = new();
    private readonly HashSet<int> _disclosedRouteItems = new();
    // Route items a later leg turned out to need: the pause names them, and Resume agrees.
    private readonly HashSet<int> _pendingRouteItems = new();
    private long _disclosedSpend;
    private long _spent;
    private bool _disclosed;
    // The ways the player picked before Start for the steps that are theirs to choose
    // (QuestRunStep.PlayersChoice), by the value the step sets.
    private readonly Dictionary<int, string> _choices = new();
    // Copies of the hunted item held when the hunt last looked: a new one starts its
    // bounds afresh. And whether the room stood in has had its summoning words, for a
    // hunt's dropper and for a kill step's monster.
    private int _huntHeld;
    private bool _huntSummoned;
    private bool _stepSummoned;
    // Items whose fetch for a gate on a walk's way is being set off right now: the walk
    // to an item's own source that meets the gate it opens doesn't set the same fetch
    // off again. Held only while that fetch is being started, so a fetch that takes
    // several trips (a trade's items, one hunt each) is taken up again after each.
    private readonly HashSet<int> _gateItems = new();

    public QuestRunner(QuestRunPorts ports)
    {
        _p = ports ?? throw new ArgumentNullException(nameof(ports));
    }

    public QuestRunStatus Status { get; private set; } = QuestRunStatus.Idle;

    public event Action? StatusChanged;

    private bool Active => _state is QuestRunState.Starting or QuestRunState.Running or QuestRunState.Paused;

    // ----- Preview ---------------------------------------------------------------

    // What a run of the quest would do from the flag's value read now. Nothing is sent
    // but the read's own `abil`. allowTeleports are the teleports the player has ticked
    // for the run on an earlier preview (QuestRunPreview.Teleports).
    public async Task<QuestRunPreview> PreviewAsync(int flag, int step,
        IReadOnlyCollection<(RoomKey From, RoomKey To)>? allowTeleports = null, CancellationToken ct = default,
        IReadOnlyDictionary<int, string>? choices = null, int guideStage = 0)
    {
        await LearnAlignmentAsync().ConfigureAwait(true);
        (QuestRunTarget? target, QuestRunPlan? plan, string? cannot) = Prepare(flag, step);
        if (cannot is not null || plan is null)
            return new(flag, step, target?.Name ?? string.Empty, false, cannot, [], [], [], []);

        QuestFlagReading reading = WithGuide(await _p.ReadFresh(flag, ct).ConfigureAwait(true), guideStage);
        if (!reading.IsKnown)
            return new(flag, step, plan.QuestName, false, NoReading(flag), [], [], [], []);
        return Disclose(plan, reading.Stage, allowTeleports ?? NoTeleports, choices ?? NoChoices).Preview;
    }

    // The same preview from a value already read (QuestRunPreview.Stage), laid out again
    // as the player ticks or unticks a teleport or picks a way for a step that is theirs
    // to choose. Sends nothing.
    public QuestRunPreview PreviewAt(int flag, int step, int stage, IReadOnlyCollection<(RoomKey From, RoomKey To)> allowTeleports,
        IReadOnlyDictionary<int, string>? choices = null)
    {
        ArgumentNullException.ThrowIfNull(allowTeleports);
        (QuestRunTarget? target, QuestRunPlan? plan, string? cannot) = Prepare(flag, step);
        return cannot is not null || plan is null
            ? new(flag, step, target?.Name ?? string.Empty, false, cannot, [], [], [], [])
            : Disclose(plan, stage, allowTeleports, choices ?? NoChoices).Preview;
    }

    // The character's alignment says which lines are theirs (`evilaligned 40`), which
    // exits are shut to them and which transports will carry them. The client knows it
    // only once a `who` has listed the character: when it doesn't, the run asks for one
    // and gives the answer a moment. In the game only; never at a board's prompt.
    private Task LearnAlignmentAsync()
    {
        if (_p.EvilPoints() is not null || _p.AskAlignment is not { } ask) return Task.CompletedTask;
        if (_p.CannotRead() is not null || _p.CurrentRoom() is null) return Task.CompletedTask;
        _p.Log?.Info(LogCategory, "The character's alignment isn't known yet: sending `who` to read it.");
        ask();
        if (_p.EvilPoints() is not null) return Task.CompletedTask;
        TaskCompletionSource known = new();
        int looks = 0;
        void Look()
        {
            if (_p.EvilPoints() is not null || ++looks >= AlignmentLooks) known.TrySetResult();
            else _p.ArmTimer(AlignmentPoll, Look);
        }
        _p.ArmTimer(AlignmentPoll, Look);
        return known.Task;
    }

    private static readonly TimeSpan AlignmentPoll = TimeSpan.FromMilliseconds(500);
    private const int AlignmentLooks = 6;

    private static readonly IReadOnlyCollection<(RoomKey From, RoomKey To)> NoTeleports = Array.Empty<(RoomKey, RoomKey)>();
    private static readonly IReadOnlyDictionary<int, string> NoChoices = new Dictionary<int, string>();

    // ----- Control -------------------------------------------------------------------

    // allowTeleports: the teleports the player allowed this run's walks on the preview,
    // beyond the ones automatic walks may use anyway. They hold for this run alone and
    // change nothing on Settings → Teleports. choices are the ways the player picked on
    // the preview for the steps that are theirs to choose (QuestRunChoice), by step value.
    public async Task StartAsync(int flag, int step, IReadOnlyCollection<(RoomKey From, RoomKey To)>? allowTeleports = null,
        IReadOnlyDictionary<int, string>? choices = null, bool evilActsAgreed = false, int guideStage = 0)
    {
        await LearnAlignmentAsync().ConfigureAwait(true);
        if (Active)
        {
            _p.Log?.Info(LogCategory, $"Start ignored — a run of {_plan?.QuestName ?? "a quest"} is already {_state}.");
            return;
        }

        ResetRun();
        _evilAgreed = evilActsAgreed;
        _guideStage = guideStage;
        if (allowTeleports is not null) _allowedTeleports.UnionWith(allowTeleports);
        if (choices is not null)
            foreach ((int value, string way) in choices) _choices[value] = way;
        (QuestRunTarget? target, QuestRunPlan? plan, string? cannot) = Prepare(flag, step);
        if (cannot is not null || plan is null || target is null)
        {
            _state = QuestRunState.Idle;
            _reason = $"can't start: {cannot}";
            _p.Log?.Info(LogCategory, $"Start refused for flag {flag} step {step} — {cannot}.");
            Publish();
            return;
        }

        if (_p.MovementBusy() is { } busy)
        {
            _state = QuestRunState.Idle;
            _reason = $"can't start: movement belongs to {busy}";
            _p.Log?.Info(LogCategory, $"Start refused for {plan.QuestName} — movement belongs to {busy}.");
            Publish();
            return;
        }

        _target = target;
        _plan = plan;
        _planEvil = _p.EvilPoints();
        _identity = _p.Identity();
        _epoch = _p.Epoch();
        _state = QuestRunState.Starting;
        _phase = QuestRunPhase.Planning;
        _action = $"reading flag {flag}";
        _p.Log?.Info(LogCategory, $"Run started: {plan.QuestName} (flag {flag}, step {step}, complete at {plan.CompleteValue})"
            + (_allowedTeleports.Count == 0 ? string.Empty
                : $"; allowed this run: {_allowedTeleports.Count} teleport exit(s) ({string.Join(", ", _allowedTeleports.Select(t => $"{t.From}>{t.To}"))})")
            + (_choices.Count == 0 ? string.Empty
                : "; ways picked: " + string.Join(", ", _choices.Select(c => string.Create(CultureInfo.InvariantCulture, $"to {c.Key} by {c.Value}"))))
            + ".");
        Publish();

        int tick = _tick;
        QuestFlagReading reading = await ReadAsync(flag).ConfigureAwait(true);
        if (tick != _tick) return;
        Advance(reading);
    }

    // What the run may buy and hand over, fixed from the first known reading (normally
    // Start's; a Resume's when Start's read never came back).
    private void DiscloseOnce(QuestRunPlan plan, int stage)
    {
        if (_disclosed) return;
        _disclosed = true;
        // A step the run can't do, or an item nothing trusted sells, pauses it when it
        // gets there, with the reason; the preview showed the same.
        Disclosure d = Disclose(plan, stage, _allowedTeleports, _choices);
        foreach ((int item, long price) in d.Buys) _disclosedBuys[item] = price;
        _disclosedHandIns.UnionWith(d.HandIns);
        _disclosedRouteItems.UnionWith(d.RouteItems);
        _disclosedSpend = d.Spend;
        if (d.Preview.Purchases.Count > 0 || d.Preview.HandIns.Count > 0)
            _p.Log?.Info(LogCategory, "Disclosed — purchases: " + Join(d.Preview.Purchases)
                + "; hand-ins: " + Join(d.Preview.HandIns) + ".");
    }

    public void Pause()
    {
        if (_state is QuestRunState.Starting or QuestRunState.Running) Pause("paused by the player");
    }

    // guideStage: what the quest's card shows reached now (QuestSectionViewModel.GuideStage),
    // which on Stock a step ticked by hand during the pause has moved on.
    public void Resume(int guideStage = 0)
    {
        _guideStage = Math.Max(_guideStage, guideStage);
        if (_state != QuestRunState.Paused || _plan is null) return;
        if (_needsRevalidation)
        {
            _reason = "reconnected — revalidate the run before resuming";
            Publish();
            return;
        }
        if (_p.Identity() != _identity)
        {
            StopRun("the character or realm changed");
            return;
        }
        if (_p.Epoch() != _epoch)
        {
            NeedRevalidation("the server's flag data was reset");
            return;
        }
        if (_p.MovementBusy() is { } busy)
        {
            _reason = $"movement belongs to {busy} — stop it, then Resume";
            Publish();
            return;
        }

        // The player's Resume agrees to the route items and the teleports the pause named,
        // and gives every step and fetch a fresh set of tries.
        _disclosedRouteItems.UnionWith(_pendingRouteItems);
        _pendingRouteItems.Clear();
        if (_pendingTeleports.Count > 0)
        {
            _p.Log?.Info(LogCategory, "Resume allows this run " + TeleportNames(_pendingTeleports) + ".");
            foreach (QuestRunTeleport teleport in _pendingTeleports) _allowedTeleports.UnionWith(teleport.Exits);
            _pendingTeleports.Clear();
        }
        _stepTries.Clear();
        _gatherTries.Clear();
        _gatherByKill.Clear();
        _walkRetries = 0;
        _state = QuestRunState.Running;
        _reason = null;
        _p.Log?.Info(LogCategory, $"Resumed {_plan.QuestName}.");
        ReadThenAdvance();
    }

    public void Stop()
    {
        if (!Active) return;
        StopRun("stopped by the player");
    }

    // After a reconnect: same character, a known room, a loaded pack and a fresh flag read
    // before Resume is allowed again.
    public void RevalidateAfterReconnect() => _ = RevalidateAsync();

    // True from a reconnect until that check has passed: Resume is refused meanwhile.
    public bool NeedsRevalidation => _needsRevalidation;

    private async Task RevalidateAsync()
    {
        if (_state != QuestRunState.Paused || !_needsRevalidation || _plan is null) return;
        if (_p.Identity() != _identity)
        {
            StopRun("the character or realm changed");
            return;
        }
        if (_p.CannotRead() is { } cannot)
        {
            Revalidating($"the quest flag can't be read yet: {cannot}");
            return;
        }
        if (_p.CurrentRoom() is null)
        {
            Revalidating("the room isn't known yet — look, then revalidate");
            return;
        }
        if (!_p.InventoryLoaded())
        {
            _p.RefreshInventory();
            Revalidating("the inventory isn't read yet — revalidate once it is");
            return;
        }

        Revalidating("reading the flag");
        int tick = _tick;
        QuestFlagReading reading = await ReadAsync(_plan.Flag).ConfigureAwait(true);
        if (tick != _tick || _state != QuestRunState.Paused) return;
        if (!reading.IsKnown)
        {
            Revalidating(NoReading(_plan.Flag));
            return;
        }
        if (_stage is int prior && reading.Stage < prior)
        {
            Fail(WentDown(prior, reading.Stage));
            return;
        }
        Confirmed(reading);
        _epoch = _p.Epoch();
        _needsRevalidation = false;
        _reason = "revalidated — press Resume to carry on";
        _p.Log?.Info(LogCategory, $"Revalidated after reconnect: flag {_plan.Flag} = {reading.Stage}.");
        Publish();
    }

    // Copies of an item a run that is under way (or paused) still needs held, so the
    // client's own auto-sell and auto-discard leave them be. 0 for anything else.
    public int KeepCountFor(int itemId)
    {
        if (!Active || _plan is null) return 0;
        if (_huntedKeys.Contains(itemId)) return 1;
        if (_hunt is { ForItem: true } hunt && hunt.KeyItemId == itemId) return hunt.Count;
        if (_wayItems.TryGetValue(itemId, out int forTheWay)) return forTheWay;
        int stage = _stage ?? 0;
        int takes = 0;
        bool checks = false;
        foreach (QuestRunStep step in _plan.Steps.SelectMany(s => s.Choices ?? new[] { s }))
        {
            if (step.SetsValue <= stage) continue;
            if (step.TakesItems.Contains(itemId)) takes += step.Need(itemId);
            checks |= step.NeedsItems.Contains(itemId) || step.NeedsOneOf?.Any(set => set.Contains(itemId)) == true;
        }
        // What a trade on the way to a step's item takes is kept as well.
        if (_gathering is { } trade)
            foreach ((int taken, int count) in trade.Takes)
                if (taken == itemId) takes = Math.Max(takes, count);
        return Math.Max(takes, checks ? 1 : 0);
    }

    // State, plan position, last reading, tries and spending in one line, for the bug report.
    public string Describe()
    {
        if (_state == QuestRunState.Idle && _plan is null) return _reason is null ? "idle" : $"idle — {_reason}";
        string reading = _lastReading is { } r
            ? $"flag {r.Flag} = {r.Stage} ({r.SourceText}, {r.At:HH:mm:ss})"
            : "no reading yet";
        string step = _step is { } s
            ? $"; step {s.Text} (tries {_stepTries.GetValueOrDefault(s.SetsValue)}/{MaxStepTries})"
            : string.Empty;
        string walk = (_walkTarget is { } w ? $"; walking to {w}" : string.Empty)
            + (_walkRetries > 0 ? string.Create(CultureInfo.InvariantCulture, $"; walks given up and taken up again {_walkRetries}/{MaxWalkRetries}") : string.Empty);
        string gather = _gathering is { } g
            ? g.Kind == QuestItemSourceKind.Kill
                ? $"; killing {g.Label} ({g.Room}) for {ItemName(g.ItemId)} (fights {_gatherTries.GetValueOrDefault(g.ItemId)}/{MaxGatherTries})"
                : $"; getting {ItemName(g.ItemId)} from {g.Label} ({g.Room})"
            : string.Empty;
        string huntGround = _hunt is not { } onGround ? string.Empty
            : _farm is null ? $"lairs {string.Join(" ", onGround.Lairs.Select(l => l.Room))}; {_huntDue.Count} looked at"
            : $"loop {(_farming ? "running" : "not started")}";
        string hunting = _hunt is { } h
            ? string.Create(CultureInfo.InvariantCulture,
                $"; hunting {Droppers(h)} for {ItemName(h.KeyItemId)} for {_huntFor} {HuntPlace(h)} ({huntGround}; "
                + $"kills {_huntKills}/{_huntMaxKills}, {(_p.Now() - _huntStarted).TotalMinutes:0} of {_huntWindow.TotalMinutes:0} min)")
            : string.Empty;
        string teleports = (_allowedTeleports.Count == 0 ? string.Empty
                : $"; teleports allowed this run: {string.Join(", ", _allowedTeleports.Select(t => $"{t.From}>{t.To}"))}")
            + (_pendingTeleports.Count == 0 ? string.Empty : $"; Resume would allow {TeleportNames(_pendingTeleports)}");
        string money = _disclosedSpend > 0
            ? string.Create(CultureInfo.InvariantCulture, $"; spent {_spent}/{_disclosedSpend} copper")
            : string.Empty;
        string reason = _reason is null ? string.Empty : $"; reason: {_reason}";
        string reval = _needsRevalidation ? "; needs revalidation" : string.Empty;
        string ways = _choices.Count == 0 ? string.Empty
            : "; ways picked: " + string.Join(", ", _choices.Select(c => string.Create(CultureInfo.InvariantCulture, $"to {c.Key} by {c.Value}")));
        return $"{_state}/{_phase} — {_plan?.QuestName} (flag {_plan?.Flag}, step {_plan?.Step}, complete at {_plan?.CompleteValue}); "
            + reading + step + walk + gather + hunting + teleports + ways + money + reval + reason;
    }

    // ----- Lifecycle inputs (UI thread) -----------------------------------------------

    public void OnWalkEvent(WalkEvent e)
    {
        if (_walkTarget is not RoomKey target || _onArrive is null) return;
        // The walker makes a walk in legs when it fetches something on its way (a giver's
        // key, a summoned monster's drop): a side trip, then the leg on. Each leg starts
        // and arrives by itself, and the journey they belong to is the run's walk until
        // a leg to its own end arrives, fails or is stopped.
        bool journeyStands = _p.WalkJourney() == target;
        if (e.Kind == WalkEventKind.Started)
        {
            if (journeyStands || e.Destination == target) _walkLeg = e.Destination;
            return;
        }
        bool ours = e.Destination is null || e.Destination == target || (_walkLeg is not null && e.Destination == _walkLeg);
        switch (e.Kind)
        {
            // An errand of the client's (a sell trip, a flee) stops the walk only to take
            // it up again itself: the run waits for that, and WatchWalk sees to it that
            // the walk does go on.
            case WalkEventKind.Stopped when !_drivingWalker && ours && e.WillResume:
                _p.Log?.Info(LogCategory, $"The walk to {target} was stopped for an errand that takes it up again ({e.Detail}): waiting for it.");
                break;
            case WalkEventKind.Stopped when !_drivingWalker && ours:
                // The walk is already over (often superseded by someone else's, which
                // the walker may still be starting): forget it, so the pause stops nothing.
                _walkTarget = null;
                Pause($"the walk to {target} was stopped ({e.Detail})");
                break;
            case WalkEventKind.Finished when _p.CurrentRoom() == target:
                Arrived();
                break;
            // A side trip arrived or came to nothing with the journey still standing:
            // the walker goes on to the leg that follows, and WatchWalk sees to it that
            // it does.
            case WalkEventKind.Finished or WalkEventKind.Failed when journeyStands && e.Destination != target:
                _p.Log?.Debug(LogCategory, $"The walk to {target}: its side trip to {e.Destination} is over ({e.Detail}); the walker goes on.");
                break;
            // A failure inside the run's own WalkTo call comes back as WalkTo's answer,
            // which TravelTo pauses with; pausing here as well would say it twice.
            case WalkEventKind.Failed or WalkEventKind.Finished when ours && !_drivingWalker:
                _walkTarget = null;
                if (e.Kind == WalkEventKind.Failed && RetryWalk(target, e.Detail)) break;
                Pause($"couldn't reach {target} ({e.Detail})");
                break;
            // The walker ended the run's walk somewhere else (it re-points a walk one
            // room short of a room it won't enter): that walk is over, and waiting out
            // its window would say nothing.
            case WalkEventKind.Finished when !_drivingWalker && _p.WalkDestination() is null:
                _walkTarget = null;
                Pause($"the walk to {target} ended at {_p.CurrentRoom()} ({e.Detail}): go in yourself, then Resume");
                break;
        }
    }

    // The walker gave the run's walk up part-way. The run waits a moment and starts again
    // from a fresh read (a hunt, from its next lair), MaxWalkRetries times between
    // arrivals; after that the walker's reason is the pause. False when it won't retry.
    private bool RetryWalk(RoomKey target, string detail)
    {
        if (_state != QuestRunState.Running || _walkRetries >= MaxWalkRetries) return false;
        _walkRetries++;
        _onArrive = null;
        _action = string.Create(CultureInfo.InvariantCulture,
            $"the walk to {target} was given up ({detail}); trying again in {WalkRetryWait.TotalSeconds:0} s ({_walkRetries} of {MaxWalkRetries})");
        _p.Log?.Info(LogCategory, string.Create(CultureInfo.InvariantCulture,
            $"The walk to {target} was given up part-way ({detail}): trying again in {WalkRetryWait.TotalSeconds:0} s ({_walkRetries} of {MaxWalkRetries})."));
        Publish();
        Arm(WalkRetryWait, () =>
        {
            if (_hunt is not null) HuntNext();
            else ReadThenAdvance();
        });
        return true;
    }

    // A whole `i` was read: the only pack a decision about a hand-in may rest on.
    public void OnFullInventoryParsed()
    {
        if (!Active || _onInventory is not { } then) return;
        _onInventory = null;
        _tick++;
        then();
    }

    public void OnInventoryChanged()
    {
        if (!Active || _onInventory is not null) return;
        // The key came while a hunt was on, wherever it was (met on the road, in a lair
        // on the way to another): the hunt's own walk has nothing left to walk for.
        if (_hunt is { } hunt && _p.CarriedCount(hunt.KeyItemId) >= hunt.Count)
        {
            _tick++;
            DropOwnWalk("the hunted item is carried");
            StopFarm("the hunted item is carried");
            HuntDone();
            return;
        }
        if (_phase == QuestRunPhase.Gathering) FetchIsOver();
    }

    // The item a fetch is out for is in the pack: more of it than when the fetch began
    // (Gather). The source's own answer brings it, and so does anything else: the combat
    // engine kills a monster as the character walks into its room, before that walk is
    // over for the run, and what its death hands over is there first; a drop is picked up
    // on the road. Whatever brought it, the fetch is over, its walk with it, and the step
    // looks again at what it still needs. False when nothing came.
    private bool FetchIsOver()
    {
        if (_gathering is not { } g || _p.CarriedCount(g.ItemId) <= _gatherBaseline) return false;
        if (g.Kind == QuestItemSourceKind.Buy && _gatherSent) _spent += g.PriceCopper ?? 0;
        string item = ItemName(g.ItemId);
        _p.Log?.Info(LogCategory, _gatherSent ? $"Got {item} from {g.Label}."
            : g.Kind == QuestItemSourceKind.Kill ? $"Got {item}: {g.Label} died before the fight was the run's to start, and {item} is in the pack."
            : $"{item} is in the pack before the run asked {g.Label} for it.");
        _gathering = null;
        // It came: the next copy, if the step takes more, starts with its own tries.
        _gatherTries.Remove(g.ItemId);
        _tick++;
        ReleaseReserve();
        DropOwnWalk($"{item} is carried");
        if (_step is { } step) Begin(step);
        return true;
    }

    // The room's floor was read again (`You notice … here.`). While a key is hunted it is
    // picked up wherever it shows: a dropper dies to the combat engine on the walk to the
    // ground as readily as in a lair, and its drop lands loose with no line of its own
    // (GAME_MECHANICS "Monster drops land on the ground"). A `get` leaves a fight alone.
    public void OnFloorSurveyed()
    {
        if (!Active || _hunt is not { } hunt) return;
        if (_p.CarriedCount(hunt.KeyItemId) >= hunt.Count || !_p.OnFloor(hunt.KeyItemId)) return;
        _p.Log?.Info(LogCategory, $"{ItemName(hunt.KeyItemId)} is on the floor of {_p.CurrentRoom()} — picking it up.");
        PickUp(hunt.KeyItemId);
    }

    // The item a hunt is out for right now: the client looks at the floor after a kill
    // that can drop it, whatever its own Auto-collect flag says (PostKillFloorCheck).
    public bool Hunts(int itemId) => Active && _hunt is { } hunt && hunt.KeyItemId == itemId;

    // A monster this character is credited with died; the numbers are the ones its name
    // can stand for. A dropper's death is one of the hunt's kills wherever it fell: the
    // combat engine kills one standing in a lair as the character walks in, before the
    // hunt's own look round can name it, and one met on the walk there just the same.
    public void OnMonsterKilled(IReadOnlyCollection<int> monsters)
    {
        if (!Active || _hunt is not { } hunt) return;
        string? dropper = hunt.Droppers.Where(d => monsters.Contains(d.MonsterId)).Select(d => d.MonsterName).FirstOrDefault();
        if (dropper is null) return;
        _huntKills++;
        _lastHuntKill = _p.Now();
        _p.Log?.Info(LogCategory, string.Create(CultureInfo.InvariantCulture,
            $"Killed a {dropper.ToLowerInvariant()} at {_p.CurrentRoom()}: kill {_huntKills} of at most {_huntMaxKills} for {ItemName(hunt.KeyItemId)}."));
    }

    private void PickUp(int itemId)
    {
        if (_p.Collect is { } collect) collect(itemId);
        else _p.Send("get " + ItemName(itemId));
    }

    // "You cannot afford <item>." while one of the run's buys is out.
    public void OnBuyRefused(string itemName)
    {
        if (_gathering is not { Kind: QuestItemSourceKind.Buy } g || _walkTarget is not null) return;
        string wanted = ItemName(g.ItemId);
        if (!string.Equals(itemName.Trim(), wanted, StringComparison.OrdinalIgnoreCase)) return;
        Pause($"{g.Label} won't sell {wanted}: the game says it can't be afforded");
    }

    // Any other answer to a `buy` that bought nothing (out of stock, not a ware here,
    // more than can be carried, the engine's refusal, not a shop), while one of the
    // run's buys is out. The game's own line is the reason: the run never sells or
    // drops anything to make room.
    public void OnBuyNotMade(string line)
    {
        if (_gathering is not { Kind: QuestItemSourceKind.Buy } g || !_gatherSent || _walkTarget is not null) return;
        Pause($"{g.Label} didn't sell {ItemName(g.ItemId)}: the game said \"{line.Trim()}\"");
    }

    // The game refused the attack the run has just asked for. A good or lawful good monster
    // is an evil act to attack, refused while the character's evil warnings are on
    // (GAME_MECHANICS "How your alignment moves during play"). With the player's agreement
    // at Start (the preview named the act; user, 2026-12-03) the run switches them off and
    // asks for the same fight again; the refusal is what shows they were on, so the run
    // switches them back on when it ends (RestoreWarnings). Without it, or refused again,
    // or for a reason no setting changes, it pauses with the game's own line.
    public void OnAttackRefused(string line)
    {
        if (_state != QuestRunState.Running || !_fightEngaged || _fighting.Length == 0) return;
        if (_p.Now() - _fightStarted > QuietFightWindow) return;
        string name = _fighting;
        bool warnings = line.Contains("evil warnings", StringComparison.OrdinalIgnoreCase);
        if (!warnings || !_evilAgreed || _warningsOffByRun || _fightStep is not { } step)
        {
            string why = warnings && !_warningsOffByRun
                ? " — attacking it is an evil act; send `set warning off` yourself if you mean to, then Resume"
                : string.Empty;
            Pause($"the game refused the attack on {name}: \"{line.Trim()}\"{why}");
            return;
        }
        _warningsOffByRun = true;
        _action = $"switching evil warnings off to fight {name}";
        _p.Log?.Info(LogCategory, $"The game refused the attack on {name} for evil warnings; the player agreed to the evil act at Start: "
            + "switching them off (`set warning off`) until the run ends.");
        Publish();
        // Armed before the send, since the game's answer can land at once; the attack goes
        // out again a settle later.
        Arm(SettleWindow, () =>
        {
            _fightStarted = _p.Now();
            _quietSince = null;
            _action = $"fighting {name}";
            Publish();
            Arm(PollInterval, () => WatchFight(step));
            _p.Engage(name);
        });
        _p.Send("set warning off");
    }

    // The run has ended: evil warnings it switched off go back on. Not in the game to hear
    // it, the program log says so and the player switches them back.
    private void RestoreWarnings()
    {
        if (!_warningsOffByRun) return;
        _warningsOffByRun = false;
        if (_p.CurrentRoom() is null)
        {
            _p.Log?.Warn(LogCategory, "This run switched evil warnings off and the game isn't there to switch them back on: send `set warning on` yourself.");
            return;
        }
        _p.Log?.Info(LogCategory, "Switching evil warnings back on (`set warning on`): the run had switched them off.");
        _p.Send("set warning on");
    }

    public void OnPlayerDied()
    {
        if (!Active) return;
        // A hunt is the run's own fight away from the quest: say where it stood, and leave the
        // run to be taken up again rather than end it.
        if (_hunt is { } hunt)
        {
            Pause(string.Create(CultureInfo.InvariantCulture,
                $"the character died hunting {Droppers(hunt)} for {ItemName(hunt.KeyItemId)} ({_huntKills} kill(s) of at most {_huntMaxKills}): "
                + $"once back on your feet, Resume to read the flag and hunt again, or bring the key yourself"));
            return;
        }
        StopRun("the character died");
    }

    public void OnDisconnected()
    {
        if (Active) NeedRevalidation("disconnected — reconnect, revalidate, then Resume");
    }

    // A profile load, realm or game-data change. The same character loaded again (a
    // reconnect does that) is no change; the flag authority's reset holds the run then.
    public void OnIdentityChanged()
    {
        if (Active && _p.Identity() != _identity) StopRun("the character or realm changed");
    }

    // ----- Choosing the step -------------------------------------------------------------

    private (QuestRunTarget? Target, QuestRunPlan? Plan, string? Cannot) Prepare(int flag, int step)
    {
        if (_p.QuestFor(flag, step) is not { } target)
            return (null, null, string.Create(CultureInfo.InvariantCulture, $"no quest for flag {flag} step {step} in this game data"));
        if (_p.CannotRead() is { } cannot)
            return (target, null, _p.Identity() is null || _p.CurrentRoom() is null
                ? "not in the game: connect and enter the realm first"
                : $"a run reads the quest's flag at every step, and it can't be read: {cannot}");
        if (_p.Ineligible(target.Quest) is { } why)
            return (target, null, $"this character can't take it: {why}");
        QuestRunPlan plan = QuestRunPlanner.Build(_p.GameData, target.Quest, target.Name, target.CompleteValue, _p.MonsterRooms,
            target.ClassId, target.RaceId, _p.EvilPoints());
        return plan.Unsupported is { } unsupported ? (target, plan, unsupported) : (target, plan, null);
    }

    private void ReadThenAdvance() => _ = ReadThenAdvanceAsync();

    private async Task ReadThenAdvanceAsync()
    {
        if (_plan is null) return;
        _phase = QuestRunPhase.Planning;
        _action = $"reading flag {_plan.Flag}";
        Publish();
        int tick = _tick;
        QuestFlagReading reading = await ReadAsync(_plan.Flag).ConfigureAwait(true);
        if (tick != _tick) return;
        Advance(reading);
    }

    // A fresh reading in hand: done, the next step, or a pause saying why not.
    private void Advance(QuestFlagReading reading)
    {
        if (_plan is not { } plan || !EpochHolds()) return;
        if (!reading.IsKnown)
        {
            Pause(NoReading(plan.Flag));
            return;
        }
        if (_stage is int prior && reading.Stage < prior)
        {
            Fail(WentDown(prior, reading.Stage));
            return;
        }
        Confirmed(reading);
        // The alignment reads differently from when the plan was laid out: which lines
        // are this character's is read again.
        (double Lo, double Hi)? evil = _p.EvilPoints();
        if (!Nullable.Equals(evil, _planEvil) && Prepare(plan.Flag, plan.Step) is { Plan: { } again, Cannot: null })
        {
            _p.Log?.Info(LogCategory, "The character's alignment reads differently now: the quest's lines are read again for it.");
            _plan = plan = again;
        }
        _planEvil = evil;
        DiscloseOnce(plan, reading.Stage);

        if (reading.Stage >= plan.CompleteValue)
        {
            Complete();
            return;
        }

        int floor = plan.FirstValue;
        if (reading.Stage < floor)
        {
            Pause(string.Create(CultureInfo.InvariantCulture,
                $"flag {plan.Flag} is at {reading.Stage}: finish the tier before this one (it opens at {floor})"));
            return;
        }

        QuestRunNext next = QuestRunPlanner.Next(plan, reading.Stage, _p.CarriedCount);
        if (next.Step is not { } step)
        {
            Pause(next.Problem ?? "no step to run");
            return;
        }
        if (step.Choices is { } ways)
        {
            if (Way(step, ways) is not { } way)
            {
                Pause(string.Create(CultureInfo.InvariantCulture,
                    $"the step to {step.SetsValue} can be done {ways.Count} ways that hand over different things, and which is yours to say: "
                    + $"{step.Text}. Stop, press the quest's Auto-run… again, pick one there and Start"));
                return;
            }
            _p.Log?.Info(LogCategory, string.Create(CultureInfo.InvariantCulture,
                $"The step to {step.SetsValue} can be done {ways.Count} ways: taking {way.Text}."));
            step = way;
        }
        int tries = _stepTries.GetValueOrDefault(step.SetsValue);
        if (tries >= MaxStepTries)
        {
            Pause(step.Kind == QuestRunStepKind.Kill
                ? string.Create(CultureInfo.InvariantCulture,
                    $"the fight with {MonsterNames(step)} was left {tries} time(s) without the kill counting (fled, driven off, or no credit); flag {plan.Flag} stayed at {reading.Stage}")
                : string.Create(CultureInfo.InvariantCulture,
                    $"{step.Text} was tried {tries} time(s) and flag {plan.Flag} stayed at {reading.Stage}: refused, or its conditions aren't met"));
            return;
        }

        _state = QuestRunState.Running;
        Begin(step);
    }

    // The way a step with several is done. One that hands over different things is the
    // player's pick (null while there is none); ways that come to the same are the run's:
    // the nearest there is a way to.
    private QuestRunStep? Way(QuestRunStep step, IReadOnlyList<QuestRunStep> ways)
    {
        if (step.PlayersChoice)
        {
            if (_choices.TryGetValue(step.SetsValue, out string? picked)
                && ways.FirstOrDefault(w => w.ChoiceKey == picked) is { } chosen)
                return chosen;
            IReadOnlyList<QuestRunStep> open = WaysWithAWay(ways, _p.CurrentRoom(), Terms);
            return open.Count == 1 ? open[0] : null;
        }
        RoomKey? here = _p.CurrentRoom();
        return ways
            .Select(w => (Way: w, Steps: here is RoomKey h
                ? w.Rooms.Select(r => r == h ? 0 : StepsTo(h, r)).Where(n => n is not null).Min() : null))
            .OrderBy(w => w.Steps ?? int.MaxValue)
            .First().Way;
    }

    // The ways of a step this character has some way to. A way with none is not theirs
    // to pick: Blood Champ's chalice goes to the bishop or to the greasy thief, and the
    // door of the bishop's chapel is shut to a character evil enough for the thief to
    // take it. All of them when none has a way, so the pause is about a walk.
    private IReadOnlyList<QuestRunStep> WaysWithAWay(IReadOnlyList<QuestRunStep> ways, RoomKey? from, QuestRunWalkTerms terms)
    {
        if (from is not RoomKey here) return ways;
        List<QuestRunStep> open = ways.Where(w => w.Rooms.Count == 0 || w.Rooms.Any(r => HasAWay(here, r, terms))).ToList();
        return open.Count > 0 ? open : ways;
    }

    // Whether a run can come to a room at all: by its walk as things stand or a sys
    // goto, or once a teleport is allowed it or what opens a gate on the way is
    // fetched. Not past an exit nothing a run does opens (one shut to the character's
    // alignment, class or level).
    private bool HasAWay(RoomKey from, RoomKey to, QuestRunWalkTerms terms) =>
        from == to || _p.Distance(from, to, terms) is not null || _p.SysGotoWay(from, to) is not null
        || _p.TeleportsNeeded(from, to, terms).Count > 0 || _p.RouteGates(from, to, terms).Count > 0;

    private void Begin(QuestRunStep step)
    {
        _step = step;
        _stepFrom = _stage;
        if (_plan is { } plan) _p.ExpectResponse(plan.Flag, step.SetsValue);
        _stepSummoned = false;
        if (step.NeedsOneOf is { } sets && sets.Any(set => set.All(i => _p.CarriedCount(i) > 0)))
        {
            TravelTo(step.Rooms, () => Act(step), to => $"{to} for \"{Doing(step)}\"");
            return;
        }
        foreach (int item in step.NeedsItems)
        {
            if (_p.CarriedCount(item) >= step.Need(item)) continue;
            Gather(item, step.Need(item), 0);
            return;
        }
        // Everything the step needs is held: the walk to it is no fetch.
        _phase = QuestRunPhase.Traveling;
        TravelTo(step.Rooms, () => Act(step), to => $"{to} for \"{Doing(step)}\"");
    }

    // ----- Gathering -----------------------------------------------------------------------

    // A trade that takes another item is followed this deep (a fetch for a fetch).
    private const int MaxFetchDepth = 3;

    // Gets one more copy of an item of which count are wanted in all. Whatever happens
    // next ends in Begin, which looks again at what the step still needs. forWhat says
    // what wants the item when that isn't the step itself: a trade, a gate on a walk.
    private void Gather(int item, int count, int depth, string? forWhat = null)
    {
        _phase = QuestRunPhase.Gathering;
        string name = ItemName(item);
        int tries = _gatherTries.GetValueOrDefault(item);
        if (tries >= MaxGatherTries)
        {
            Pause(_gatherByKill.Contains(item)
                ? string.Create(CultureInfo.InvariantCulture,
                    $"{tries} fight(s) for {name} ended without it in the pack (not credited with the kill, or the death's line didn't run for this character)")
                : string.Create(CultureInfo.InvariantCulture, $"couldn't get {name} after {tries} tries"));
            return;
        }

        if (ChooseSource(item, count, out string? refused) is not { } source)
        {
            Pause(refused ?? $"{NoSource} for {name}");
            return;
        }

        // A trade: what it takes is fetched first, one thing at a time, then Begin comes
        // back to the trade.
        foreach ((int taken, int wanted) in source.Takes)
        {
            if (_p.CarriedCount(taken) >= wanted) continue;
            string price = string.Create(CultureInfo.InvariantCulture, $"{wanted} {ItemName(taken)}");
            if (depth >= MaxFetchDepth)
            {
                Pause($"{name} comes from {source.Label} for {price}, which is a trade too many deep for a run: bring {name} yourself and Resume");
                return;
            }
            _p.Log?.Info(LogCategory, $"{name} comes from {source.Label} for {price}: getting that first.");
            Gather(taken, wanted, depth + 1, $"{name} (`{source.Command}`)");
            return;
        }

        if (source.Kind == QuestItemSourceKind.Drop)
        {
            if (_p.CurrentRoom() is not RoomKey here)
            {
                Pause("the current room isn't known");
                return;
            }
            if (source.Hunt!.Lairs.Count == 0 && FarmLoopFor(source.Hunt, here, Terms) is null)
            {
                // Nowhere its droppers are can be walked to yet: the walk to where they
                // are opens the way (a teleport to allow, a gate's item to fetch), and
                // Begin plans the hunt again from there.
                _p.Log?.Info(LogCategory, $"{Droppers(source.Hunt)} can't be walked to from {here} as things stand: finding a way to {source.Room} first.");
                TravelTo(source.Hunt.Beyond, () => { if (_step is { } again) Begin(again); },
                    to => $"{to} to hunt {Droppers(source.Hunt)} for {name}");
                return;
            }
            StartHunt(source.Hunt with { Count = count }, here, forWhat ?? (_step is { } step ? $"\"{Doing(step)}\"" : name),
                () => { if (_step is { } again) Begin(again); });
            return;
        }

        if (source.Kind == QuestItemSourceKind.Buy)
        {
            if (BuyRefusal(source) is { } why)
            {
                Pause(why);
                return;
            }
            Reserve(source.PriceCopper ?? 0);
        }

        _gathering = source;
        _gatherBaseline = _p.CarriedCount(item);
        _gatherSent = false;
        if (source.Kind == QuestItemSourceKind.Kill)
        {
            _gatherByKill.Add(item);
            _p.Log?.Info(LogCategory, $"Getting {name} by killing {source.Label} ({source.Room}).");
        }
        else _p.Log?.Info(LogCategory, $"Getting {name} from {source.Label} ({source.Room}): `{source.Command}`.");
        TravelTo(new[] { source.Room }, DoGather, _ => $"{source.Label} ({source.Room}) for {name}");
    }

    // Where the next copy of an item comes from, surest first: the quest's own hand-over;
    // a shop the plan disclosed; a monster whose death runs a line of the quest that hands
    // it over; a monster that always drops it, where it stands; a hand-over elsewhere in
    // the game data that asks nothing; a trade (the quest's own or the game data's) the
    // plan disclosed, whose price is fetched first; and last a hunt of monsters that drop
    // it at a chance. A kill of the quest's own is used only when its line runs at the
    // flag's value now and nothing carried stops it before the item (KillRefusal).
    private QuestItemSource? ChooseSource(int item, int count, out string? refused)
    {
        refused = null;
        IReadOnlyList<QuestItemSource> gives = _plan!.QuestGives.TryGetValue(item, out IReadOnlyList<QuestItemSource>? listed)
            ? listed : Array.Empty<QuestItemSource>();
        RoomKey? here = _p.CurrentRoom();

        // The nearest one there is a way to. With a way to none, the first listed: the walk
        // to it then pauses with the walker's reason, because a source that exists is not
        // "no trusted source".
        QuestItemSource Nearest(List<QuestItemSource> of) => of
            .Select(c => (Source: c, Steps: here is RoomKey h ? (c.Room == h ? 0 : StepsTo(h, c.Room)) : null))
            .Where(c => c.Steps is not null)
            .OrderBy(c => c.Steps)
            .Select(c => c.Source)
            .FirstOrDefault() ?? of[0];
        bool Free(QuestItemSource give) => !give.Takes.Any();
        bool Disclosed(QuestItemSource trade) => trade.Takes.All(t => _disclosedHandIns.Contains(t.Item));

        List<QuestItemSource> own = gives.Where(g => g.Kind == QuestItemSourceKind.QuestGive).ToList();
        List<QuestItemSource> ready = own.Where(g => Free(g)
            || (Disclosed(g) && g.Takes.All(t => _p.CarriedCount(t.Item) >= t.Count))).ToList();
        if (ready.Count > 0) return Nearest(ready);

        List<QuestItemSource> shops = _p.ShopOffers(item).Where(o =>
            o.Kind == QuestItemSourceKind.Buy && o.PriceCopper is not null && !QuestRunPlanner.IsMirrorCommand(o.Command)).ToList();
        if (shops.Count > 0) return Nearest(shops);

        List<QuestItemSource> kills = gives.Where(g => g.Kind == QuestItemSourceKind.Kill).ToList();
        List<QuestItemSource> open = kills.Where(k => KillRefusal(k, _stage ?? 0, _p.CarriedCount) is null).ToList();
        if (open.Count > 0) return Nearest(open);

        QuestKeyHunt? hunt = here is RoomKey from ? _p.ItemHunt(item, count, from, Terms) : null;
        bool sure = hunt is { Lairs.Count: > 0 } && hunt.Lairs.All(l => l.Placed && l.Droppers >= 1.0);
        // A loop made for farming the item is a ground by itself. With no ground in
        // reach the droppers' rooms stand in for it: the walk there says what is in the
        // way, and the hunt is planned again from where it ends.
        QuestItemSource? Dropped() => hunt is { Lairs.Count: > 0 }
            ? new QuestItemSource(QuestItemSourceKind.Drop, item, hunt.Lairs[0].Room, string.Empty, Droppers(hunt), Hunt: hunt)
            : hunt is not null && here is RoomKey on && FarmLoopFor(hunt, on, Terms) is { } loop
                ? new QuestItemSource(QuestItemSourceKind.Drop, item, loop.Rooms[0], string.Empty, FarmDroppers(loop), Hunt: hunt)
            : hunt is { Beyond.Count: > 0 } && here is RoomKey stood && !hunt.Beyond.Contains(stood)
                ? new QuestItemSource(QuestItemSourceKind.Drop, item, hunt.Beyond[0], string.Empty, Droppers(hunt), Hunt: hunt)
                : null;
        if (sure) return Dropped();

        List<QuestItemSource> elsewhere = _p.ItemGives(item).ToList();
        List<QuestItemSource> free = elsewhere.Where(Free).ToList();
        if (free.Count > 0) return Nearest(free);

        List<QuestItemSource> trades = own.Concat(elsewhere).Where(g => !Free(g) && Disclosed(g)).ToList();
        if (trades.Count > 0) return Nearest(trades);

        if (Dropped() is { } dropped) return dropped;

        refused = kills.Count > 0 ? KillRefusal(kills[0], _stage ?? 0, _p.CarriedCount)
            : hunt is not null
                ? $"no way as things stand to where {Droppers(hunt)} can be hunted for {ItemName(item)}: bring it yourself, then Resume"
                : own.Concat(elsewhere).Any(g => !Free(g))
                    ? $"{ItemName(item)} comes only by a trade the plan shown at Start didn't list: Stop, look at the quest's Auto-run… again and Start"
                    : $"{NoSource} for {ItemName(item)} ({NoSourceWhy(item, _plan?.Flag ?? 0)})";
        return null;
    }

    // Why nothing a run does gets an item: the step of another quest that hands it over,
    // when there is one, since that says what to do about it.
    private string NoSourceWhy(int item, int flag) => _p.QuestStepGiving(item, flag) is { } step
        ? $"only {step}, hands it over: do that first"
        : "no line of the quest, shop, hand-over or monster's drop in the game data supplies it";

    // The same of a gate's items, in the words of the walk's own line.
    private string Unsupplied(IReadOnlyList<int> gate, int flag) =>
        gate.Select(i => _p.QuestStepGiving(i, flag)).FirstOrDefault(step => step is not null) is { } giving
            ? $"which only {giving}, hands over"
            : "which nothing a run can do supplies";

    private const string NoSource = "no trusted source";
    private const string MayNotUse = "which automatic walks may not use";

    // A preview's line that offers a teleport for the player to allow. It stops nothing
    // on paper: the walks after it are laid out with the teleport taken as allowed.
    private static bool IsTeleportOffer(string line) =>
        line.StartsWith("the way to ", StringComparison.Ordinal) && line.Contains(MayNotUse, StringComparison.Ordinal);

    // Why killing a kill source's monster wouldn't hand its item over to a character at
    // stage carrying what carried counts, or null when it would. The run never drops or
    // puts away anything to clear a failitem: that is the player's call.
    private string? KillRefusal(QuestItemSource kill, int stage, Func<int, int> carried)
    {
        QuestKillTerms terms = kill.Kill!;
        string item = ItemName(kill.ItemId);
        if (!terms.OpenAt(stage))
        {
            string when = terms.FromStage == terms.ToStage ? $"at {terms.FromStage}"
                : terms.ToStage == int.MaxValue ? $"at {terms.FromStage} or more"
                : $"at {terms.FromStage} to {terms.ToStage}";
            return string.Create(CultureInfo.InvariantCulture,
                $"{kill.Label}'s death hands over {item} only while flag {terms.Flag} is {when} (it is {stage})");
        }
        return terms.StoppedBy(kill.ItemId, carried) is not int blocker ? null
            : blocker == kill.ItemId
                ? $"{kill.Label}'s death hands over {item} only to a character carrying none (its line stops there): another can't be had that way"
                : $"{kill.Label}'s death hands over {item} only to a character not carrying {ItemName(blocker)} (its line stops there), and a run never drops anything";
    }

    // Why a buy may not go ahead: it must be one Start disclosed, at no more than the
    // disclosed price, inside the disclosed total, and within the coin the client may spend.
    private string? BuyRefusal(QuestItemSource source)
    {
        string name = ItemName(source.ItemId);
        long price = source.PriceCopper ?? 0;
        if (source.PriceCopper is null)
            return $"{source.Label} has no known price for {name}";
        if (!_disclosedBuys.TryGetValue(source.ItemId, out long disclosed) || price > disclosed)
            return string.Create(CultureInfo.InvariantCulture,
                $"buying {name} at {source.Label} for {price} copper wasn't in the plan shown at Start");
        if (_spent + price > _disclosedSpend)
            return string.Create(CultureInfo.InvariantCulture,
                $"buying {name} would spend more than the {_disclosedSpend} copper the plan disclosed");
        long spendable = _p.SpendableCopper();
        return price > spendable
            ? string.Create(CultureInfo.InvariantCulture, $"not enough money for {name}: {price} copper needed, {spendable} spendable")
            : null;
    }

    private void DoGather()
    {
        if (_gathering is { Kind: QuestItemSourceKind.Kill } kill)
        {
            GatherByKill(kill);
            return;
        }
        WhenIdle(() =>
        {
            if (_gathering is not { } g || FetchIsOver()) return;
            // The NPC who hands it over has to be in the room to be asked: one that isn't
            // is waited for, and named, rather than asked twice into an empty room.
            if (g.Npc is int npc && _p.MonsterHere(npc) is null)
            {
                QuestRunStep ask = new(_stage ?? 0, QuestRunStepKind.Ask, g.Command, g.Command, new[] { g.Room },
                    new[] { npc }, Array.Empty<int>(), Array.Empty<int>(), new[] { g.ItemId });
                WhenPresent(ask, _ => DoGather(), _p.Now(),
                    () => Pause($"{g.Label} isn't here to hand over {ItemName(g.ItemId)} (not spawned yet, or killed) — {ComeBackIn}"));
                return;
            }
            if (g.Kind == QuestItemSourceKind.Buy)
            {
                // Priced again where it is bought: the walk may have taken coin, or the price moved.
                QuestItemSource? here = _p.ShopOffers(g.ItemId).FirstOrDefault(o => o.Room == g.Room);
                string? why = here is null ? $"{g.Label} no longer stocks {ItemName(g.ItemId)}" : BuyRefusal(here);
                if (why is not null || here is null)
                {
                    Pause(why ?? "no shop");
                    return;
                }
                _gathering = g = here;
            }
            _gatherBaseline = _p.CarriedCount(g.ItemId);
            _gatherTries[g.ItemId] = _gatherTries.GetValueOrDefault(g.ItemId) + 1;
            _action = g.Kind == QuestItemSourceKind.Buy ? $"buying 1 {ItemName(g.ItemId)}" : $"asking for {ItemName(g.ItemId)}";
            Publish();
            // Armed before the send: the reply can land at once, and its own work
            // must not be cut short by this timer's tick.
            Arm(ItemWindow, () =>
            {
                if (_gathering is not { } still) return;
                int baseline = _gatherBaseline;
                _p.Log?.Info(LogCategory, $"{ItemName(still.ItemId)} didn't arrive from {still.Label} — reading the pack before trying again.");
                _gathering = null;
                ReleaseReserve();
                // The item may have landed unannounced: a fresh pack, then the step
                // again. A buy that did land is spent all the same.
                FreshInventoryThen(() =>
                {
                    if (still.Kind == QuestItemSourceKind.Buy && _p.CarriedCount(still.ItemId) > baseline)
                        _spent += still.PriceCopper ?? 0;
                    if (_step is { } step) Begin(step);
                }, "no fresh inventory after a fetch that didn't answer");
            });
            _gatherSent = true;
            _p.Send(g.Command);
        });
    }

    // A kill that hands the item over: the same fight a kill step has, ended by a fresh
    // pack rather than a flag read, since the item is all the death changes. The pack and
    // the flag are looked at again first, here and each time the run comes back to this:
    // the combat engine kills the monster as the character walks into its room, and the
    // walk there is over for the run only once that fight is.
    private void GatherByKill(QuestItemSource kill)
    {
        if (FetchIsOver()) return;
        QuestRunStep fight = KillFight(kill);
        if (!_p.AutoCombatOn())
        {
            Pause($"Auto-combat is off: turn it on and Resume, or kill {kill.Label} yourself for {ItemName(kill.ItemId)}");
            return;
        }
        if (KillRefusal(kill, _stage ?? 0, _p.CarriedCount) is { } why)
        {
            Pause(why);
            return;
        }
        // The count to beat stays the one taken as the fetch began (Gather).
        if (Here(fight) is { } name)
        {
            FightOrWatch(fight, name);
            return;
        }
        // Not in the room's list, and the character busy: a fight in this room, as likely
        // as not with the very monster. Nothing is decided until it is over, and then the
        // run looks again from the top.
        if (_p.SurvivalBusy() is not null)
        {
            WhenIdle(() =>
            {
                if (ReferenceEquals(_gathering, kill)) GatherByKill(kill);
            }, _p.Now());
            return;
        }
        // Not here, and nothing going on: gone to the combat engine on the way in,
        // perhaps. A fresh pack says whether its item came, before the run brings the
        // monster, waits for it or calls it missing.
        FreshInventoryThen(() =>
        {
            if (!ReferenceEquals(_gathering, kill) || FetchIsOver()) return;
            // It stands nowhere until its words bring it: they are sent once a visit.
            if (kill.Summon is { Length: > 0 } words && !_stepSummoned && Here(fight) is null)
            {
                _stepSummoned = true;
                _p.Log?.Info(LogCategory, $"{kill.Label} isn't here: sending `{words}`, which brings it.");
                _p.Send(words);
            }
            WhenPresent(fight, n => FightOrWatch(fight, n), _p.Now(),
                () => FreshInventoryThen(() =>
                {
                    if (!ReferenceEquals(_gathering, kill) || FetchIsOver()) return;
                    Pause($"{kill.Label} isn't here (not spawned yet, or killed by someone else) — "
                        + (kill.Summon is null ? ComeBackIn : $"`{kill.Summon}` didn't bring it: see what the game answers, then Resume"));
                }, $"no fresh inventory to see whether {ItemName(kill.ItemId)} came"));
        }, $"no fresh inventory to see whether {ItemName(kill.ItemId)} came");
    }

    // The fight a kill source asks for, in the shape the kill step's fight code reads.
    private QuestRunStep KillFight(QuestItemSource kill) =>
        new(_stage ?? 0, QuestRunStepKind.Kill, $"kill {kill.Label} for {ItemName(kill.ItemId)} ({kill.Room})", null,
            new[] { kill.Room }, kill.Kill!.Monsters, Array.Empty<int>(), Array.Empty<int>(),
            kill.Kill.Hands(_p.CarriedCount)) { Summon = kill.Summon };

    // The fight for an item is over: a fresh pack says whether it came; either way the
    // step starts again from what is held, and Gather counts the fight as a try.
    private void AfterKillForItem()
    {
        if (_gathering is not { Kind: QuestItemSourceKind.Kill } g) return;
        FreshInventoryThen(() =>
        {
            _gathering = null;
            bool came = _p.CarriedCount(g.ItemId) > _gatherBaseline;
            if (came) _gatherTries.Remove(g.ItemId);
            _p.Log?.Info(LogCategory, came
                ? $"Got {ItemName(g.ItemId)} from {g.Label}'s death."
                : $"The fight with {g.Label} is over and {ItemName(g.ItemId)} isn't in the pack.");
            if (_step is { } step) Begin(step);
        }, $"no fresh inventory after the fight for {ItemName(g.ItemId)}");
    }

    // ----- Key hunt ----------------------------------------------------------------------------

    // A door on the way wants a key only monsters drop. The run hunts its droppers with
    // the client's combat engine (Auto-combat on, as for a kill step) by patrolling the
    // hunt's ground: the lairs nearest the door (QuestKeyHuntPlanner). It walks to the
    // nearest lair worth walking into, fights a dropper it finds there, and goes straight
    // on to the next when none stands there: a lair fills as the character walks in, so an
    // empty one has nothing coming for the waiting. A lair it has looked at is left until
    // its own clock says a slot is back (LairReadyAt), and with every lair cooling the run
    // waits where it is for the first of them. The key is picked up wherever the floor
    // shows it (OnFloorSurveyed), and the walk is taken up again once a fresh inventory
    // shows it carried. MaxKeyHuntKills kills or KeyHuntWindow, whichever comes first,
    // ends it with a pause.
    private void StartHunt(QuestKeyHunt hunt, RoomKey here, string purpose, Action resume)
    {
        string key = ItemName(hunt.KeyItemId);
        QuestFarmLoop? loop = FarmLoopFor(hunt, here, Terms);
        if (hunt.Lairs.Count == 0 && loop is null)
        {
            Pause(NoHuntReason(hunt, here, purpose));
            return;
        }
        if (!_p.AutoCombatOn())
        {
            Pause(HuntNeedsCombat(hunt, purpose));
            return;
        }
        _hunt = hunt;
        _huntDue.Clear();
        _huntKills = 0;
        _huntHeld = _p.CarriedCount(hunt.KeyItemId);
        _huntSummoned = false;
        _lastHuntKill = DateTimeOffset.MinValue;
        _huntStarted = _p.Now();
        _huntFor = purpose;
        _afterHunt = resume;
        _farm = loop;
        _farming = false;
        _huntMaxKills = KillBound(hunt, loop);
        _huntWindow = TimeBound(hunt, loop);
        if (!hunt.ForItem) _huntedKeys.Add(hunt.KeyItemId);
        _phase = QuestRunPhase.Gathering;
        string way = loop is null
            ? $"hunting {Droppers(hunt)} for it round {Ground(hunt)} ({Odds(hunt)})"
            : $"farming {FarmDroppers(loop)} for it on the loop '{loop.Name}' ({loop.DropPercent}% a kill)";
        string why = HuntWhy(hunt, purpose);
        _p.Log?.Info(LogCategory, string.Create(CultureInfo.InvariantCulture,
            $"{char.ToUpperInvariant(why[0])}{why[1..]}: {way}, "
            + $"at most {_huntMaxKills} kills or {_huntWindow.TotalMinutes:0} minutes{(hunt.Count > 1 ? " for each" : string.Empty)}."));
        HuntNext();
    }

    // How many times the key hunt's own bounds a hunt may run to: they are for a drop at
    // 20% a kill or better. A lower chance gets as many more kills and as much longer,
    // eight times at most: 60 kills and 80 minutes at 5%.
    private static int HuntScale(int dropPercent) =>
        dropPercent <= 0 || dropPercent >= 20 ? 1 : Math.Min(8, (int)Math.Ceiling(20.0 / dropPercent));

    // The chance a hunt goes by: that of the droppers its ground holds, or its loop meets.
    private static int ChanceOf(QuestKeyHunt hunt, QuestFarmLoop? loop) => loop?.DropPercent ?? hunt.GroundDropPercent;

    private int KillBound(QuestKeyHunt hunt, QuestFarmLoop? loop) => MaxKeyHuntKills * HuntScale(ChanceOf(hunt, loop));

    private TimeSpan TimeBound(QuestKeyHunt hunt, QuestFarmLoop? loop) => KeyHuntWindow * HuntScale(ChanceOf(hunt, loop));

    // The loop to farm a hunt's item on from a room: of the game data's loops for the
    // item, the nearest whose every room a walk can reach as things stand. One that runs
    // past the door its own key opens is no place to farm that key.
    private QuestFarmLoop? FarmLoopFor(QuestKeyHunt hunt, RoomKey from, QuestRunWalkTerms terms)
    {
        QuestFarmLoop? best = null;
        int bestSteps = int.MaxValue;
        foreach (QuestFarmLoop loop in _p.FarmLoops(hunt.KeyItemId))
        {
            IReadOnlyDictionary<RoomKey, int> steps = _p.StepsToEach(from, loop.Rooms, terms);
            if (loop.Rooms.Count == 0 || loop.Rooms.Any(r => r != from && !steps.ContainsKey(r))) continue;
            int nearest = loop.Rooms.Min(r => r == from ? 0 : steps[r]);
            if (nearest < bestSteps) (best, bestSteps) = (loop, nearest);
        }
        return best;
    }

    private static string FarmDroppers(QuestFarmLoop loop) =>
        string.Join(" or ", loop.Droppers.Select(n => n.ToLowerInvariant()).Distinct());

    // "round the 24 lairs nearest the door at 2/176", "on the loop 'Elder Grove Darkwood Ring Loop'".
    private string HuntPlace(QuestKeyHunt hunt) => _farm is { } loop ? $"on the loop '{loop.Name}'" : $"round {Ground(hunt)}";

    // The hunt's ground is a loop made for farming its item: the run walks to the loop,
    // hands the walking to the loop engine, and watches the pack and the hunt's bounds
    // while the combat engine fights what the loop meets. The drop is picked up as on
    // any hunt (OnFloorSurveyed), and the loop is stopped the moment the item is held.
    private void FarmOn(QuestKeyHunt hunt, QuestFarmLoop loop)
    {
        if (_farming)
        {
            WatchFarm(hunt, loop, null);
            return;
        }
        TravelTo(loop.Rooms, () => StartFarm(hunt, loop),
            to => $"{to} to farm {FarmDroppers(loop)} for {ItemName(hunt.KeyItemId)} on the loop '{loop.Name}'");
        if (_hunt is not null && _walkTarget is not null)
        {
            _action = $"farming {FarmDroppers(loop)} for {Wanted(hunt)}: walking to the loop '{loop.Name}'";
            Publish();
        }
    }

    private void StartFarm(QuestKeyHunt hunt, QuestFarmLoop loop)
    {
        if (_hunt is null) return;
        if (_p.StartLoop(loop.Name) is { } refused)
        {
            // The loop won't run from here: the patrol of the droppers' lairs is the
            // hunt's other way, when it has any.
            _farm = null;
            _huntMaxKills = KillBound(hunt, null);
            _huntWindow = TimeBound(hunt, null);
            if (hunt.Lairs.Count == 0)
            {
                Pause($"the loop '{loop.Name}' didn't start ({refused}), and {Droppers(hunt)} has no lair in reach to hunt "
                    + $"{ItemName(hunt.KeyItemId)} in: bring it yourself, then Resume");
                return;
            }
            _p.Log?.Info(LogCategory, $"The loop '{loop.Name}' didn't start ({refused}): hunting round {Ground(hunt)} instead.");
            HuntNext();
            return;
        }
        _farming = true;
        _p.Log?.Info(LogCategory, string.Create(CultureInfo.InvariantCulture,
            $"Farming {FarmDroppers(loop)} for {Wanted(hunt)} on the loop '{loop.Name}': it runs until {(hunt.Count > 1 ? "they are" : "it is")} in the pack."));
        WatchFarm(hunt, loop, null);
    }

    // The farm's loop runs by itself; the run looks in on the pack and on the hunt's
    // bounds. An errand of the client's (a bank or sell trip, a flee) stops the loop and
    // starts it again when it is done. Should the loop be left standing still, with
    // nothing else moving the character or keeping it busy for FarmIdleWindow, the run
    // starts it again itself.
    private void WatchFarm(QuestKeyHunt hunt, QuestFarmLoop loop, DateTimeOffset? idleSince)
    {
        if (_hunt is null || !_farming) return;
        if (_p.CarriedCount(hunt.KeyItemId) >= hunt.Count)
        {
            StopFarm("the farmed item is carried");
            HuntDone();
            return;
        }
        NoteHuntProgress(hunt);
        if (LastKillUnsettled(() => WatchFarm(hunt, loop, idleSince))) return;
        if (HuntStop(hunt) is { } why)
        {
            Pause(why);
            return;
        }
        DateTimeOffset now = _p.Now();
        bool running = string.Equals(_p.LoopRunning(), loop.Name, StringComparison.OrdinalIgnoreCase);
        if (running || _p.MovementBusy() is not null || _p.SurvivalBusy() is not null) idleSince = null;
        else if (idleSince is not { } since) idleSince = now;
        else if (now - since >= FarmIdleWindow)
        {
            _p.Log?.Info(LogCategory, string.Create(CultureInfo.InvariantCulture,
                $"The loop '{loop.Name}' has stood still for {FarmIdleWindow.TotalSeconds:0} s with nothing else under way: starting it again."));
            _farming = false;
            FarmOn(hunt, loop);
            return;
        }
        string action = string.Create(CultureInfo.InvariantCulture,
            $"farming {FarmDroppers(loop)} for {Wanted(hunt)} on the loop '{loop.Name}' ({_huntKills} of at most {_huntMaxKills} kills, "
            + $"{(now - _huntStarted).TotalMinutes:0} of {_huntWindow.TotalMinutes:0} minutes)");
        if (action != _action)
        {
            _action = action;
            Publish();
        }
        Arm(PollInterval, () => WatchFarm(hunt, loop, idleSince));
    }

    // The loop engine's word that its loop is over (stopped or failed). The run's own
    // stop of it is expected. A stop that says the loop is coming back (a bank or sell
    // trip, a flee: the errand restarts it) leaves the farm standing. Any other ends it:
    // the player's Stop, or a failure of the loop's.
    public void OnLoopEnded(string detail, bool willResume)
    {
        if (!_farming || _stoppingFarm || _hunt is not { } hunt) return;
        if (willResume)
        {
            _p.Log?.Debug(LogCategory, $"The farm's loop was stopped for an errand that restarts it ({detail}).");
            return;
        }
        _farming = false;
        Pause($"the loop '{_farm?.Name}' stopped while the run was farming {ItemName(hunt.KeyItemId)} on it ({detail}): "
            + "Resume to farm on, or bring it yourself and Resume");
    }

    // Stops the loop the run started for a farm, while it is still the run's.
    private void StopFarm(string reason)
    {
        if (!_farming) return;
        _farming = false;
        _stoppingFarm = true;
        try { _p.StopLoop($"quest run: {reason}"); }
        finally { _stoppingFarm = false; }
    }

    // "2/2577 for … is past a door that wants black serpent key", "… needs 10 elf-head".
    private string HuntWhy(QuestKeyHunt hunt, string purpose) => hunt.ForItem
        ? string.Create(CultureInfo.InvariantCulture, $"{purpose} needs {Wanted(hunt)}")
        : $"{purpose} is past a door that wants {ItemName(hunt.KeyItemId)}";

    private string Wanted(QuestKeyHunt hunt) => hunt.Count > 1
        ? string.Create(CultureInfo.InvariantCulture, $"{hunt.Count} {ItemName(hunt.KeyItemId)}") : ItemName(hunt.KeyItemId);

    // A copy came since the hunt last looked: the kills and the time allowed are for
    // each copy, so they start again.
    private void NoteHuntProgress(QuestKeyHunt hunt)
    {
        int held = _p.CarriedCount(hunt.KeyItemId);
        if (held <= _huntHeld) return;
        _huntHeld = held;
        _huntKills = 0;
        _huntStarted = _p.Now();
        _p.Log?.Info(LogCategory, string.Create(CultureInfo.InvariantCulture,
            $"{held} of {hunt.Count} {ItemName(hunt.KeyItemId)} held — hunting on."));
    }

    // On to the nearest lair of the ground that is worth walking into now; with none, a
    // wait for the first that will be.
    private void HuntNext()
    {
        if (_hunt is not { } hunt) return;
        if (_p.CarriedCount(hunt.KeyItemId) >= hunt.Count)
        {
            HuntDone();
            return;
        }
        NoteHuntProgress(hunt);
        if (LastKillUnsettled(HuntNext)) return;
        if (HuntStop(hunt) is { } why)
        {
            Pause(why);
            return;
        }
        if (_farm is { } loop)
        {
            FarmOn(hunt, loop);
            return;
        }
        if (_p.CurrentRoom() is not RoomKey here)
        {
            Pause("the current room isn't known");
            return;
        }

        DateTimeOffset now = _p.Now();
        List<QuestHuntLair> due = hunt.Lairs.Where(l => !_huntDue.TryGetValue(l.Room, out DateTimeOffset at) || at <= now).ToList();
        if (due.Count == 0)
        {
            // A monster that stands in a room of its own comes back on its own long timer,
            // and only as someone walks in: nothing comes of waiting about for it.
            if (hunt.Lairs.All(l => l.Placed))
            {
                Pause($"{Droppers(hunt)} isn't at {string.Join(" or ", hunt.Lairs.Select(l => l.Room.ToString()))} "
                    + $"(not there yet, or killed by someone else) — {ComeBackIn}");
                return;
            }
            QuestHuntLair soonest = hunt.Lairs.MinBy(l => _huntDue[l.Room])!;
            // Never past the hunt's own end: the wait's tick is what finds the time spent.
            TimeSpan left = _huntStarted + _huntWindow - now;
            TimeSpan wait = _huntDue[soonest.Room] - now;
            if (wait > left) wait = left;
            if (wait < PollInterval) wait = PollInterval;
            _action = string.Create(CultureInfo.InvariantCulture,
                $"waiting for a lair to fill again ({soonest.Room} in {Math.Ceiling(wait.TotalSeconds):0} s; "
                + $"{_huntKills} of at most {_huntMaxKills} kills)");
            _p.Log?.Info(LogCategory, string.Create(CultureInfo.InvariantCulture,
                $"Every lair of the ground has been looked at; waiting {wait.TotalSeconds:0} s for the first back, {soonest.Room}."));
            Publish();
            Arm(wait, HuntNext);
            return;
        }

        // The nearest by the walk's own steps; the planner's order (nearest the door)
        // settles a tie and stands in for a lair there is no way to from here.
        IReadOnlyDictionary<RoomKey, int> steps = _p.StepsToEach(here, due.Select(l => l.Room).ToList(), Terms);
        QuestHuntLair next = due
            .Select((lair, order) => (Lair: lair, Order: order,
                Steps: lair.Room == here ? 0 : steps.TryGetValue(lair.Room, out int n) ? n : int.MaxValue))
            .OrderBy(l => l.Steps)
            .ThenBy(l => l.Order)
            .First().Lair;
        _huntSummoned = false;
        TravelTo(new[] { next.Room }, HuntHere, to => $"{to} to hunt {Droppers(hunt)} for {ItemName(hunt.KeyItemId)}");
        // Still on its way there: say what the walk is for and how the hunt stands.
        if (_hunt is not null && _walkTarget == next.Room)
        {
            _action = string.Create(CultureInfo.InvariantCulture,
                $"hunting {Droppers(hunt)} for {ItemName(hunt.KeyItemId)}: walking to the lair at {next.Room} "
                + $"({hunt.Lairs.Count - due.Count} of {hunt.Lairs.Count} lairs looked at and filling again; {_huntKills} of at most {_huntMaxKills} kills)");
            Publish();
        }
    }

    // In a lair: a dropper here is fought; with none after a look round, on to the next.
    private void HuntHere()
    {
        if (_hunt is not { } hunt) return;
        if (_p.CarriedCount(hunt.KeyItemId) >= hunt.Count)
        {
            HuntDone();
            return;
        }
        NoteHuntProgress(hunt);
        if (LastKillUnsettled(HuntHere)) return;
        if (HuntStop(hunt) is { } why)
        {
            Pause(why);
            return;
        }
        QuestRunStep fight = HuntFight(hunt);
        _phase = QuestRunPhase.Gathering;
        _action = string.Create(CultureInfo.InvariantCulture,
            $"hunting {Droppers(hunt)} for {ItemName(hunt.KeyItemId)} at {_p.CurrentRoom()} ({_huntKills} of at most {_huntMaxKills} kills)");
        Publish();
        if (Here(fight) is { } name)
        {
            FightOrWatch(fight, name);
            return;
        }
        DateTimeOffset since = _p.Now();
        // A dropper that a room's command brings: its words, once a visit, and a longer
        // look for it to show.
        if (!_huntSummoned && _p.CurrentRoom() is RoomKey at
            && hunt.Lairs.FirstOrDefault(l => l.Room == at) is { Summon: { Length: > 0 } words })
        {
            _huntSummoned = true;
            _p.Log?.Info(LogCategory, $"{Droppers(hunt)} isn't at {at}: sending `{words}`, which brings it.");
            since += ItemWindow;
            Arm(LookEvery, () => HuntLook(fight, since));
            _p.Send(words);
            return;
        }
        Arm(LookEvery, () => HuntLook(fight, since));
    }

    // The look round a lair: over once LairGlanceWindow has passed with nothing keeping
    // the character busy. What else stands here is the combat engine's to fight first,
    // and a dropper that shows meanwhile is the hunt's.
    private void HuntLook(QuestRunStep fight, DateTimeOffset since)
    {
        if (_hunt is null) return;
        if (Here(fight) is { } name)
        {
            FightOrWatch(fight, name);
            return;
        }
        TimeSpan stood = _p.Now() - since;
        if (_p.SurvivalBusy() is not { } busy)
        {
            if (stood >= LairGlanceWindow) HuntLeave();
            else Arm(LookEvery, () => HuntLook(fight, since));
            return;
        }
        if (stood > SurvivalWindow)
        {
            Pause($"still busy ({busy}) after {SurvivalWindow.TotalMinutes:0} minutes");
            return;
        }
        Arm(LookEvery, () => HuntLook(fight, since));
    }

    private TimeSpan LookEvery => LairGlanceWindow < PollInterval ? LairGlanceWindow : PollInterval;

    // Nothing to hunt in this lair now: it is left until a slot of it can be back, and
    // the hunt goes on. The server's own word for the lair stood in is taken when the
    // client has it; a slot the room's clock hasn't started on is given LairRevisitWindow.
    private void HuntLeave()
    {
        if (_hunt is not { } hunt) return;
        if (_p.CurrentRoom() is RoomKey here)
        {
            DateTimeOffset now = _p.Now();
            DateTimeOffset back = _p.LairReadyAt(here) is { } ready && ready > now ? ready : now + LairRevisitWindow;
            if (back < now + MinLairRevisit) back = now + MinLairRevisit;
            _huntDue[here] = back;
            _p.Log?.Info(LogCategory, string.Create(CultureInfo.InvariantCulture,
                $"No {Droppers(hunt)} in the lair at {here}: left for {(back - now).TotalSeconds:0} s "
                + $"({_huntDue.Count(d => d.Value > now)} of {hunt.Lairs.Count} lairs filling again; {_huntKills} of at most {_huntMaxKills} kills)."));
        }
        HuntNext();
    }

    // The fight a hunt asks for, in the shape the kill step's fight code reads: any of the
    // key's droppers standing here.
    private QuestRunStep HuntFight(QuestKeyHunt hunt) =>
        new(_stage ?? 0, QuestRunStepKind.Kill,
            $"kill {Droppers(hunt)} for {ItemName(hunt.KeyItemId)} ({_p.CurrentRoom()})", null,
            _p.CurrentRoom() is RoomKey here ? new[] { here } : Array.Empty<RoomKey>(),
            hunt.Droppers.Select(d => d.MonsterId).Distinct().ToArray(),
            Array.Empty<int>(), Array.Empty<int>(), new[] { hunt.KeyItemId });

    // A dropper the hunt was fighting is gone (its death, counted by OnMonsterKilled, or
    // it left or fell to someone else): look at the floor, pick the key up if it lies
    // there, then trust only a fresh inventory.
    private void AfterHuntFight()
    {
        if (_hunt is null) return;
        _action = "looking for a drop";
        Publish();
        // Armed before the send: the room's survey can land at once, and it is the survey
        // that picks the key up (OnFloorSurveyed).
        Arm(SettleWindow, () =>
        {
            if (_hunt is not { } still) return;
            string key = ItemName(still.KeyItemId);
            FreshInventoryThen(() =>
            {
                if (_hunt is not { } now) return;
                if (_p.CarriedCount(now.KeyItemId) >= now.Count)
                {
                    HuntFinish();
                    return;
                }
                if (_p.CarriedCount(now.KeyItemId) <= _huntHeld)
                    _p.Log?.Info(LogCategory, string.Create(CultureInfo.InvariantCulture,
                        $"No {key} after the fight at {_p.CurrentRoom()} ({_huntKills} of at most {_huntMaxKills} kills)."));
                // Another dropper of the same lair may be standing here still.
                HuntHere();
            }, $"no fresh inventory after the hunt's fight for {key}");
        });
        _p.Send("look");
    }

    // A dropper is listed here and nothing is fighting it. Watched only, or come since the
    // one pointed at died, it is pointed at once; pointed at already, the combat engine
    // won't have it (its own rules for this monster or this room), and the lair is left
    // rather than stood in.
    private void HuntQuiet(QuestRunStep fight)
    {
        if (_hunt is null) return;
        // Another than the one pointed at is one its death brought: that one's turn.
        if (Here(fight) is { } name && (!_fightEngaged || !string.Equals(name, _fighting, StringComparison.OrdinalIgnoreCase)))
        {
            _p.Log?.Info(LogCategory, $"{name} is listed and nothing is fighting it — engaging it.");
            Fight(fight, name, engage: true);
            return;
        }
        _p.Log?.Info(LogCategory, $"{_fighting} is listed but the combat engine isn't fighting it — leaving this lair.");
        HuntLeave();
    }

    // The key shows as carried: a whole `i` makes sure of it before the run walks up to
    // the door.
    private void HuntDone()
    {
        if (_hunt is not { } hunt) return;
        string key = ItemName(hunt.KeyItemId);
        FreshInventoryThen(() =>
        {
            if (_hunt is not { } now) return;
            if (_p.CarriedCount(now.KeyItemId) >= now.Count)
            {
                HuntFinish();
                return;
            }
            _p.Log?.Info(LogCategory, $"{Wanted(now)} isn't in the pack after all — hunting on.");
            HuntNext();
        }, $"no fresh inventory to make sure {key} is carried");
    }

    // A fresh inventory has the key: the walk the hunt was for is taken up again.
    private void HuntFinish()
    {
        if (_hunt is not { } hunt) return;
        Action? resume = _afterHunt;
        // A key can arrive before the hunt fights in a lair: the combat engine kills a
        // dropper met on the walk there.
        string carried = hunt.Count > 1 ? "are carried" : "is carried";
        _p.Log?.Info(LogCategory, _huntKills == 0
            ? $"{Wanted(hunt)} {carried} before the hunt's first kill — on to {_huntFor}."
            : string.Create(CultureInfo.InvariantCulture,
                $"{Wanted(hunt)} {carried} after {_huntKills} kill(s) — on to {_huntFor}."));
        QuestFarmLoop? farmed = _farm;
        _hunt = null;
        _afterHunt = null;
        _farm = null;
        _huntDue.Clear();
        if (farmed is null) resume?.Invoke();
        else LeaveFarm(farmed, () => resume?.Invoke());
    }

    // The farm is over with its item held. An errand that had taken the loop meanwhile (a
    // bank or sell trip) starts it again when it is done, as it found it: the loop is
    // stopped once more before the run walks on, which itself waits the errand out.
    private void LeaveFarm(QuestFarmLoop loop, Action then)
    {
        if (string.Equals(_p.LoopRunning(), loop.Name, StringComparison.OrdinalIgnoreCase))
            _p.StopLoop("quest run: the farmed item is carried");
        if (_p.MovementBusy() is null)
        {
            then();
            return;
        }
        WaitForMovement(_p.Now(), () => LeaveFarm(loop, then));
    }

    // The last kill the bound allows has just been made: its drop is still to be looked
    // for and picked up (the client's own look after the kill, then OnFloorSurveyed), and a
    // key lying at the character's feet is not "no key". True while the hunt waits for that.
    private bool LastKillUnsettled(Action again)
    {
        TimeSpan since = _p.Now() - _lastHuntKill;
        if (_huntKills < _huntMaxKills || since >= ItemWindow) return false;
        Arm(ItemWindow - since, again);
        return true;
    }

    // Why the hunt stops here (its kills or its time spent, or Auto-combat switched off
    // under it), with what to do next; null while it may go on.
    private string? HuntStop(QuestKeyHunt hunt)
    {
        string key = ItemName(hunt.KeyItemId);
        if (_huntKills >= _huntMaxKills)
            return string.Create(CultureInfo.InvariantCulture,
                $"{_huntKills} kill(s) of {Droppers(hunt)} brought no {key} ({ChanceOf(hunt, _farm)}% a kill): "
                + $"Resume to hunt up to {_huntMaxKills} more, or bring {(hunt.ForItem ? "it" : "the key")} yourself and Resume");
        TimeSpan spent = _p.Now() - _huntStarted;
        if (spent >= _huntWindow)
            return string.Create(CultureInfo.InvariantCulture,
                $"{spent.TotalMinutes:0} minute(s) hunting {Droppers(hunt)} for {key} {HuntPlace(hunt)} "
                + $"({_huntKills} kill(s)) brought none: Resume to hunt again, or bring {(hunt.ForItem ? "it" : "the key")} yourself and Resume");
        return _p.AutoCombatOn() ? null : HuntNeedsCombat(hunt, _huntFor);
    }

    private string HuntNeedsCombat(QuestKeyHunt hunt, string purpose) =>
        $"{HuntWhy(hunt, purpose)}, which only {Droppers(hunt)} can drop: hunting it needs Auto-combat on. "
        + $"Turn it on and Resume, or bring {(hunt.ForItem ? "it" : "the key")} yourself and Resume";

    private string NoHuntReason(QuestKeyHunt hunt, RoomKey from, string purpose) => hunt.ForItem
        ? string.Create(CultureInfo.InvariantCulture,
            $"{HuntWhy(hunt, purpose)}, which only {Droppers(hunt)} can drop ({hunt.BestDropPercent}% a kill), "
            + $"and nowhere they stand or lair can be reached from {from} as things stand: bring it yourself, then Resume")
        : string.Create(CultureInfo.InvariantCulture,
            $"{purpose} is past a door that wants {ItemName(hunt.KeyItemId)}, which only {Droppers(hunt)} can drop "
            + $"({hunt.BestDropPercent}% a kill), and none of their lairs can be reached from {from} without that door: "
            + $"bring the key, or go in yourself, then Resume");

    // "dark monk or dark mystic"; a dropper only another monster's death brings reads
    // "arachnigoth (brought by the death of mayor of arlysia)".
    private static string Droppers(QuestKeyHunt hunt)
    {
        static string Names(IEnumerable<string> of) => string.Join(" or ", of.Select(n => n.ToLowerInvariant()).Distinct());
        return hunt.Bringers.Count == 0 ? Names(hunt.Droppers.Select(d => d.MonsterName))
            : $"{Names(hunt.Droppers.Where(d => !hunt.Bringers.Contains(d.MonsterId)).Select(d => d.MonsterName))} (brought by the death of "
                + $"{Names(hunt.Droppers.Where(d => hunt.Bringers.Contains(d.MonsterId)).Select(d => d.MonsterName))})";
    }

    // A hunt as the plan shows it before Start, with the bounds it runs to:
    // "hunt dark monk or dark mystic for black serpent key round the 24 lairs nearest the
    // door at 2/176 (3.0 a round, 20% a kill; at most 15 kills or 20 minutes)",
    // "farm dark druid for darkwood ring on the loop 'Elder Grove Darkwood Ring Loop'
    // (5% a kill; at most 60 kills or 80 minutes)".
    private string HuntLine(QuestKeyHunt hunt, QuestFarmLoop? loop, string wanted, string words, bool each)
    {
        string bounds = string.Create(CultureInfo.InvariantCulture,
            $"at most {KillBound(hunt, loop)} kills or {TimeBound(hunt, loop).TotalMinutes:0} minutes{(each ? " for each" : string.Empty)}");
        return loop is null
            ? string.Create(CultureInfo.InvariantCulture,
                $"hunt {Droppers(hunt)} for {wanted} round {Ground(hunt)}{words} ({Odds(hunt)}, {ChanceOf(hunt, null)}% a kill; {bounds})")
            : string.Create(CultureInfo.InvariantCulture,
                $"farm {FarmDroppers(loop)} for {wanted} on the loop '{loop.Name}' ({loop.DropPercent}% a kill; {bounds})");
    }

    // "the 24 lairs nearest the door at 2/176", "the lair at 1/11 by the door at 1/9".
    // For an item a step needs: "its room at 6/76", "the 12 lairs nearest 3/348".
    private static string Ground(QuestKeyHunt hunt)
    {
        if (!hunt.ForItem)
            return hunt.Lairs.Count == 1
                ? $"the lair at {hunt.Lairs[0].Room} by the door at {hunt.Door}"
                : string.Create(CultureInfo.InvariantCulture, $"the {hunt.Lairs.Count} lairs nearest the door at {hunt.Door}");
        bool stands = hunt.Lairs.All(l => l.Placed);
        return hunt.Lairs.Count == 1
            ? $"{(stands ? "its room" : "the lair")} at {hunt.Lairs[0].Room}"
            : string.Create(CultureInfo.InvariantCulture, $"the {hunt.Lairs.Count} {(stands ? "rooms" : "lairs")} nearest {hunt.Door}");
    }

    // "the nearest 2/1102; a round meets about 3": the lair of the ground nearest the door
    // (the patrol itself starts at the one nearest the character), and how many droppers
    // a round of the ground finds with every lair full.
    private static string Odds(QuestKeyHunt hunt)
    {
        string meets = string.Create(CultureInfo.InvariantCulture, $"a round meets about {hunt.DroppersARound:0.#}");
        return hunt.Lairs.Count == 1 ? meets : $"the nearest {hunt.Lairs[0].Room}; {meets}";
    }

    // ----- Travel ----------------------------------------------------------------------------

    // Steps to a room the way the run's walk gets there: on foot by the walk's own rules
    // (the teleports allowed this run among them), else by the sys goto the walker jumps
    // with when no walking route leads there (counted as one step plus the walk on from
    // its landing). Null when neither does.
    private int? StepsTo(RoomKey from, RoomKey to) =>
        _p.Distance(from, to, Terms) ?? (_p.SysGotoWay(from, to) is { } jump ? jump.Steps + 1 : null);

    // What the run's own walks go by: the teleports the player allowed it, and the pack as it is.
    private QuestRunWalkTerms Terms => new(_allowedTeleports, Array.Empty<int>());

    // Ends the run's own walk, while the walker is still on it, without the pause a
    // stopped walk is otherwise read as.
    private void DropOwnWalk(string reason)
    {
        // On a side trip, or standing between two legs, the journey is still the run's.
        if (_walkTarget is RoomKey target && (_p.WalkDestination() == target || _p.WalkJourney() == target))
        {
            _drivingWalker = true;
            try { _p.StopWalk($"quest run: {reason}"); }
            finally { _drivingWalker = false; }
        }
        _walkTarget = null;
        _walkLeg = null;
        _onArrive = null;
    }

    // "the teleport "A (1/2) ⇄ B (3/4)"", "the teleports "A …" and "B …"".
    private static string TeleportNames(IReadOnlyList<QuestRunTeleport> teleports) =>
        (teleports.Count == 1 ? "the teleport " : "the teleports ")
        + string.Join(" and ", teleports.Select(t => $"\"{t.Title}\""));

    // purpose names, from the room walked to, what the walk is for in a pause
    // ("Frothing Mug Tavern (6/1332) for dwarven ale", "12/2250 for \"kill pharaoh rastep\"").
    // mayRide is false for the walk to a transport's own NPC: one transport is never
    // sought for the way to another.
    private void TravelTo(IReadOnlyList<RoomKey> rooms, Action onArrive, Func<RoomKey, string> purpose, bool mayRide = true)
    {
        if (_p.CurrentRoom() is not RoomKey here)
        {
            Pause("the current room isn't known");
            return;
        }
        if (rooms.Contains(here))
        {
            onArrive();
            return;
        }
        if (_p.MovementBusy() is not null)
        {
            // An errand of the client's (a bank or sell trip, the spell shop's) ends by
            // itself: the run waits for the character to be its own again, and walks
            // from wherever the errand leaves it.
            WaitForMovement(_p.Now(), () => TravelTo(rooms, onArrive, purpose, mayRide));
            return;
        }

        // The nearest room there is a way to; with none, the first listed, so the walker
        // itself says what is in the way.
        RoomKey? reachable = rooms
            .Select(r => (Room: r, Steps: StepsTo(here, r)))
            .Where(r => r.Steps is not null)
            .OrderBy(r => r.Steps)
            .Select(r => (RoomKey?)r.Room)
            .FirstOrDefault();
        RoomKey to = reachable ?? rooms[0];
        string? shut = null;

        // Leading a party through an exit that lets across only who carries its item:
        // the copy in the leader's pack takes the leader alone, so one each is got
        // before the walk, and the party's own count hands the spares out at its start.
        if (reachable is not null && _hunt is null && _p.PartySize() is > 1 and int party)
            foreach (int item in _p.EachCarries(here, to, Terms))
            {
                if (_p.CarriedCount(item) >= party || _gateItems.Contains(item)) continue;
                if (ChooseSource(item, party, out _) is null) continue;
                _p.Log?.Info(LogCategory, string.Create(CultureInfo.InvariantCulture,
                    $"The way to {purpose(to)} takes only who carries {ItemName(item)}: getting one each for the party of {party} first."));
                _gateItems.Add(item);
                _wayItems[item] = party;
                try { Gather(item, party, 0, $"the way to {purpose(to)}"); }
                finally { _gateItems.Remove(item); }
                return;
            }

        if (reachable is null)
        {
            // The way there is by a teleport an automatic walk may not use and the player
            // hasn't allowed this run: it is theirs to allow, and never taken unasked.
            IReadOnlyList<QuestRunTeleport> teleports = _p.TeleportsNeeded(here, to, Terms);
            if (teleports.Count > 0)
            {
                Pause($"the way to {purpose(to)} uses {TeleportNames(teleports)}, which automatic walks may not use "
                    + $"(Settings → Teleports): Resume to let this run use {(teleports.Count == 1 ? "it" : "them")}, "
                    + "or go there yourself and Resume");
                _pendingTeleports.AddRange(teleports);
                return;
            }

            // Past a door whose key only monsters drop: the key is hunted first, and this
            // walk is taken up again once it is carried. A hunt's own walks start none.
            QuestKeyHunt? keyHunt = _hunt is null && _p.KeyHunt(here, to, Terms) is { } door
                && _p.CarriedCount(door.KeyItemId) == 0 ? door : null;
            if (keyHunt is { Lairs.Count: > 0 })
            {
                StartHunt(keyHunt, here, purpose(to), () => TravelTo(rooms, onArrive, purpose, mayRide));
                return;
            }

            // Any other gate the walk can't see to by itself (a hazard's counter, a key
            // nothing hands over for the asking, one whose dropper stands in a room of
            // its own): the run gets what opens the first of them the way it gets what a
            // step needs, and Begin comes back to this walk with it in the pack. What the
            // walk fetches on its own way is left to it.
            IReadOnlyList<int> walkFetches = _p.RouteFetches(here, to);
            if (_hunt is null
                && _p.RouteGates(here, to, Terms).FirstOrDefault(g => !g.Any(i => _p.CarriedCount(i) > 0 || walkFetches.Contains(i))) is { } gate)
            {
                string? cannot = null;
                // An item whose droppers stand past a gate it opens itself is nothing to
                // fetch it with.
                bool Fetchable(int item) => ChooseSource(item, 1, out cannot) is { } source
                    && !(source is { Kind: QuestItemSourceKind.Drop, Hunt.Lairs.Count: 0 }
                        && _p.RouteGates(here, source.Room, Terms).Any(g => g.Contains(item)));
                int? opens = gate.Where(i => !_gateItems.Contains(i)).Select(i => (int?)i).FirstOrDefault(i => Fetchable(i!.Value));
                if (opens is int item)
                {
                    int copies = GateCopies(here, to, item, Terms);
                    _p.Log?.Info(LogCategory, copies == 1
                        ? $"The way to {purpose(to)} needs {ItemName(item)}: getting it first."
                        : string.Create(CultureInfo.InvariantCulture,
                            $"The way to {purpose(to)} takes only who carries {ItemName(item)}: getting one each for the party of {copies} first."));
                    _gateItems.Add(item);
                    _wayItems[item] = Math.Max(copies, _wayItems.GetValueOrDefault(item));
                    try { Gather(item, copies, 0, $"the way to {purpose(to)}"); }
                    finally { _gateItems.Remove(item); }
                    return;
                }
                if (Ridden()) return;
                // A key only monsters drop, with none of them where a walk can go.
                if (keyHunt is not null && gate.Contains(keyHunt.KeyItemId))
                {
                    Pause(NoHuntReason(keyHunt, here, purpose(to)));
                    return;
                }
                // Nothing a run can do supplies it: the walk is asked for all the same,
                // so the walker says in its own words what is in the way, and the pause
                // names what would open it.
                string one = gate.Count == 1 ? "it" : "one";
                shut = $"the way needs {string.Join(" or ", gate.Select(ItemName))}, "
                    + (cannot is null || cannot.StartsWith(NoSource, StringComparison.Ordinal)
                        ? Unsupplied(gate, _plan?.Flag ?? 0) : $"which a run can't get ({cannot})")
                    + $": bring {one}, or go there yourself, then Resume";
            }
            else if (Ridden()) return;
            else if (keyHunt is not null)
            {
                Pause(NoHuntReason(keyHunt, here, purpose(to)));
                return;
            }

            // No walk leads there, and an NPC's keyword carries the character to where
            // one does: the run goes to the NPC, asks, and takes this walk up again
            // from where it lands.
            bool Ridden()
            {
                if (!mayRide || _plan is not { } plan
                    || TransportTo(plan.Flag, here, rooms, _stage ?? 0, Terms) is not { } carry) return false;
                _p.Log?.Info(LogCategory, $"No walk leads to {purpose(to)}: `{carry.Command}` carries the character to {carry.Landing}.");
                TravelTo(carry.Rooms, () => Ride(carry, () => TravelTo(rooms, onArrive, purpose)),
                    at => $"{carry.Label} ({at}) for the way to {purpose(to)}", mayRide: false);
                return true;
            }
        }

        List<int> undisclosed = _p.RouteFetches(here, to).Where(i => !_disclosedRouteItems.Contains(i)).ToList();
        if (undisclosed.Count > 0)
        {
            _pendingRouteItems.UnionWith(undisclosed);
            Pause($"the way to {to} needs {string.Join(", ", undisclosed.Select(ItemText))}, which the plan didn't list — Resume to agree");
            return;
        }

        if (_phase != QuestRunPhase.Gathering) _phase = QuestRunPhase.Traveling;
        _action = $"walking to {to}";
        _walkTarget = to;
        _walkLeg = null;
        _onArrive = onArrive;
        string? refused;
        _drivingWalker = true;
        try { refused = _p.WalkTo(to, _allowedTeleports); }
        finally { _drivingWalker = false; }
        if (refused is not null)
        {
            _walkTarget = null;
            _onArrive = null;
            Pause($"can't reach {purpose(to)}: {refused}"
                + (shut is not null ? $" ({shut})"
                    : refused.Trim().Equals("no path", StringComparison.OrdinalIgnoreCase)
                        ? " (nothing a walk can take leads there: go in yourself, then Resume)" : string.Empty));
            return;
        }
        // The walk can end inside WalkTo (already there, an instant jump): what came
        // after it has run, and a travel timer armed now would cut its own timers short.
        if (_walkTarget != to) return;
        // It can also end inside WalkTo short of the room, with no step taken: a boss room
        // the player marked "stop before entering" is stopped for where the character
        // stands when it lies one room away.
        if (_p.WalkDestination() is null && _p.WalkJourney() is null && _p.CurrentRoom() != to)
        {
            _walkTarget = null;
            _onArrive = null;
            Pause($"the walk to {to} ended at {_p.CurrentRoom()} (a room you marked stop before entering): go in yourself, then Resume");
            return;
        }
        _p.Log?.Info(LogCategory, $"Walking to {to}.");
        Publish();
        WatchWalk(to, _p.Now(), null);
    }

    // Movement belongs to something else as a walk is about to start: waited out for
    // SurvivalWindow, then the pause says whose it is.
    private void WaitForMovement(DateTimeOffset since, Action then)
    {
        if (_p.MovementBusy() is not { } still)
        {
            then();
            return;
        }
        if (_p.Now() - since >= SurvivalWindow)
        {
            Pause($"movement belongs to {still}");
            return;
        }
        string action = $"waiting: movement belongs to {still}";
        if (_action != action)
        {
            _action = action;
            _p.Log?.Info(LogCategory, $"Movement belongs to {still}: waiting for it before walking on.");
            Publish();
        }
        Arm(PollInterval, () => WaitForMovement(since, then));
    }

    // How many copies of a gate's item the pack has to hold before the walk through it:
    // one, or, leading a party through an exit that lets across only who carries it, one
    // for each of them (GAME_MECHANICS "Protective-item gates — exit-gated vs
    // room-spell-gated").
    private int GateCopies(RoomKey from, RoomKey to, int item, QuestRunWalkTerms terms) =>
        _p.PartySize() is > 1 and int party && _p.EachCarries(from, to, terms).Contains(item) ? party : 1;

    // The walk under way ends by the walker's own word (OnWalkEvent) or by its window.
    // The walker can also go quiet: a side trip it gives up on ends the journey with no
    // event the run could go by. Standing idle with no journey to the run's room, and
    // nothing else moving the character, for WalkIdleWindow is that.
    private void WatchWalk(RoomKey to, DateTimeOffset started, DateTimeOffset? idleSince)
    {
        if (_walkTarget != to) return;
        DateTimeOffset now = _p.Now();
        if (now - started >= TravelWindow)
        {
            Pause($"the walk to {to} didn't finish in {TravelWindow.TotalMinutes:0} minutes");
            return;
        }
        bool underWay = _p.WalkDestination() is not null || _p.WalkJourney() == to || _p.MovementBusy() is not null;
        if (underWay) idleSince = null;
        else if (idleSince is not { } since) idleSince = now;
        else if (now - since >= WalkIdleWindow)
        {
            // Let go without a word (a side trip given up, an errand that took the walk
            // and didn't bring it back): the run takes it up again itself, a few times.
            _walkTarget = null;
            _walkLeg = null;
            if (RetryWalk(to, "the walker let it go without a word")) return;
            Pause($"the walk to {to} ended at {_p.CurrentRoom()} with nothing more from the walker: go there yourself, then Resume");
            return;
        }
        TimeSpan left = started + TravelWindow - now;
        Arm(left < PollInterval ? left : PollInterval, () => WatchWalk(to, started, idleSince));
    }

    // The transport that gets a walk with no way of its own to one of some rooms: an NPC's
    // keyword open to this character at the flag's value, whose landing has a way on to
    // one of them, asked where the NPC stands and can be walked to. The nearest such NPC.
    private QuestTransport? TransportTo(int flag, RoomKey from, IReadOnlyList<RoomKey> rooms, int stage, QuestRunWalkTerms terms)
    {
        (double Lo, double Hi)? evil = _p.EvilPoints();
        return _p.Transports()
            .Where(t => t.OpenTo(flag, stage, evil)
                && rooms.Any(r => r == t.Landing || _p.Distance(t.Landing, r, terms) is not null)
                && t.Rooms.Any(r => HasAWay(from, r, terms)))
            .OrderBy(t => t.Rooms.Min(r => r == from ? 0 : _p.Distance(from, r, terms) ?? int.MaxValue))
            .FirstOrDefault();
    }

    // Asks for a transport where its NPC stands, and carries on once the character is
    // where it lands. Refused, the game leaves the character where it was: the run pauses
    // rather than ask again.
    private void Ride(QuestTransport carry, Action then)
    {
        WhenIdle(() =>
        {
            _phase = QuestRunPhase.Traveling;
            _action = $"asking for the way on: {carry.Command}";
            Publish();
            DateTimeOffset asked = _p.Now();
            void Look()
            {
                if (_p.CurrentRoom() == carry.Landing)
                {
                    _p.Log?.Info(LogCategory, $"`{carry.Command}` carried the character to {carry.Landing}.");
                    then();
                    return;
                }
                if (_p.Now() - asked >= ItemWindow)
                {
                    Pause($"`{carry.Command}` didn't carry the character to {carry.Landing} (the room read is {_p.CurrentRoom()}): "
                        + "its conditions aren't met, or the room wasn't followed. Go there yourself, then Resume");
                    return;
                }
                Arm(PollInterval < ItemWindow ? PollInterval : ItemWindow, Look);
            }
            // Armed before the send: the new room can land at once.
            Arm(SettleWindow, Look);
            _p.Log?.Info(LogCategory, $"Asking for the way on: `{carry.Command}`.");
            _p.Send(carry.Command);
        });
    }

    private void Arrived()
    {
        Action? then = _onArrive;
        _walkTarget = null;
        _walkLeg = null;
        _onArrive = null;
        _walkRetries = 0;
        _tick++;
        then?.Invoke();
    }

    // ----- Acting ------------------------------------------------------------------------------

    // What to do about a monster that isn't in its room. Anomaly brings a room's own
    // monster back only as a character walks in, once its timer allows, never under one
    // standing there (GAME_MECHANICS "NPC-placed monsters", "Lair respawn timers"): a
    // Resume from inside the room would only look at the same empty room again.
    private const string ComeBackIn =
        "it comes back only as someone walks into its room, once its timer allows: walk out and back in, then Resume";

    private void Act(QuestRunStep step)
    {
        _phase = QuestRunPhase.Acting;
        if (step.Kind == QuestRunStepKind.Kill)
        {
            ActKill(step);
            return;
        }
        WhenIdle(() =>
        {
            if (step.Kind == QuestRunStepKind.RoomCommand) Fire(step);
            else WhenPresent(step, _ => Fire(step), _p.Now(),
                () => Pause($"{MonsterNames(step)} isn't here (not spawned yet, or gone) — {ComeBackIn}"));
        }, _p.Now());
    }

    // A step monster usually attacks on sight, so the combat engine is often fighting it
    // by the time the run arrives: that fight is the step, and the run watches it rather
    // than wait it out. A monster that isn't here may have died to this character on the
    // way in, so the flag is read before the run waits for it, and again before it pauses.
    private void ActKill(QuestRunStep step)
    {
        if (!_p.AutoCombatOn())
        {
            Pause($"Auto-combat is off: turn it on and Resume, or kill {MonsterNames(step)} yourself; the flag read confirms it");
            return;
        }
        if (Here(step) is { } name)
        {
            FightOrWatch(step, name);
            return;
        }
        _p.Log?.Info(LogCategory, $"{MonsterNames(step)} isn't here — reading the flag before waiting for it.");
        ReadThen(moved =>
        {
            if (moved) return;
            WhenIdle(() =>
            {
                // It stands nowhere until its words bring it: they are sent once a visit.
                if (step.Summon is { Length: > 0 } words && !_stepSummoned && Here(step) is null)
                {
                    _stepSummoned = true;
                    _p.Log?.Info(LogCategory, $"{MonsterNames(step)} isn't here: sending `{words}`, which brings it.");
                    _p.Send(words);
                }
                WhenPresent(step, n => FightOrWatch(step, n), _p.Now(),
                    () =>
                    {
                        _p.Log?.Info(LogCategory, $"{MonsterNames(step)} didn't show — reading the flag before pausing.");
                        ReadThen(movedSince =>
                        {
                            if (!movedSince)
                                Pause($"{MonsterNames(step)} isn't here (not spawned yet, or killed by someone else) — "
                                    + (step.Summon is null ? ComeBackIn : $"`{step.Summon}` didn't bring it: see what the game answers, then Resume"));
                        });
                    });
            }, _p.Now());
        });
    }

    // Engage only from idle; a fight the engine already has is watched; resting or
    // fleeing comes first, and the run looks again after.
    private void FightOrWatch(QuestRunStep step, string name)
    {
        if (_p.Fighting())
        {
            Fight(step, name, engage: false);
            return;
        }
        if (_p.SurvivalBusy() is not null)
        {
            WhenIdle(() =>
            {
                if (_gathering is { Kind: QuestItemSourceKind.Kill } kill) GatherByKill(kill);
                else if (_hunt is not null) HuntHere();
                else ActKill(step);
            }, _p.Now());
            return;
        }
        Fight(step, name, engage: true);
    }

    private string? Here(QuestRunStep step)
    {
        foreach (int m in step.Monsters)
            if (_p.MonsterHere(m) is { } name) return name;
        return null;
    }

    private void Fire(QuestRunStep step)
    {
        _handInBaseline = step.TakesItems.Distinct().ToDictionary(i => i, _p.CarriedCount);
        _stepTries[step.SetsValue] = _stepTries.GetValueOrDefault(step.SetsValue) + 1;
        _action = $"sending `{step.Command}`";
        _p.Log?.Info(LogCategory, $"Step {step.Text}: sending `{step.Command}`.");
        _phase = QuestRunPhase.Confirming;
        _readTries = 0;
        Publish();
        Arm(SettleWindow, ConfirmRead);
        _p.Send(step.Command!);
    }

    private void Fight(QuestRunStep step, string name, bool engage)
    {
        _handInBaseline = new();
        if (_gathering is { Kind: QuestItemSourceKind.Kill } kill)
            _gatherTries[kill.ItemId] = _gatherTries.GetValueOrDefault(kill.ItemId) + 1;
        else if (_hunt is null) _stepTries[step.SetsValue] = _stepTries.GetValueOrDefault(step.SetsValue) + 1;
        _fighting = name;
        _fightEngaged = engage;
        _fightStep = step;
        _fightStarted = _p.Now();
        _quietSince = null;
        _action = $"fighting {name}";
        _p.Log?.Info(LogCategory, engage
            ? $"Step {step.Text}: engaging {name}."
            : $"Step {step.Text}: combat already has {name} — watching the fight.");
        Publish();
        Arm(PollInterval, () => WatchFight(step));
        if (engage) _p.Engage(name);
    }

    // A read for a kill step that may already be done: moved is true when the flag went
    // up, and the run has gone on from it. Unknown or a fall ends here, as any read does.
    private void ReadThen(Action<bool> then) => _ = ReadThenAsync(then);

    private async Task ReadThenAsync(Action<bool> then)
    {
        if (_plan is not { } plan) return;
        _phase = QuestRunPhase.Confirming;
        _action = $"reading flag {plan.Flag}";
        Publish();
        int tick = ++_tick;
        QuestFlagReading reading = await ReadAsync(plan.Flag).ConfigureAwait(true);
        if (tick != _tick || !EpochHolds()) return;
        int prior = _stage ?? 0;
        if (!reading.IsKnown || reading.Stage < prior)
        {
            Advance(reading);
            return;
        }
        _phase = QuestRunPhase.Acting;
        if (reading.Stage > prior)
        {
            _p.Log?.Info(LogCategory, $"Confirmed: flag {plan.Flag} {prior} → {reading.Stage} ({reading.SourceText}).");
            if (_step is { } step) _stepTries.Remove(step.SetsValue);
            Advance(reading);
            then(true);
            return;
        }
        then(false);
    }

    // The fight is over when none of the step's monsters is in the room and nothing keeps
    // the character busy. Who killed it isn't asked: the flag read says whether this
    // character got the credit.
    private void WatchFight(QuestRunStep step)
    {
        bool targetHere = step.Monsters.Any(m => _p.MonsterHere(m) is not null);
        bool engineBusy = _p.Fighting() || _p.SurvivalBusy() is not null;

        // Listed, but nothing is fighting it: after a short settle the flag decides,
        // through the same confirming read as a fight that ended (a spent try goes back
        // through Advance), rather than the whole FightWindow on a monster nobody fights.
        if (targetHere && !engineBusy)
        {
            _quietSince ??= _p.Now();
            if (_p.Now() - _quietSince >= QuietFightWindow)
            {
                if (_hunt is not null)
                {
                    HuntQuiet(step);
                    return;
                }
                _phase = QuestRunPhase.Confirming;
                if (_gathering is { Kind: QuestItemSourceKind.Kill })
                {
                    _p.Log?.Info(LogCategory, $"{_fighting} is listed but nothing is fighting it — reading the pack.");
                    AfterKillForItem();
                    return;
                }
                _p.Log?.Info(LogCategory, $"{_fighting} is listed but nothing is fighting it — reading the flag.");
                _readTries = 0;
                ConfirmRead();
                return;
            }
        }
        else _quietSince = null;

        if (targetHere || engineBusy)
        {
            if (_p.Now() - _fightStarted > FightWindow)
            {
                Pause($"the fight with {_fighting} didn't end in {FightWindow.TotalMinutes:0} minutes");
                return;
            }
            Arm(PollInterval, () => WatchFight(step));
            return;
        }
        _phase = QuestRunPhase.Confirming;
        if (_gathering is { Kind: QuestItemSourceKind.Kill })
        {
            // The death's line hands the item over as the monster dies; a settle lets the
            // line land before the pack is asked for.
            Arm(SettleWindow, AfterKillForItem);
            return;
        }
        if (_hunt is not null)
        {
            AfterHuntFight();
            return;
        }
        _readTries = 0;
        Arm(SettleWindow, ConfirmRead);
    }

    private void ConfirmRead() => _ = ConfirmReadAsync();

    private async Task ConfirmReadAsync()
    {
        if (_plan is not { } plan || _step is not { } step) return;
        _phase = QuestRunPhase.Confirming;
        _action = $"reading flag {plan.Flag}";
        Publish();
        int tick = _tick;
        QuestFlagReading reading = await ReadAsync(plan.Flag).ConfigureAwait(true);
        if (tick != _tick || !EpochHolds()) return;

        if (!reading.IsKnown)
        {
            if (++_readTries < MaxReadTries)
            {
                Arm(SettleWindow, ConfirmRead);
                return;
            }
            Pause($"no reading of flag {plan.Flag} after {step.Text}");
            return;
        }

        int prior = _stage ?? 0;
        if (reading.Stage > prior)
        {
            _p.Log?.Info(LogCategory, $"Confirmed: flag {plan.Flag} {prior} → {reading.Stage} ({reading.SourceText}).");
            _stepTries.Remove(step.SetsValue);
            Advance(reading);
            return;
        }

        if (reading.Stage == prior && _handInBaseline.Count > 0)
        {
            // The hand-in's outcome is uncertain. Look at the pack before anything is
            // handed over again: gone items with an unmoved flag are a contradiction.
            Confirmed(reading);
            FreshInventoryThen(() =>
            {
                List<int> gone = _handInBaseline.Where(kv => _p.CarriedCount(kv.Key) < kv.Value).Select(kv => kv.Key).ToList();
                // On Stock without sys-god powers nothing reads the flag, so the items the
                // hand-in took are the step's proof: the guide records it (user, 2026-12-03).
                if (gone.Count > 0 && reading.Source == QuestFlagReadSource.Guide)
                {
                    _p.Log?.Info(LogCategory, $"{step.Text} took {string.Join(", ", gone.Select(ItemName))}: on Stock that is the step done; recording flag {plan.Flag} = {step.SetsValue}.");
                    _p.RecordGuide(plan.Flag, step.SetsValue);
                    ReadThenAdvance();
                    return;
                }
                if (gone.Count > 0)
                {
                    Fail($"handed over {string.Join(", ", gone.Select(ItemName))} but flag {plan.Flag} stayed at {reading.Stage}: not repeating the hand-in");
                    return;
                }
                _p.Log?.Info(LogCategory, $"Flag {plan.Flag} didn't move and the items are still held — the hand-in wasn't taken.");
                Advance(reading);
            }, "no fresh inventory after a hand-in that didn't move the flag: not repeating it");
            return;
        }

        // A Stock step whose response the client doesn't know, or that prints none, shows
        // nothing done. Doing a quest step again isn't safe to guess at, so the player says.
        if (reading.Source == QuestFlagReadSource.Guide)
        {
            Confirmed(reading);
            Pause($"on Stock the client saw nothing that shows {step.Text} done: if it is, tick it on the quest's card and Resume; Resume without a tick tries it again");
            return;
        }

        _p.Log?.Info(LogCategory, $"Flag {plan.Flag} still {reading.Stage} after {step.Text}.");
        Advance(reading);
    }

    // ----- Waits -------------------------------------------------------------------------------

    // Survival comes first: the run sends nothing while the character fights, rests or flees.
    private void WhenIdle(Action then, DateTimeOffset? since = null)
    {
        DateTimeOffset started = since ?? _p.Now();
        if (_p.SurvivalBusy() is not { } busy)
        {
            then();
            return;
        }
        if (_p.Now() - started > SurvivalWindow)
        {
            Pause($"still busy ({busy}) after {SurvivalWindow.TotalMinutes:0} minutes");
            return;
        }
        if (_action != $"waiting: {busy}")
        {
            _action = $"waiting: {busy}";
            _p.Log?.Debug(LogCategory, $"Waiting before acting — {busy}.");
            Publish();
        }
        Arm(PollInterval, () => WhenIdle(then, started));
    }

    // A missing NPC or boss ends the wait after PresenceWindow (absent then decides);
    // it never polls forever.
    private void WhenPresent(QuestRunStep step, Action<string> then, DateTimeOffset started, Action absent)
    {
        if (Here(step) is { } name)
        {
            then(name);
            return;
        }
        if (_p.Now() - started > PresenceWindow)
        {
            absent();
            return;
        }
        if (_action != $"waiting for {MonsterNames(step)}")
        {
            _action = $"waiting for {MonsterNames(step)}";
            Publish();
        }
        Arm(PollInterval, () => WhenPresent(step, then, started, absent));
    }

    // Asks for a whole `i` (once the character isn't busy staying alive) and goes on
    // when it is read.
    private void FreshInventoryThen(Action then, string onTimeout)
    {
        WhenIdle(() =>
        {
            _onInventory = then;
            _action = "reading the pack";
            Publish();
            Arm(InventoryWindow, () =>
            {
                if (_onInventory is null) return;
                _onInventory = null;
                Pause(onTimeout);
            });
            _p.RefreshInventory();
        });
    }

    private async Task<QuestFlagReading> ReadAsync(int flag)
    {
        try
        {
            QuestFlagReading reading = WithGuide(await _p.ReadFresh(flag, _cts.Token).ConfigureAwait(true), _guideStage);
            _p.Log?.Debug(LogCategory, $"Read flag {flag}: {reading.Kind} {reading.Value} ({reading.SourceText}).");
            return reading;
        }
        catch (OperationCanceledException)
        {
            return default;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or TimeoutException)
        {
            // The reader failed, so there is no reading: the run pauses on Unknown
            // rather than act on a guess.
            _p.Log?.Warn(LogCategory, $"Reading flag {flag} failed: {ex.Message}");
            return default;
        }
    }

    private void Arm(TimeSpan delay, Action then)
    {
        int tick = ++_tick;
        _p.ArmTimer(delay, () =>
        {
            if (tick == _tick) then();
        });
    }

    // ----- Ending ------------------------------------------------------------------------------

    private void Confirmed(QuestFlagReading reading)
    {
        _stage = reading.Stage;
        _lastReading = reading;
    }

    private void Complete()
    {
        CancelWork("quest complete");
        RestoreWarnings();
        _state = QuestRunState.Completed;
        _phase = QuestRunPhase.None;
        _reason = null;
        _action = $"flag {_plan!.Flag} reached {_stage}";
        _p.Log?.Info(LogCategory, $"Run complete: {_plan.QuestName} — flag {_plan.Flag} = {_stage}.");
        Publish();
    }

    // The walker's coin reserve (what its toll decisions leave untouched) is shared with
    // the training walk and the spell-shop trip, so the run clears only what it set.
    private void Reserve(long copper)
    {
        _reserving = copper > 0;
        _p.ReserveCopper(copper);
    }

    private void ReleaseReserve()
    {
        if (!_reserving) return;
        _reserving = false;
        _p.ReserveCopper(0);
    }

    private void Pause(string reason)
    {
        if (!Active) return;
        CancelWork(reason);
        // What a Resume agrees to is what the pause it answers named, and no other's.
        _pendingTeleports.Clear();
        _state = QuestRunState.Paused;
        _phase = QuestRunPhase.None;
        _reason = reason;
        _action = string.Empty;
        _p.Log?.Info(LogCategory, $"Paused {_plan?.QuestName}: {reason}.");
        Publish();
    }

    private void NeedRevalidation(string reason)
    {
        Pause(reason);
        _needsRevalidation = true;
        Publish();
    }

    private void Revalidating(string detail)
    {
        _reason = $"revalidating: {detail}";
        Publish();
    }

    private void StopRun(string reason)
    {
        CancelWork(reason);
        RestoreWarnings();
        _state = QuestRunState.Stopped;
        _phase = QuestRunPhase.None;
        _reason = reason;
        _action = string.Empty;
        _p.Log?.Info(LogCategory, $"Stopped {_plan?.QuestName}: {reason}.");
        Publish();
    }

    private void Fail(string reason)
    {
        CancelWork(reason);
        RestoreWarnings();
        _state = QuestRunState.Failed;
        _phase = QuestRunPhase.None;
        _reason = reason;
        _action = string.Empty;
        _p.Log?.Warn(LogCategory, $"Run failed for {_plan?.QuestName}: {reason}.");
        Publish();
    }

    // Ends the run's own work and nothing else: its timers, its read, its walk (only
    // while the walker is still on it) and its coin reserve.
    private void CancelWork(string reason)
    {
        _tick++;
        _p.ExpectResponse(0, 0);
        _cts.Cancel();
        _cts.Dispose();
        _cts = new CancellationTokenSource();
        DropOwnWalk(reason);
        StopFarm(reason);
        _onInventory = null;
        _gathering = null;
        _hunt = null;
        _afterHunt = null;
        _farm = null;
        _huntDue.Clear();
        _gateItems.Clear();
        ReleaseReserve();
    }

    private bool EpochHolds()
    {
        if (_p.Epoch() == _epoch) return true;
        NeedRevalidation("the server's flag data was reset (disconnect or session change) — revalidate, then Resume");
        return false;
    }

    private void ResetRun()
    {
        CancelWork("new run");
        _target = null;
        _plan = null;
        _step = null;
        _stepFrom = null;
        _stage = null;
        _lastReading = null;
        _reason = null;
        _action = string.Empty;
        _needsRevalidation = false;
        _stepTries.Clear();
        _gatherTries.Clear();
        _gatherByKill.Clear();
        _walkRetries = 0;
        _huntedKeys.Clear();
        _wayItems.Clear();
        _allowedTeleports.Clear();
        _pendingTeleports.Clear();
        _disclosedBuys.Clear();
        _disclosedHandIns.Clear();
        _disclosedRouteItems.Clear();
        _pendingRouteItems.Clear();
        _disclosedSpend = 0;
        _spent = 0;
        _disclosed = false;
        _choices.Clear();
    }

    // ----- Disclosure --------------------------------------------------------------------------

    private sealed record Disclosure(
        QuestRunPreview Preview, Dictionary<int, long> Buys, HashSet<int> HandIns, HashSet<int> RouteItems, long Spend);

    // Walks the plan from stage on, on paper, the way a run takes it: the step each flag
    // value leaves next (QuestRunPlanner.Next), what it needs that isn't held and where
    // that comes from, what the walks fetch, what is handed over. picked are the ways the
    // player chose for the steps that are theirs to choose.
    private Disclosure Disclose(QuestRunPlan plan, int stage, IReadOnlyCollection<(RoomKey From, RoomKey To)> allowed,
        IReadOnlyDictionary<int, string> picked)
    {
        List<string> actions = new(), handIns = new(), purchases = new(), unsupported = new();
        List<QuestRunChoice> choices = new();
        Dictionary<int, long> buys = new();
        long spend = 0;
        HashSet<int> handInIds = new(), routeItems = new();
        Dictionary<int, int> held = new();
        int Held(int id) => held.TryGetValue(id, out int n) ? n : held[id] = _p.CarriedCount(id);
        RoomKey? at = _p.CurrentRoom();
        string? firstProblem = null;
        // The flag's value as each step comes up: what the steps before it leave.
        int atStage = stage;
        // What the walks are laid out with: the teleports the player allowed and each one
        // a walk turns out to need (listed for them to allow, then taken as allowed so the
        // walks after it are still laid out), and each item a walk fetches or a hunt is
        // planned for.
        List<QuestRunTeleport> teleports = new();
        HashSet<(RoomKey From, RoomKey To)> paperTeleports = new(allowed);
        HashSet<int> paperItems = new(), huntedKeys = new();
        QuestRunWalkTerms paper = new(paperTeleports, paperItems);
        QuestRunWalkTerms asThingsStand = new(paperTeleports, Array.Empty<int>());

        (RoomKey Room, int Steps, string? Jump)? Nearest(RoomKey from, IReadOnlyList<RoomKey> rooms, QuestRunWalkTerms terms) => rooms
            .Select(r => r == from ? (r, 0, (string?)null)
                : _p.Distance(from, r, terms) is int walked ? (r, walked, (string?)null)
                : _p.SysGotoWay(from, r) is { } jump ? (r, jump.Steps + 1, jump.Name) : ((RoomKey, int, string?)?)null)
            .Where(r => r is not null)
            .OrderBy(r => r!.Value.Item2)
            .FirstOrDefault();

        // A leg with no way as things stand is listed under the pauses, but Start stays
        // allowed: the steps before it can still run, and the way can be opened meanwhile.
        // A leg the walk can only make by a sys goto is listed with the jump, as it is taken.
        HashSet<int> gateFetching = new();
        // Why the last try at fetching a gate's item came to nothing, for the walk's own line.
        string? gateWhy = null;
        void Walk(IReadOnlyList<RoomKey> rooms, string place, bool mayRide = true)
        {
            if (at is not RoomKey from || rooms.Count == 0 || rooms.Contains(from)) return;
            string walk = $"{rooms[0]} ({place})";
            // The line of a key hunt planned for this walk, and where it stands in the
            // plan: with nothing planned after it, it ends "then through the door".
            string? hunted = null;
            int huntedAt = -1;
            (RoomKey Room, int Steps, string? Jump)? reachable = Nearest(from, rooms, paper);
            // What stands in the way is taken in turn until a way shows or nothing more can
            // be done about it: a teleport the walk may not use, a key to hunt, what the
            // walk fetches for itself on its way (a shop's, a hand-over's, a summon's),
            // then what the run fetches to open any other gate (GateFetch), from where
            // that leaves the character.
            for (int tries = 0; reachable is null && tries < 10; tries++)
            {
                if (_p.TeleportsNeeded(from, rooms[0], paper) is { Count: > 0 } needs)
                {
                    foreach (QuestRunTeleport need in needs)
                    {
                        teleports.Add(need with { For = walk });
                        paperTeleports.UnionWith(need.Exits);
                    }
                    unsupported.Add($"the way to {walk} uses {TeleportNames(needs)}, {MayNotUse} "
                        + $"(Settings → Teleports): allow {(needs.Count == 1 ? "it" : "them")} for this run before Start, "
                        + "or the run pauses before that walk and asks");
                }
                else if (_p.KeyHunt(from, rooms[0], paper) is { Lairs.Count: > 0 } hunt)
                {
                    hunted = HuntLine(hunt, FarmLoopFor(hunt, from, paper), ItemName(hunt.KeyItemId), string.Empty, each: false);
                    huntedAt = actions.Count;
                    actions.Add(hunted);
                    paperItems.Add(hunt.KeyItemId);
                    huntedKeys.Add(hunt.KeyItemId);
                    held[hunt.KeyItemId] = 1;
                }
                else if (_p.RouteFetches(from, rooms[0]).Where(i => !paperItems.Contains(i)).ToList() is { Count: > 0 } fetched)
                {
                    foreach (int key in fetched)
                    {
                        paperItems.Add(key);
                        if (routeItems.Add(key)) purchases.Add($"{ItemText(key)}, fetched on the way to {walk}");
                    }
                }
                else if (GateFetch(from, rooms[0], walk))
                {
                    if (at is not RoomKey moved) return;
                    from = moved;
                    if (rooms.Contains(from)) return;
                }
                else if (mayRide && TransportTo(plan.Flag, from, rooms, atStage, paper) is { } carry)
                {
                    // An NPC's keyword carries the character to where a walk leads on.
                    // The walk to the NPC looks for no transport of its own.
                    Walk(carry.Rooms, carry.Label, mayRide: false);
                    actions.Add($"{carry.Command} ({at}), which carries the character to {carry.Landing}");
                    at = from = carry.Landing;
                    if (rooms.Contains(from)) return;
                }
                else if (_p.KeyHunt(from, rooms[0], paper) is { } nowhere)
                {
                    // A key only monsters drop, with none of them where a walk can go.
                    unsupported.Add(NoHuntReason(nowhere, from, walk));
                    at = rooms[0];
                    return;
                }
                else break;
                reachable = Nearest(from, rooms, paper);
            }
            if (reachable is not { } way)
            {
                // The gate still shut, when that is what stands in the way, and why the
                // run can't open it.
                string needs = _p.RouteGates(from, rooms[0], paper).FirstOrDefault() is { } gate
                    ? $": the way needs {string.Join(" or ", gate.Select(ItemName))}, "
                        + (gateWhy is null ? Unsupplied(gate, plan.Flag) : $"which a run can't get ({gateWhy})")
                    : string.Empty;
                gateWhy = null;
                unsupported.Add($"no route as things stand from {from} to {walk}"
                    + (hunted is null ? string.Empty : ", even with the key hunted") + needs);
                at = rooms[0];
                return;
            }
            RoomKey to = way.Room;
            if (hunted is not null && huntedAt == actions.Count - 1)
                actions[huntedAt] = $"{hunted}, then through the door to {to}";
            // A way that is there only with what was hunted or fetched before it: said
            // with the items this walk can't do without.
            else if (paperItems.Count > 0 && way.Jump is null && _p.Distance(from, to, asThingsStand) is null)
            {
                List<int> with = paperItems.Where(i => !routeItems.Contains(i)
                    && (paperItems.Count == 1
                        || _p.Distance(from, to, paper with { Items = paperItems.Where(o => o != i).ToList() }) is null)).ToList();
                if (with.Count > 0)
                    actions.Add($"{(with.All(huntedKeys.Contains) ? "through the door" : "on")} to {to} with the "
                        + string.Join(" and the ", with.Select(ItemName)));
            }
            if (way.Jump is { } via) actions.Add($"sys goto {via}, then walk on to {to}");
            foreach (int key in _p.RouteFetches(from, to))
                if (routeItems.Add(key)) purchases.Add($"{ItemText(key)}, fetched on the way to {to}");
            at = to;
        }

        // The first gate still shut on a walk, opened on paper by getting one of the items
        // that open it the way a step's item is got. A try that comes to nothing leaves
        // no trace in the plan.
        bool GateFetch(RoomKey from, RoomKey to, string walk)
        {
            if (_p.RouteGates(from, to, paper).FirstOrDefault() is not { } gate) return false;
            // Held on paper already (an earlier step hands it over): the walks count it.
            if (gate.FirstOrDefault(i => Held(i) > 0) is int had && had > 0) return paperItems.Add(had);
            foreach (int item in gate)
            {
                if (!gateFetching.Add(item)) continue;
                (int a, int h, int b, int u, int t) = (actions.Count, handIns.Count, purchases.Count, unsupported.Count, teleports.Count);
                Dictionary<int, int> heldWas = new(held);
                Dictionary<int, long> buysWas = new(buys);
                HashSet<int> handInsWas = new(handInIds), routeItemsWas = new(routeItems);
                HashSet<int> paperItemsWas = new(paperItems), huntedKeysWas = new(huntedKeys);
                HashSet<(RoomKey From, RoomKey To)> paperTeleportsWas = new(paperTeleports);
                (RoomKey? atWas, string? problemWas, long spendWas) = (at, firstProblem, spend);
                int copies = GateCopies(from, to, item, paper);
                if (Fetch(item, copies, $"the way to {walk}", 1))
                {
                    if (copies > 1 && actions.Count > a)
                        actions[^1] += string.Create(CultureInfo.InvariantCulture,
                            $" (one for each of your party of {copies}: the way takes only who carries one)");
                    paperItems.Add(item);
                    return true;
                }
                // Why the fetch came to nothing: its first line that isn't a teleport to
                // allow. "No trusted source" is what the walk's own line says already.
                if (unsupported.Skip(u).FirstOrDefault(line => !IsTeleportOffer(line)) is { } why
                    && !why.StartsWith(NoSource, StringComparison.Ordinal))
                    gateWhy = why;
                actions.RemoveRange(a, actions.Count - a);
                handIns.RemoveRange(h, handIns.Count - h);
                purchases.RemoveRange(b, purchases.Count - b);
                unsupported.RemoveRange(u, unsupported.Count - u);
                teleports.RemoveRange(t, teleports.Count - t);
                held.Clear();
                foreach ((int id, int n) in heldWas) held[id] = n;
                buys.Clear();
                foreach ((int id, long price) in buysWas) buys[id] = price;
                handInIds.IntersectWith(handInsWas);
                routeItems.IntersectWith(routeItemsWas);
                paperItems.IntersectWith(paperItemsWas);
                huntedKeys.IntersectWith(huntedKeysWas);
                paperTeleports.IntersectWith(paperTeleportsWas);
                (at, firstProblem, spend) = (atWas, problemWas, spendWas);
            }
            return false;
        }

        if (stage < plan.FirstValue)
            firstProblem = string.Create(CultureInfo.InvariantCulture,
                $"flag {plan.Flag} is at {stage}: finish the tier before this one first");

        // A fight that is an evil act says so before Start, and Start asks the player to
        // agree to it (QuestRunPreview.EvilActs).
        SortedSet<string> evilActs = new(StringComparer.OrdinalIgnoreCase);
        string EvilAct(IEnumerable<int> monsters)
        {
            List<int> good = monsters.Where(IsGoodMonster).ToList();
            foreach (int m in good)
                evilActs.Add(_p.GameData.FindNameByNumber("Monsters", m) ?? string.Create(CultureInfo.InvariantCulture, $"monster #{m}"));
            return good.Count > 0 ? " (an evil act: Start asks you to agree to it)" : string.Empty;
        }

        string Copies(int n, int item) => n > 1
            ? string.Create(CultureInfo.InvariantCulture, $"{n} {ItemName(item)}") : ItemName(item);

        // A hunt for copies of an item, where its droppers stand or lair.
        void Hunt(QuestKeyHunt hunt, int item, int need)
        {
            // On the game data's loop for the item when it has one: the walk is to the loop.
            if (at is RoomKey from && FarmLoopFor(hunt, from, paper) is { } loop)
            {
                Walk(loop.Rooms, $"the loop '{loop.Name}'");
                actions.Add(HuntLine(hunt, loop, Copies(need, item), string.Empty, need > 1) + EvilAct(hunt.Droppers.Select(d => d.MonsterId)));
                held[item] = need;
                return;
            }
            Walk(hunt.Lairs.Select(l => l.Room).ToList(), Droppers(hunt));
            QuestHuntLair first = hunt.Lairs.FirstOrDefault(l => l.Room == at) ?? hunt.Lairs[0];
            bool stands = hunt.Lairs.All(l => l.Placed);
            string words = first.Summon is { Length: > 0 } summon ? $", brought by `{summon}`" : string.Empty;
            string fight = stands && hunt.BestDropPercent >= 100
                ? $"kill {Droppers(hunt)} for {Copies(need, item)} ({first.Room}{words}; it drops it every time)"
                : HuntLine(hunt, null, Copies(need, item), words, need > 1);
            actions.Add(fight + EvilAct(hunt.Droppers.Select(d => d.MonsterId)));
            held[item] = need;
        }

        // A hunt has somewhere to go: lairs in reach, or a loop made for farming its item.
        bool HasGround(QuestKeyHunt? hunt) =>
            hunt is not null && (hunt.Lairs.Count > 0 || (at is RoomKey from && FarmLoopFor(hunt, from, paper) is not null));

        // A hand-over whose own line sends the character somewhere: the walks after it
        // start from where it lands.
        string Carried(QuestItemSource give)
        {
            if (give.LandsIn is not RoomKey landing) return string.Empty;
            at = landing;
            return $", which carries the character to {landing}";
        }

        // Lays out getting an item until need copies are held, by the sources a run takes
        // in the order it takes them (ChooseSource). False when nothing supplies it.
        bool Fetch(int item, int need, string forWhat, int depth)
        {
            for (int guard = 0; Held(item) < need && guard < 64; guard++)
            {
                int more = need - Held(item);
                IReadOnlyList<QuestItemSource> gives = plan.QuestGives.TryGetValue(item, out IReadOnlyList<QuestItemSource>? listed)
                    ? listed : Array.Empty<QuestItemSource>();
                List<QuestItemSource> own = gives.Where(g => g.Kind == QuestItemSourceKind.QuestGive).ToList();
                if (own.FirstOrDefault(g => g.Takes.All(t => Held(t.Item) >= t.Count)) is { } give)
                {
                    Walk(new[] { give.Room }, give.Label);
                    actions.Add($"get {ItemName(item)}: {give.Command} ({give.Room})" + Carried(give));
                    foreach ((int taken, int count) in give.Takes)
                    {
                        handIns.Add(string.Create(CultureInfo.InvariantCulture, $"{count} {ItemName(taken)} ({give.Command})"));
                        handInIds.Add(taken);
                        held[taken] = Held(taken) - count;
                    }
                    held[item] = Held(item) + 1;
                    continue;
                }
                if (_p.ShopOffers(item).Where(o => o.PriceCopper is not null).MinBy(o => o.PriceCopper) is { } shop)
                {
                    Walk(new[] { shop.Room }, shop.Label);
                    long price = shop.PriceCopper!.Value;
                    buys[item] = Math.Max(buys.GetValueOrDefault(item), price);
                    spend += price * more;
                    purchases.Add(string.Create(CultureInfo.InvariantCulture,
                        $"{more} {ItemName(item)} at {shop.Label} ({shop.Room}) for {price} copper{(more > 1 ? " each" : string.Empty)}"));
                    actions.Add($"buy {Copies(more, item)} at {shop.Label} ({shop.Room})");
                    held[item] = need;
                    continue;
                }
                List<QuestItemSource> kills = gives.Where(g => g.Kind == QuestItemSourceKind.Kill).ToList();
                List<QuestItemSource> openKills = kills.Where(k => KillRefusal(k, atStage, Held) is null).ToList();
                if (openKills.Count > 0)
                {
                    // One fight hands over everything its line gives, so the next item it
                    // covers is already held when its turn comes.
                    QuestItemSource kill = openKills[0];
                    Walk(openKills.Select(k => k.Room).Distinct().ToList(), kill.Label);
                    IReadOnlyList<int> hands = kill.Kill!.Hands(Held);
                    string brought = kill.Summon is { Length: > 0 } summon ? $", brought by `{summon}`" : string.Empty;
                    actions.Add($"kill {kill.Label} for {string.Join(", ", hands.Distinct().Select(ItemName))} ({at ?? kill.Room}{brought})"
                        + EvilAct(kill.Kill.Monsters));
                    foreach (int got in hands) held[got] = Held(got) + 1;
                    if (!hands.Contains(item)) held[item] = Held(item) + 1;
                    continue;
                }

                QuestKeyHunt? hunt = at is RoomKey from ? _p.ItemHunt(item, need, from, paper) : null;
                if (hunt is { Lairs.Count: > 0 } && hunt.Lairs.All(l => l.Placed && l.Droppers >= 1.0))
                {
                    Hunt(hunt, item, need);
                    continue;
                }
                List<QuestItemSource> elsewhere = _p.ItemGives(item).ToList();
                List<QuestItemSource> free = elsewhere.Where(g => !g.Takes.Any()).ToList();
                if (free.Count > 0)
                {
                    Walk(free.Select(g => g.Room).Distinct().ToList(), free[0].Label);
                    QuestItemSource from0 = free.FirstOrDefault(g => g.Room == at) ?? free[0];
                    actions.Add($"get {Copies(more, item)}: {from0.Command} ({from0.Room})");
                    held[item] = need;
                    continue;
                }
                QuestItemSource? trade = own.Concat(elsewhere).FirstOrDefault(g => g.Takes.Any());
                if (trade is not null && depth < MaxFetchDepth)
                {
                    // Everything the trade takes, for every copy wanted.
                    foreach ((int taken, int count) in trade.Takes)
                        if (!Fetch(taken, count * more, trade.Command, depth + 1)) return false;
                    Walk(new[] { trade.Room }, trade.Label);
                    actions.Add($"get {Copies(more, item)}: {trade.Command} ({trade.Room})" + Carried(trade));
                    foreach ((int taken, int count) in trade.Takes)
                    {
                        handIns.Add(string.Create(CultureInfo.InvariantCulture, $"{count * more} {ItemName(taken)} ({trade.Command})"));
                        handInIds.Add(taken);
                        held[taken] = Held(taken) - count * more;
                    }
                    held[item] = need;
                    continue;
                }
                if (hunt is not null && HasGround(hunt))
                {
                    Hunt(hunt, item, need);
                    continue;
                }
                // Its droppers are somewhere no walk leads as things stand: the walk to
                // them is laid out (what it needs allowed or fetched), and the hunt
                // planned again from where that leaves the character.
                if (hunt is { Beyond.Count: > 0 } far && at is RoomKey stood && !far.Beyond.Contains(stood))
                {
                    int pauses = unsupported.Count;
                    Walk(far.Beyond, Droppers(far));
                    // A teleport the walk asks the player to allow is no stop.
                    bool laidOut = unsupported.Skip(pauses).All(IsTeleportOffer);
                    if (laidOut && at is RoomKey there && far.Beyond.Contains(there)
                        && _p.ItemHunt(item, need, there, paper) is { Lairs.Count: > 0 } near)
                    {
                        Hunt(near, item, need);
                        continue;
                    }
                    // The walk's own line under the pauses says what is in the way.
                    if (laidOut)
                        unsupported.Add($"no way as things stand to where {Droppers(far)} can be hunted for {ItemName(item)}, which {forWhat} needs");
                    return false;
                }

                string why = kills.Count > 0
                    ? $"{KillRefusal(kills[0], atStage, Held)}, which {forWhat} needs"
                    : hunt is not null
                        ? $"no way as things stand to where {Droppers(hunt)} can be hunted for {ItemName(item)}, which {forWhat} needs"
                        : $"{NoSource} for {ItemName(item)}, which {forWhat} needs ({NoSourceWhy(item, plan.Flag)})";
                unsupported.Add(why);
                firstProblem ??= why;
                return false;
            }
            return true;
        }

        for (int guard = 0; atStage < plan.CompleteValue && guard < 400; guard++)
        {
            QuestRunNext next = QuestRunPlanner.Next(plan, atStage, Held);
            if (next.Step is not { } step)
            {
                string problem = next.Problem ?? "no step to run";
                unsupported.Add(problem);
                actions.Add(problem);
                firstProblem ??= problem;
                if (next.Blocked is not { } blocked || blocked.SetsValue <= atStage) break;
                atStage = blocked.SetsValue;
                continue;
            }

            if (step.Choices is { } ways)
            {
                QuestRunStep? way;
                if (step.PlayersChoice)
                {
                    string? key = picked.TryGetValue(step.SetsValue, out string? chosen) && ways.Any(w => w.ChoiceKey == chosen)
                        ? chosen : null;
                    // Only the ways this character has a way to are theirs to pick from.
                    IReadOnlyList<QuestRunStep> open = key is null ? WaysWithAWay(ways, at, paper) : ways;
                    if (open.Count == 1)
                    {
                        way = open[0];
                        foreach (QuestRunStep shut in ways.Where(w => w != way))
                            actions.Add(string.Create(CultureInfo.InvariantCulture,
                                $"the step to {step.SetsValue} is done the one way this character has a way to; not {shut.Text}"));
                    }
                    else
                    {
                        choices.Add(new QuestRunChoice(step.SetsValue,
                            open.Select(w => new QuestRunChoiceOption(w.ChoiceKey, w.Outcome.Length > 0 ? $"{w.Text}: {w.Outcome}" : w.Text)).ToList(),
                            key));
                        way = key is null ? null : ways.First(w => w.ChoiceKey == key);
                    }
                    if (way is null)
                    {
                        unsupported.Add(string.Create(CultureInfo.InvariantCulture,
                            $"the step to {step.SetsValue} can be done {open.Count} ways that hand over different things: pick one before Start, or the run pauses there and asks"));
                        actions.Add("your choice: "
                            + string.Join(" | ", open.Select(w => w.Outcome.Length > 0 ? $"{w.Text} [{w.Outcome}]" : w.Text)));
                        atStage = step.SetsValue;
                        continue;
                    }
                }
                else
                    way = at is RoomKey here ? ways.MinBy(w => Nearest(here, w.Rooms, paper)?.Steps ?? int.MaxValue)! : ways[0];
                step = way;
            }

            bool heldASet = step.NeedsOneOf is { } sets && sets.Any(set => set.All(i => Held(i) > 0));
            if (!heldASet)
                foreach (int item in step.NeedsItems)
                    Fetch(item, step.Need(item), step.Text, 0);

            Walk(step.Rooms, step.Text);
            string brought = step.Summon is { Length: > 0 } summon ? $" (brought by `{summon}`)" : string.Empty;
            string lands = step.LandsIn is RoomKey carried ? $", which carries the character to {carried}" : string.Empty;
            actions.Add(step.Kind == QuestRunStepKind.Kill ? step.Text + brought + EvilAct(step.Monsters) : step.Text + lands);
            foreach (int item in step.TakesItems)
            {
                handIns.Add(string.Create(CultureInfo.InvariantCulture, $"{step.Need(item)} {ItemName(item)} ({step.Text})"));
                handInIds.Add(item);
                held[item] = Held(item) - step.Need(item);
            }
            foreach (int item in step.GivesItems) held[item] = Held(item) + 1;
            // The step's own line can carry the character off: the walks after it start there.
            if (step.LandsIn is RoomKey landed && at is not null) at = landed;
            atStage = step.SetsValue;
        }

        if (stage >= plan.CompleteValue) firstProblem = $"flag {plan.Flag} is already at {stage}: the quest is complete";
        QuestRunPreview preview = new(plan.Flag, plan.Step, plan.QuestName, firstProblem is null, firstProblem,
            actions, handIns, purchases, unsupported)
        {
            Teleports = teleports, Stage = stage, Choices = choices, EvilActs = evilActs.ToList(),
        };
        return new Disclosure(preview, buys, handInIds, routeItems, spend);
    }

    // ----- Words ----------------------------------------------------------------------------------

    private void Publish()
    {
        string objective = _step is { } s && _plan is { } p
            ? string.Create(CultureInfo.InvariantCulture, $"{s.Text} ({p.Flag}: {_stepFrom?.ToString(CultureInfo.InvariantCulture) ?? "?"} → {s.SetsValue})")
            : string.Empty;
        string progress = _stage is int stage && _plan is { } plan
            ? string.Create(CultureInfo.InvariantCulture, $"{plan.Flag} = {stage}")
            : string.Empty;
        bool showsReason = _state is QuestRunState.Paused or QuestRunState.Stopped or QuestRunState.Failed or QuestRunState.Idle;
        Status = new QuestRunStatus(
            _state, _plan?.Flag ?? 0, _plan?.Step ?? 0, _plan?.QuestName ?? _target?.Name ?? string.Empty,
            objective, _action, progress, _lastReading is { } r ? r.SourceText : "none",
            showsReason ? _reason : null, _phase);
        StatusChanged?.Invoke();
    }

    private string ItemName(int id) => _p.ItemName(id) ?? string.Create(CultureInfo.InvariantCulture, $"item #{id}");

    private string ItemText(int id) =>
        _p.ShopOffers(id).Where(o => o.PriceCopper is not null).MinBy(o => o.PriceCopper) is { } shop
            ? string.Create(CultureInfo.InvariantCulture, $"{ItemName(id)} ({shop.PriceCopper} copper at {shop.Label})")
            : ItemName(id);

    // The step's action in a few words, without its rooms: "kill pharaoh rastep", "ask seeress return".
    private string Doing(QuestRunStep step) => step.Kind == QuestRunStepKind.Kill
        ? "kill " + MonsterNames(step).ToLowerInvariant()
        : step.Command ?? step.Text;

    private string MonsterNames(QuestRunStep step) =>
        string.Join(" or ", step.Monsters.Select(m => _p.GameData.FindNameByNumber("Monsters", m)
            ?? string.Create(CultureInfo.InvariantCulture, $"monster #{m}")).Distinct());

    // Monsters.Align 0 (Good) or 4 (Lawful Good): attacking one is an evil act
    // (GAME_MECHANICS "How your alignment moves during play").
    private bool IsGoodMonster(int id) =>
        _p.GameData.FindRowByNumber("Monsters", id) is { } row
        && row.TryGetProperty("Align", out Services.GameValue align)
        && align.ValueKind == System.Text.Json.JsonValueKind.Number
        && align.TryGetInt32(out int value) && value is 0 or 4;

    // A value from the guide (Stock without sys-god powers: what Quest Status has on
    // record) is never below what the quest's card showed reached when the run began
    // (user, 2026-12-03: a Stock run starts from the guide).
    private static QuestFlagReading WithGuide(QuestFlagReading reading, int guideStage) =>
        reading.Source == QuestFlagReadSource.Guide && guideStage > reading.Stage
            ? reading with { Kind = QuestFlagReadKind.Granted, Value = guideStage }
            : reading;

    private static string NoReading(int flag) =>
        string.Create(CultureInfo.InvariantCulture, $"no current reading of flag {flag} from the server");

    private string WentDown(int prior, int now) =>
        string.Create(CultureInfo.InvariantCulture,
            $"flag {_plan?.Flag} went down from {prior} to {now}: contradictory progress, the run won't guess");

    private static string Join(IReadOnlyList<string> items) => items.Count == 0 ? "none" : string.Join("; ", items);
}
