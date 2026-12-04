using System.Globalization;
using MudPlay.Game.Calculators;
using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// Carries one selected flag quest through its steps, from the Start button only.
//
// Every decision starts from a fresh reading of the quest flag (QuestFlagSyncManager
// through QuestRunPorts.ReadFresh): `abil` on Paradigm and Anomaly, the god dump on Stock
// with sys-god powers. The step to work is the first whose value is above the stage read,
// and a step counts as done only when a later read shows the flag moved. A death seen,
// experience or an item arriving proves nothing — kill credit is presence in the room at
// the death, and only the flag says whether this character got it. On Stock without
// sys-god powers nothing reads the flag: the guide (the quest's card) is the reading, and
// the quest's own responses (StockQuestResponseWatcher) and a hand-in that took its items
// move it on (user, 2026-12-03).
//
// The run drives the client's own services and nothing of its own: the walker (whose
// path-item engines get what a step needs on the way: a hand-over, a shop, a summon),
// Auto-Lair for an item only monsters in several lairs drop, the combat engine's @kill
// retarget. It never sends a command while the character is busy staying alive, never
// touches a walk another engine started, and Stop or Pause ends only its own walk, hunt
// and timers.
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
    // A hand-over's item to arrive.
    public TimeSpan ItemWindow { get; set; } = TimeSpan.FromSeconds(6);
    public TimeSpan InventoryWindow { get; set; } = TimeSpan.FromSeconds(6);
    public int MaxStepTries { get; set; } = 2;
    public int MaxGatherTries { get; set; } = 2;
    public int MaxReadTries { get; set; } = 2;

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
    // Set while the run itself is starting or stopping a walk: the walker raises Stopped
    // for the walk it supersedes, and that churn is ours, not someone taking over.
    private bool _drivingWalker;

    private readonly Dictionary<int, int> _stepTries = new();
    private readonly Dictionary<int, int> _gatherTries = new();
    // Items whose tries were fights (a kill source), for the pause that ends them.
    private readonly HashSet<int> _gatherByKill = new();

    // The farm under way (Farm): the item, the copies wanted and the engine farming it.
    private QuestRunHunt? _hunting;
    // The room whose only way in is shut by items the run is getting before it walks
    // there, and those items with the copies wanted (TravelTo): they ride on the walk's
    // fetch order, which has the party counted and the spares handed out. Kept until the
    // walk arrives, so a copy for each member is got even once the way opens for the
    // character with one in hand.
    private (RoomKey To, Dictionary<int, int> Items)? _gates;
    // Gate items asked for since the last walk set off: one asked for again before any
    // walk is a way that needs itself (the giver of the item behind the item's own gate).
    private readonly HashSet<int> _gateChain = new();
    // When the run's own reading first showed the flag at its value now: a guide's wait
    // ahead of the next step counts from then (QuestRunPlan.Waits). Null when the run
    // found the flag already there.
    private DateTimeOffset? _reachedAt;
    // The steps whose guide wait the run has waited out in full, by the value they set.
    private readonly HashSet<int> _waited = new();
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
    // The flag value the quest's card showed reached at Start (QuestSectionViewModel.GuideStage).
    private int _guideStage;
    // The player agreed at Start to the evil acts the preview named (QuestRunPreview.EvilActs).
    private bool _evilAgreed;
    // Evil warnings this run switched off: the game's refusal showed them on, so on is
    // how the run leaves them when it ends.
    private bool _warningsOffByRun;

    // What Start disclosed: a run hands over only these.
    private readonly HashSet<int> _disclosedHandIns = new();
    private bool _disclosed;
    // The ways the player picked before Start for the steps that are theirs to choose
    // (QuestRunStep.PlayersChoice), by the value the step sets.
    private readonly Dictionary<int, string> _choices = new();
    // Whether the room stood in has had its summoning words, for a kill step's monster.
    private bool _stepSummoned;

    public QuestRunner(QuestRunPorts ports)
    {
        _p = ports ?? throw new ArgumentNullException(nameof(ports));
    }

    public QuestRunStatus Status { get; private set; } = QuestRunStatus.Idle;

    public event Action? StatusChanged;

    private bool Active => _state is QuestRunState.Starting or QuestRunState.Running or QuestRunState.Paused;

    // ----- Preview ---------------------------------------------------------------

    // What a run of the quest would do from the flag's value read now. Nothing is sent
    // but the read itself.
    // A fault laying it out (bad game data, a bug) is a preview that can't start, never a
    // throw into the button that asked.
    public async Task<QuestRunPreview> PreviewAsync(int flag, int step, CancellationToken ct = default,
        IReadOnlyDictionary<int, string>? choices = null, int guideStage = 0)
    {
        try { return await LayOutAsync(flag, step, ct, choices, guideStage).ConfigureAwait(true); }
        catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
        {
            _p.Log?.Error(LogCategory, $"Quest run preview fault for flag {flag} step {step}: {ex}");
            return new(flag, step, string.Empty, false, $"the run couldn't be laid out ({ex.GetType().Name}: {ex.Message}); see the program log", [], [], []);
        }
    }

    private async Task<QuestRunPreview> LayOutAsync(int flag, int step, CancellationToken ct,
        IReadOnlyDictionary<int, string>? choices, int guideStage)
    {
        await LearnAlignmentAsync().ConfigureAwait(true);
        (QuestRunTarget? target, QuestRunPlan? plan, string? cannot) = Prepare(flag, step);
        if (cannot is not null || plan is null)
            return new(flag, step, target?.Name ?? string.Empty, false, cannot, [], [], []);

        QuestFlagReading reading = WithGuide(await _p.ReadFresh(flag, ct).ConfigureAwait(true), guideStage);
        if (!reading.IsKnown)
            return new(flag, step, plan.QuestName, false, NoReading(flag), [], [], []);
        return Disclose(plan, reading.Stage, choices ?? NoChoices).Preview;
    }

    // The same preview from a value already read (QuestRunPreview.Stage), laid out again
    // as the player picks a way for a step that is theirs to choose. Sends nothing.
    public QuestRunPreview PreviewAt(int flag, int step, int stage, IReadOnlyDictionary<int, string>? choices = null)
    {
        try
        {
            (QuestRunTarget? target, QuestRunPlan? plan, string? cannot) = Prepare(flag, step);
            return cannot is not null || plan is null
                ? new(flag, step, target?.Name ?? string.Empty, false, cannot, [], [], [])
                : Disclose(plan, stage, choices ?? NoChoices).Preview;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _p.Log?.Error(LogCategory, $"Quest run preview fault for flag {flag} step {step}: {ex}");
            return new(flag, step, string.Empty, false, $"the run couldn't be laid out ({ex.GetType().Name}: {ex.Message}); see the program log", [], [], []);
        }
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

    private static readonly IReadOnlyDictionary<int, string> NoChoices = new Dictionary<int, string>();

    // ----- Control -------------------------------------------------------------------

    // choices are the ways the player picked on the preview for the steps that are theirs
    // to choose (QuestRunChoice), by step value. The run's walks use the teleports
    // Settings → Teleports allows automatic walks, and no others.
    public Task StartAsync(int flag, int step,
        IReadOnlyDictionary<int, string>? choices = null, bool evilActsAgreed = false, int guideStage = 0) =>
        Guarded(() => BeginRunAsync(flag, step, choices, evilActsAgreed, guideStage), "starting the run");

    private async Task BeginRunAsync(int flag, int step,
        IReadOnlyDictionary<int, string>? choices, bool evilActsAgreed, int guideStage)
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
            + (_choices.Count == 0 ? string.Empty
                : "; ways picked: " + string.Join(", ", _choices.Select(c => string.Create(CultureInfo.InvariantCulture, $"to {c.Key} by {c.Value}"))))
            + ".");
        Publish();

        int tick = _tick;
        QuestFlagReading reading = await ReadAsync(flag).ConfigureAwait(true);
        if (tick != _tick) return;
        Advance(reading);
    }

    // What the run may hand over, fixed from the first known reading (normally Start's;
    // a Resume's when Start's read never came back).
    private void DiscloseOnce(QuestRunPlan plan, int stage)
    {
        if (_disclosed) return;
        _disclosed = true;
        Disclosure d = Disclose(plan, stage, _choices);
        _disclosedHandIns.UnionWith(d.HandIns);
        if (d.Preview.HandIns.Count > 0)
            _p.Log?.Info(LogCategory, "Disclosed hand-ins: " + Join(d.Preview.HandIns) + ".");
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

        // Every step and fetch gets a fresh set of tries.
        _stepTries.Clear();
        _gatherTries.Clear();
        _gatherByKill.Clear();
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
    public void RevalidateAfterReconnect() => _ = Guarded(RevalidateAsync, "revalidating");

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
        if (_hunting is { } hunt && hunt.Item == itemId) return hunt.Count;
        if (_gates is { } gates && gates.Items.TryGetValue(itemId, out int gateCopies)) return gateCopies;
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

    // State, plan position, last reading and tries in one line, for the bug report.
    public string Describe()
    {
        if (_state == QuestRunState.Idle && _plan is null) return _reason is null ? "idle" : $"idle — {_reason}";
        string reading = _lastReading is { } r
            ? $"flag {r.Flag} = {r.Stage} ({r.SourceText}, {r.At:HH:mm:ss})"
            : "no reading yet";
        string step = _step is { } s
            ? $"; step {s.Text} (tries {_stepTries.GetValueOrDefault(s.SetsValue)}/{MaxStepTries})"
            : string.Empty;
        string walk = _walkTarget is { } w ? $"; walking to {w}" : string.Empty;
        string gather = _gathering is { } g
            ? g.Kind == QuestItemSourceKind.Kill
                ? $"; killing {g.Label} ({g.Room}) for {ItemName(g.ItemId)} (fights {_gatherTries.GetValueOrDefault(g.ItemId)}/{MaxGatherTries})"
                : $"; getting {ItemName(g.ItemId)} from {g.Label} ({g.Room})"
            : string.Empty;
        string hunting = _hunting is { } h
            ? $"; farming {HuntWhat(h)} {HuntPlace(h)}"
            : string.Empty;
        string gates = _gates is { } gw
            ? $"; the way to {gw.To} wants " + string.Join(", ", gw.Items.Select(kv =>
                string.Create(CultureInfo.InvariantCulture, $"{ItemName(kv.Key)} {_p.CarriedCount(kv.Key)}/{kv.Value}")))
            : string.Empty;
        string waits = _plan is { Waits.Count: > 0 } wp
            ? "; guide waits: " + string.Join(", ", wp.Waits.Select(w =>
                string.Create(CultureInfo.InvariantCulture, $"before {w.Key} {w.Value.TotalMinutes:0.#} min")))
              + (_reachedAt is { } at ? $" (flag at its value since {at:HH:mm:ss})" : string.Empty)
            : string.Empty;
        string reason = _reason is null ? string.Empty : $"; reason: {_reason}";
        string reval = _needsRevalidation ? "; needs revalidation" : string.Empty;
        string ways = _choices.Count == 0 ? string.Empty
            : "; ways picked: " + string.Join(", ", _choices.Select(c => string.Create(CultureInfo.InvariantCulture, $"to {c.Key} by {c.Value}")));
        return $"{_state}/{_phase} — {_plan?.QuestName} (flag {_plan?.Flag}, step {_plan?.Step}, complete at {_plan?.CompleteValue}); "
            + reading + step + walk + gather + hunting + gates + waits + ways + reval + reason;
    }

    // ----- Lifecycle inputs (UI thread) -----------------------------------------------

    public void OnWalkEvent(WalkEvent e) => Guarded(() => OnWalkEventCore(e), "following the walk");

    private void OnWalkEventCore(WalkEvent e)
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

    // A whole `i` was read: the only pack a decision about a hand-in may rest on.
    public void OnFullInventoryParsed() => Guarded(() => OnFullInventoryParsedCore(), "reading the pack");

    private void OnFullInventoryParsedCore()
    {
        if (!Active || _onInventory is not { } then) return;
        _onInventory = null;
        _tick++;
        then();
    }

    public void OnInventoryChanged() => Guarded(() => OnInventoryChangedCore(), "reading the pack");

    private void OnInventoryChangedCore()
    {
        if (!Active || _onInventory is not null) return;
        // The hunted item came: Auto-Lair's hunt is over, and the step looks again at what
        // it still needs.
        if (_hunting is { Item: > 0 } hunt && _p.CarriedCount(hunt.Item) >= hunt.Count)
        {
            _tick++;
            _p.Log?.Info(LogCategory, $"Got {ItemName(hunt.Item)}: ending the farm {HuntPlace(hunt)}.");
            EndHunt($"{ItemName(hunt.Item)} is carried");
            if (_step is { } step) Begin(step);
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
        string item = ItemName(g.ItemId);
        _p.Log?.Info(LogCategory, _gatherSent ? $"Got {item} from {g.Label}."
            : g.Kind == QuestItemSourceKind.Kill ? $"Got {item}: {g.Label} died before the fight was the run's to start, and {item} is in the pack."
            : $"{item} is in the pack before the run asked {g.Label} for it.");
        _gathering = null;
        // It came: the next copy, if the step takes more, starts with its own tries.
        _gatherTries.Remove(g.ItemId);
        _tick++;
        DropOwnWalk($"{item} is carried");
        if (_step is { } step) Begin(step);
        return true;
    }

    // The game refused the attack the run has just asked for. A good or lawful good monster
    // is an evil act to attack, refused while the character's evil warnings are on
    // (GAME_MECHANICS "How your alignment moves during play"). With the player's agreement
    // at Start (the preview named the act; user, 2026-12-03) the run switches them off and
    // asks for the same fight again; the refusal is what shows they were on, so the run
    // switches them back on when it ends (RestoreWarnings). Without it, or refused again,
    // or for a reason no setting changes, it pauses with the game's own line.
    public void OnAttackRefused(string line) => Guarded(() => OnAttackRefusedCore(line), "answering a refused attack");

    private void OnAttackRefusedCore(string line)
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

    public void OnPlayerDied() => Guarded(() => OnPlayerDiedCore(), "handling a death");

    private void OnPlayerDiedCore()
    {
        if (!Active) return;
        StopRun("the character died");
    }

    public void OnDisconnected() => Guarded(() => OnDisconnectedCore(), "handling a disconnect");

    private void OnDisconnectedCore()
    {
        if (Active) NeedRevalidation("disconnected — reconnect, revalidate, then Resume");
    }

    // A profile load, realm or game-data change. The same character loaded again (a
    // reconnect does that) is no change; the flag authority's reset holds the run then.
    public void OnIdentityChanged() => Guarded(() => OnIdentityChangedCore(), "handling a character change");

    private void OnIdentityChangedCore()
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
            target.ClassId, target.RaceId, _p.EvilPoints()) with { Waits = _p.GuideWaits(target.Quest) };
        return plan.Unsupported is { } unsupported ? (target, plan, unsupported) : (target, plan, null);
    }

    private void ReadThenAdvance() => _ = Guarded(ReadThenAdvanceAsync, "reading the flag");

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
        if (plan.Waits.TryGetValue(step.SetsValue, out TimeSpan wait) && WaitLeft(step, wait, tries) is { } left)
        {
            HoldFor(step, wait, left);
            return;
        }
        Begin(step);
    }

    // How much of the guide's wait ahead of a step is still to run, or null when none:
    // counted from the run's own reading of the flag at the value before it. A flag the
    // run found already there has an unknown start: the step is tried, and a try that
    // didn't move the flag waits the whole of it before the next (Morukai's unseen spell,
    // user, 2026-12-04).
    private TimeSpan? WaitLeft(QuestRunStep step, TimeSpan wait, int tries)
    {
        if (_waited.Contains(step.SetsValue)) return null;
        if (_reachedAt is { } since)
        {
            TimeSpan left = since + wait - _p.Now();
            return left > TimeSpan.Zero ? left : null;
        }
        return tries > 0 ? wait : null;
    }

    // A wait cut short by a pause is waited again from the start on Resume.
    private void HoldFor(QuestRunStep step, TimeSpan wait, TimeSpan left)
    {
        _phase = QuestRunPhase.Waiting;
        _action = string.Create(CultureInfo.InvariantCulture,
            $"waiting {Math.Ceiling(left.TotalMinutes):0} min before {Doing(step)}: the guide says to wait {wait.TotalMinutes:0.#} min after the step before it");
        _p.Log?.Info(LogCategory, $"The quest's guide says to wait {wait.TotalMinutes:0.#} min before \"{Doing(step)}\": "
            + string.Create(CultureInfo.InvariantCulture, $"holding the run {left.TotalMinutes:0.#} min, then reading the flag again."));
        Publish();
        Arm(left, () =>
        {
            _waited.Add(step.SetsValue);
            ReadThenAdvance();
        });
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
            IReadOnlyList<QuestRunStep> open = WaysWithAWay(ways, _p.CurrentRoom());
            return open.Count == 1 ? open[0] : null;
        }
        RoomKey? here = _p.CurrentRoom();
        return ways
            .Select(w => (Way: w, Steps: here is RoomKey h ? Nearest(h, w.Rooms)?.Steps : null))
            .OrderBy(w => w.Steps ?? int.MaxValue)
            .First().Way;
    }

    // The ways of a step this character has some way to. A way with none is not theirs
    // to pick: Blood Champ's chalice goes to the bishop or to the greasy thief, and the
    // door of the bishop's chapel is shut to a character evil enough for the thief to
    // take it. All of them when none has a way, so the pause is about a walk.
    private IReadOnlyList<QuestRunStep> WaysWithAWay(IReadOnlyList<QuestRunStep> ways, RoomKey? from)
    {
        if (from is not RoomKey here) return ways;
        List<QuestRunStep> open = ways.Where(w => w.Rooms.Count == 0 || Nearest(here, w.Rooms) is not null).ToList();
        return open.Count > 0 ? open : ways;
    }

    private void Begin(QuestRunStep step)
    {
        _step = step;
        _stepFrom = _stage;
        if (_plan is { } plan) _p.ExpectResponse(plan.Flag, step.SetsValue);
        _stepSummoned = false;
        if (_p.CurrentRoom() is RoomKey here && KillCircuit(step, here) is { Count: > 0 } circuit)
        {
            Farm(new QuestRunHunt(0, 0, null, Array.Empty<RoomKey>(), $"quest run: kill {MonsterNames(step).ToLowerInvariant()}")
            {
                Circuit = circuit, UntilStage = KillRunEnd(_plan!, step, _stage ?? 0, _p.CarriedCount), Monsters = step.Monsters,
            });
            return;
        }
        if (step.NeedsOneOf is { } sets && sets.Any(set => set.All(i => _p.CarriedCount(i) > 0)))
        {
            TravelTo(step.Rooms, () => Act(step), to => $"{to} for \"{Doing(step)}\"");
            return;
        }
        Dictionary<int, int> onTheWay = new();
        foreach (int item in step.NeedsItems)
        {
            int need = step.Need(item);
            if (_p.CarriedCount(item) >= need) continue;
            if (!GetOrFetch(item, need, onTheWay)) return;
        }
        _phase = onTheWay.Count > 0 ? QuestRunPhase.Gathering : QuestRunPhase.Traveling;
        if (onTheWay.Count > 0)
            _p.Log?.Info(LogCategory, $"Getting {string.Join(", ", onTheWay.Keys.Select(ItemName))} on the walk to \"{Doing(step)}\".");
        TravelTo(step.Rooms, () =>
        {
            if (onTheWay.Count > 0 && onTheWay.Any(kv => _p.CarriedCount(kv.Key) < kv.Value)) AfterFetch(onTheWay, $"\"{Doing(step)}\"");
            else Act(step);
        }, to => $"{to} for \"{Doing(step)}\"", onTheWay);
    }

    // ----- Gathering -----------------------------------------------------------------------

    // A trade of the quest's own that takes another item is followed this deep.
    private const int MaxFetchDepth = 3;

    // How the run comes by an item a step needs (count copies in all). The quest's own
    // lines come first: an NPC's or a room's hand-over, or a monster's death the quest's
    // script runs (QuestRunPlan.QuestGives), which only the quest knows. An item only
    // monsters drop, whose droppers lair somewhere, is hunted with Auto-Lair over those
    // lairs until it is carried (user, 2026-12-03). Anything else is left to the walk,
    // which gets it the way any walk of the client's gets an item: a free hand-over, a
    // shop (with a bank run when the purse is short), a summon, or, with the player's
    // leave, a hunt (the path-item engines). True when it is left to the walk (added to
    // onTheWay); false when the run is getting it itself, or has paused, and comes back
    // to Begin.
    private bool GetOrFetch(int item, int count, Dictionary<int, int> onTheWay, int depth = 0)
    {
        string name = ItemName(item);
        int tries = _gatherTries.GetValueOrDefault(item);
        if (tries >= MaxGatherTries)
        {
            Pause(_gatherByKill.Contains(item)
                ? string.Create(CultureInfo.InvariantCulture,
                    $"{tries} fight(s) for {name} ended without it in the pack (not credited with the kill, or the death's line didn't run for this character)")
                : string.Create(CultureInfo.InvariantCulture, $"couldn't get {name} after {tries} tries"));
            return false;
        }

        if (OwnSource(item, out string? refused) is { } own)
        {
            foreach ((int taken, int wanted) in own.Takes)
            {
                if (_p.CarriedCount(taken) >= wanted) continue;
                if (depth >= MaxFetchDepth)
                {
                    Pause($"{name} comes from {own.Label} for {wanted} {ItemName(taken)}, a trade too many deep for a run: bring {name} yourself and Resume");
                    return false;
                }
                // What the trade takes is got first, by the same rules, on the walk to the trade.
                _p.Log?.Info(LogCategory, $"{name} comes from {own.Label} for {wanted} {ItemName(taken)}: getting that first.");
                Dictionary<int, int> forTrade = new();
                if (!GetOrFetch(taken, wanted, forTrade, depth + 1)) return false;
                _phase = QuestRunPhase.Gathering;
                TravelTo(new[] { own.Room }, () => AfterFetch(forTrade, $"the trade at {own.Label}"),
                    to => $"{own.Label} ({to}) for {name}", forTrade);
                return false;
            }
            GatherOwn(own);
            return false;
        }
        if (!_p.HasCertainSource(item) && HuntFor(item, count) is { } hunt)
        {
            Farm(hunt);
            return false;
        }
        if (refused is not null && !_p.HasCertainSource(item))
        {
            Pause(refused);
            return false;
        }
        onTheWay[item] = count;
        return true;
    }

    // A walk that was to get items on its way has arrived: what didn't come is the
    // player's to bring, since the client's own engines found no way to it (or the player
    // said no to a hunt for it). Otherwise the step starts again from what is held.
    private void AfterFetch(IReadOnlyDictionary<int, int> fetched, string forWhat)
    {
        List<int> missing = fetched.Where(kv => _p.CarriedCount(kv.Key) < kv.Value).Select(kv => kv.Key).ToList();
        if (missing.Count > 0)
        {
            Pause($"{string.Join(", ", missing.Select(ItemName))} for {forWhat} didn't come on the way "
                + "(no hand-over, shop or summon the client could reach, or a hunt not agreed to): bring it, then Resume");
            return;
        }
        if (_step is { } step) Begin(step);
    }

    // The nearest hand-over of the quest's own for an item: one that asks nothing, or a
    // trade the plan disclosed; else a monster whose death runs a line of the quest that
    // hands it over, while that line runs at the flag's value now and nothing carried
    // stops it before the item (KillRefusal). Null when the quest hands it over no way
    // now, with refused saying why when its only way is such a death.
    private QuestItemSource? OwnSource(int item, out string? refused)
    {
        refused = null;
        IReadOnlyList<QuestItemSource> gives = _plan!.QuestGives.TryGetValue(item, out IReadOnlyList<QuestItemSource>? listed)
            ? listed : Array.Empty<QuestItemSource>();
        RoomKey? here = _p.CurrentRoom();
        QuestItemSource Nearest(List<QuestItemSource> of) =>
            here is RoomKey h && this.Nearest(h, of.Select(c => c.Room).Distinct().ToList()) is { } near
                ? of.First(c => c.Room == near.Room)
                : of[0];

        List<QuestItemSource> own = gives.Where(g => g.Kind == QuestItemSourceKind.QuestGive
            && (!g.Takes.Any() || g.Takes.All(t => _disclosedHandIns.Contains(t.Item)))).ToList();
        if (own.Count > 0) return Nearest(own);

        List<QuestItemSource> kills = gives.Where(g => g.Kind == QuestItemSourceKind.Kill).ToList();
        List<QuestItemSource> open = kills.Where(k => KillRefusal(k, _stage ?? 0, _p.CarriedCount) is null).ToList();
        if (open.Count > 0) return Nearest(open);
        if (kills.Count > 0) refused = KillRefusal(kills[0], _stage ?? 0, _p.CarriedCount);
        return null;
    }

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

    private void GatherOwn(QuestItemSource source)
    {
        string name = ItemName(source.ItemId);
        _phase = QuestRunPhase.Gathering;
        _gathering = source;
        _gatherBaseline = _p.CarriedCount(source.ItemId);
        _gatherSent = false;
        if (source.Kind == QuestItemSourceKind.Kill)
        {
            _gatherByKill.Add(source.ItemId);
            _p.Log?.Info(LogCategory, $"Getting {name} by killing {source.Label} ({source.Room}).");
        }
        else _p.Log?.Info(LogCategory, $"Getting {name} from {source.Label} ({source.Room}): `{source.Command}`.");
        TravelTo(new[] { source.Room }, DoGather, _ => $"{source.Label} ({source.Room}) for {name}");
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
            _gatherBaseline = _p.CarriedCount(g.ItemId);
            _gatherTries[g.ItemId] = _gatherTries.GetValueOrDefault(g.ItemId) + 1;
            _action = $"asking for {ItemName(g.ItemId)}";
            Publish();
            // Armed before the send: the reply can land at once, and its own work
            // must not be cut short by this timer's tick.
            Arm(ItemWindow, () =>
            {
                if (_gathering is not { } still) return;
                _p.Log?.Info(LogCategory, $"{ItemName(still.ItemId)} didn't arrive from {still.Label} — reading the pack before trying again.");
                _gathering = null;
                // The item may have landed unannounced: a fresh pack, then the step again.
                FreshInventoryThen(() => { if (_step is { } step) Begin(step); }, "no fresh inventory after a hand-over that didn't answer");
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

    // ----- Hunting ---------------------------------------------------------------------------

    // An item only monsters drop is farmed with the client's own engines until it is
    // carried (user, 2026-12-03): on the library loop named for it, as the Elder Grove's
    // darkwood ring is, else with Auto-Lair over its droppers' lairs when there are two or
    // more (a single lair is the walk's to fetch from: the drop router asks the player).
    // Null when neither fits.
    private QuestRunHunt? HuntFor(int item, int count)
    {
        string label = $"quest run: {ItemName(item)}";
        if (_p.FarmLoop(item) is { } loop) return new QuestRunHunt(item, count, loop, Array.Empty<RoomKey>(), label);
        return _p.DropperLairs(item) is { Count: >= 2 } lairs ? new QuestRunHunt(item, count, null, lairs, label) : null;
    }

    private string HuntPlace(QuestRunHunt hunt) =>
        hunt.Loop is { } loop ? $"on the loop '{loop}'"
        : hunt.Circuit is { } circuit ? string.Create(CultureInfo.InvariantCulture, $"on a loop through the {circuit.Count} nearest rooms they turn up in")
        : string.Create(CultureInfo.InvariantCulture, $"with Auto-Lair over {hunt.Lairs.Count} lair(s)");

    // What a farm is for, in a few words: the item, or the kills.
    private string HuntWhat(QuestRunHunt hunt) => hunt.UntilStage is int until
        ? string.Create(CultureInfo.InvariantCulture, $"kills of {MonsterNames(hunt.Monsters).ToLowerInvariant()} until flag {_plan?.Flag} is {until}")
        : hunt.Count > 1 ? string.Create(CultureInfo.InvariantCulture, $"{hunt.Count} {ItemName(hunt.Item)}")
        : ItemName(hunt.Item);

    // The engine walks and fights; the player's own Auto-Lair marks are set aside for the
    // hunt and put back after it (QuestRunPorts.StartHunt / StopHunt). An item farm ends
    // when the pack shows the copies (OnInventoryChanged), a kill farm when a read shows
    // the flag there (ReadKillFarm), either with a pause when the engine stops for any
    // other reason (OnHuntEnded).
    private void Farm(QuestRunHunt hunt)
    {
        string what = HuntWhat(hunt);
        if (!_p.AutoCombatOn())
        {
            Pause($"turn Auto-combat on and Resume for the run to farm {what}, or do it yourself");
            return;
        }
        _phase = QuestRunPhase.Gathering;
        _hunting = hunt;
        _action = $"farming {what} {HuntPlace(hunt)}";
        if (_p.StartHunt(hunt) is { } refused)
        {
            _hunting = null;
            Pause($"couldn't start farming {what} {HuntPlace(hunt)}: {refused}");
            return;
        }
        IReadOnlyList<RoomKey> rooms = hunt.Circuit ?? hunt.Lairs;
        string where = hunt.Loop is null ? $" ({string.Join(", ", rooms)})" : string.Empty;
        _p.Log?.Info(LogCategory, $"Quest run: {_action}{where}.");
        Publish();
        if (hunt.UntilStage is not null) Arm(KillFarmReadInterval, ReadKillFarm);
    }

    // ----- Kill counts --------------------------------------------------------------------

    // A run of kill steps whose monsters stand in more rooms than this is farmed on a loop
    // through the nearest this many of them (QuestKillLoop). A boss in a dozen rooms is
    // walked to and waited for as before.
    public int KillLoopRooms { get; set; } = QuestKillLoop.Rooms;
    // How often a kill farm reads the flag with no kill seen: a party member's kill, or one
    // the client didn't attribute, counts for everyone in the room.
    public TimeSpan KillFarmReadInterval { get; set; } = TimeSpan.FromMinutes(1);

    // The value the run of kill steps from this one ends at: each next step kills the same
    // monsters (233: from 1 to 9, a kill a step).
    private static int KillRunEnd(QuestRunPlan plan, QuestRunStep step, int stage, Func<int, int> carried)
    {
        int end = Math.Max(step.SetsValue, stage);
        HashSet<int> same = step.Monsters.ToHashSet();
        for (int guard = 0; guard < 400 && end < plan.CompleteValue; guard++)
        {
            if (QuestRunPlanner.Next(plan, end, carried).Step is not { Kind: QuestRunStepKind.Kill } more
                || !same.SetEquals(more.Monsters) || more.SetsValue <= end) break;
            end = more.SetsValue;
        }
        return end;
    }

    // The nearest KillLoopRooms of the rooms a kill step's monsters stand in, in the order a
    // loop walks them (each the nearest left to the one before); empty when the step's
    // monsters stand in no more rooms than that, or fewer than two can be walked to.
    private IReadOnlyList<RoomKey> KillCircuit(QuestRunStep step, RoomKey from) =>
        step.Kind != QuestRunStepKind.Kill || step.Rooms.Count <= KillLoopRooms
            ? Array.Empty<RoomKey>()
            : QuestKillLoop.Tour(from, step.Rooms, KillLoopRooms, _p.Distances);

    // Whether a kill farm is under way: only then is a death worth naming for the run.
    public bool CountsKills => Active && _hunting is { UntilStage: not null };

    // A kill of the farm's monsters, wherever it fell: the flag is read once it settles. A
    // kill while a read is out is read for when that one is in, so kills faster than a
    // read neither cut it short nor send a read each.
    public void OnMonsterKilled(IReadOnlyCollection<int> monsters) => Guarded(() => OnMonsterKilledCore(monsters), "counting a kill");

    private void OnMonsterKilledCore(IReadOnlyCollection<int> monsters)
    {
        if (!Active || _hunting is not { UntilStage: not null } hunt || !monsters.Any(hunt.Monsters.Contains)) return;
        if (_farmReading) _farmReadAgain = true;
        else Arm(SettleWindow, ReadKillFarm);
    }

    private bool _farmReading;
    private bool _farmReadAgain;

    private void ReadKillFarm() => _ = Guarded(ReadKillFarmAsync, "reading the flag for the kill farm");

    private async Task ReadKillFarmAsync()
    {
        if (_hunting is not { UntilStage: not null } || _plan is not { } plan || _farmReading) return;
        int tick = _tick;
        _farmReading = true;
        _farmReadAgain = false;
        QuestFlagReading reading;
        try { reading = await ReadAsync(plan.Flag).ConfigureAwait(true); }
        finally { _farmReading = false; }
        if (tick != _tick || _hunting is not { UntilStage: int until } hunt || !EpochHolds()) return;
        TimeSpan next = _farmReadAgain ? SettleWindow : KillFarmReadInterval;
        if (!reading.IsKnown)
        {
            Arm(next, ReadKillFarm);
            return;
        }
        if (_stage is int prior && reading.Stage < prior)
        {
            Fail(WentDown(prior, reading.Stage));
            return;
        }
        Confirmed(reading);
        if (reading.Stage >= until)
        {
            _p.Log?.Info(LogCategory, $"Flag {plan.Flag} reached {reading.Stage}: ending the farm {HuntPlace(hunt)}.");
            EndHunt($"flag {plan.Flag} reached {reading.Stage}");
            Advance(reading);
            return;
        }
        _action = string.Create(CultureInfo.InvariantCulture, $"farming {HuntWhat(hunt)} {HuntPlace(hunt)} (now {reading.Stage})");
        Publish();
        Arm(next, ReadKillFarm);
    }

    // An item the run is farming: the post-kill floor check looks for it whatever Auto-Get
    // is set to.
    public bool Hunts(int itemId) => Active && _hunting is { } hunt && hunt.Item == itemId;

    // The loop or Auto-Lair stopped while the run was farming with it, and not because the
    // farm was done: the player's marks go back, and the run pauses.
    public void OnHuntEnded(string detail) => Guarded(() => OnHuntEndedCore(detail), "ending a farm");

    private void OnHuntEndedCore(string detail)
    {
        if (_hunting is not { } hunt) return;
        EndHunt(detail);
        if (hunt.Item > 0 && _p.CarriedCount(hunt.Item) >= hunt.Count) return;
        Pause($"the farm {HuntPlace(hunt)} stopped before {(hunt.Item > 0 ? ItemName(hunt.Item) + " dropped" : "the kills were done")} ({detail})");
    }

    private void EndHunt(string reason)
    {
        if (_hunting is null) return;
        _hunting = null;
        _p.StopHunt(reason);
    }

    // ----- Travel ----------------------------------------------------------------------------

    // The nearest of rooms the run's walk gets to, with its steps, or null when none: one
    // search for the rooms on foot (a step's monster or NPC can stand in hundreds of rooms,
    // and a search a room on the UI thread froze the client), and a sys goto's way only
    // when none is on foot, for the first rooms listed.
    private (RoomKey Room, int Steps)? Nearest(RoomKey from, IReadOnlyList<RoomKey> rooms)
    {
        if (rooms.Count == 0) return null;
        if (rooms.Contains(from)) return (from, 0);
        IReadOnlyDictionary<RoomKey, int> walked = _p.Distances(from, rooms);
        if (rooms.Where(walked.ContainsKey).OrderBy(r => walked[r]).ThenBy(r => r.Map).ThenBy(r => r.Room)
                .Select(r => ((RoomKey, int)?)(r, walked[r])).FirstOrDefault() is { } onFoot)
            return onFoot;
        return rooms.Take(MaxJumpChecks)
            .Select(r => _p.SysGotoWay(from, r) is { } jump ? ((RoomKey, int)?)(r, jump.Steps + 1) : null)
            .Where(r => r is not null)
            .OrderBy(r => r!.Value.Item2)
            .FirstOrDefault();
    }

    private const int MaxJumpChecks = 30;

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

    // Walks to the nearest of rooms and runs onArrive there. fetch: items the walk gets on
    // its way (item → copies), through the client's path-item engines, as any walk of the
    // client's does. The items the only way there wants the run gets first (GetGateItem);
    // a hazard's counter the walk sees to by itself, and the teleports it may use are
    // Settings → Teleports'. purpose names, from the room walked to, what the walk is for
    // in a pause.
    private void TravelTo(IReadOnlyList<RoomKey> rooms, Action onArrive, Func<RoomKey, string> purpose,
        IReadOnlyDictionary<int, int>? fetch = null)
    {
        if (_p.CurrentRoom() is not RoomKey here)
        {
            Pause("the current room isn't known");
            return;
        }
        if (rooms.Contains(here))
        {
            _gateChain.Clear();
            onArrive();
            return;
        }
        if (_p.MovementBusy() is not null)
        {
            // An errand of the client's (a bank or sell trip, the spell shop's) ends by
            // itself: the run waits for the character to be its own again, and walks
            // from wherever the errand leaves it.
            WaitForMovement(_p.Now(), () => TravelTo(rooms, onArrive, purpose, fetch));
            return;
        }

        // The nearest room there is a way to; with none, the first listed, so the walker
        // itself says what is in the way.
        (RoomKey Room, int Steps)? reachable = Nearest(here, rooms);
        RoomKey to = reachable?.Room ?? rooms[0];

        // The only way there may be shut by items the character doesn't carry: the door's
        // key, an exit's item, the potion an item-use teleport is used with (the
        // necromancer's caves want the potion of levitation, the titanium fork and the
        // magical quartz rod). The run gets each before it walks, a copy for each member
        // of the party (user, 2026-12-03 and 2026-12-04), and the walk's fetch order hands
        // the spares out. Only when no room is reached as things stand: a way there means
        // no gate to open, and the gate search is a heavy one.
        if (reachable is null && _p.GateItems(here, to) is { Count: > 0 } shut
            && (_gates is not { } known || known.To != to || shut.Any(g => !known.Items.ContainsKey(g))))
        {
            int copies = Math.Max(1, _p.PartyCopies());
            _gates = (to, shut.Distinct().ToDictionary(g => g, _ => copies));
            _p.Log?.Info(LogCategory, $"The only way to {to} wants {string.Join(", ", shut.Select(ItemName))}: getting "
                + string.Create(CultureInfo.InvariantCulture, $"{copies} of each the character doesn't carry before walking."));
        }
        bool throughGates = false;
        if (_gates is { } gates && gates.To == to)
        {
            // One that can't be had at all pauses the run before it gets any of the others
            // (the alchemist charges for each potion).
            foreach ((int gate, int copies) in gates.Items)
                if (_p.CarriedCount(gate) == 0 && !Gettable(gate, copies, out string? noKill))
                {
                    Pause(WhyNoGateItem(_plan, _stage ?? 0, gate, to, noKill));
                    return;
                }
            Dictionary<int, int> withGates = new(fetch ?? NoFetch);
            foreach ((int gate, int copies) in gates.Items)
            {
                if (GetGateItem(gate, copies, to) is not int carry) return;
                withGates[gate] = Math.Max(carry, withGates.GetValueOrDefault(gate));
            }
            fetch = withGates;
            throughGates = true;
        }

        if (_phase != QuestRunPhase.Gathering) _phase = QuestRunPhase.Traveling;
        List<int> getting = (fetch ?? NoFetch).Where(kv => _p.CarriedCount(kv.Key) < kv.Value).Select(kv => kv.Key).ToList();
        _action = getting.Count > 0
            ? $"walking to {to}, getting {string.Join(", ", getting.Select(ItemName))} on the way"
            : $"walking to {to}";
        _walkTarget = to;
        _walkLeg = null;
        _onArrive = onArrive;
        string? refused;
        _drivingWalker = true;
        try { refused = _p.WalkTo(to, fetch ?? NoFetch, throughGates); }
        finally { _drivingWalker = false; }
        if (refused is not null)
        {
            _walkTarget = null;
            _onArrive = null;
            Pause($"can't reach {purpose(to)}: {refused}"
                + (refused.Trim().Equals("no path", StringComparison.OrdinalIgnoreCase)
                    ? " (nothing a walk can take leads there: go in yourself, then Resume)" : string.Empty));
            return;
        }
        _gateChain.Clear();
        // The walk can end inside WalkTo (already there, an instant jump): what came
        // after it has run.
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
    }

    private static readonly IReadOnlyDictionary<int, int> NoFetch = new Dictionary<int, int>();

    // A gate item the way to `to` wants, copies in all. The copies the walk's fetch order
    // carries for it once there is nothing left to get first; null when the run is getting
    // it (the quest's own hand-over, a farm) or has paused. Got the way a step's item is
    // (GetOrFetch): the quest's own line first (the alchemist's potion), a farm for one
    // only monsters drop, and a hand-over, shop or summon the walk's path-item engines
    // reach (the gnome inventor's fork). An item only a step of the quest makes (the rod)
    // is never got again: one in hand will do, with none the run pauses.
    private int? GetGateItem(int gate, int copies, RoomKey to)
    {
        int held = _p.CarriedCount(gate);
        if (held >= copies) return copies;
        string name = ItemName(gate);
        if (!_gateChain.Add(gate))
        {
            Pause($"the way to where {name} is had is shut by {name} itself: bring one, then Resume");
            return null;
        }
        if (Gettable(gate, copies, out string? refused))
        {
            Dictionary<int, int> onTheWay = new();
            if (!GetOrFetch(gate, copies, onTheWay)) return null;
            _p.Log?.Info(LogCategory, $"The way to {to} wants {name}: the walk gets it on its way.");
            return copies;
        }
        if (held > 0)
        {
            _p.Log?.Info(LogCategory, string.Create(CultureInfo.InvariantCulture,
                $"The way to {to} wants {name} and nothing gives more of it: walking with the {held} carried."));
            return held;
        }
        Pause(WhyNoGateItem(_plan, _stage ?? 0, gate, to, refused));
        return null;
    }

    // Whether the run has a way to a gate item: the quest's own line, a farm, or a
    // hand-over, shop or summon the walk's engines reach. refused: why the quest's own
    // kill for it hands nothing over now.
    private bool Gettable(int gate, int copies, out string? refused) =>
        OwnSource(gate, out refused) is not null || _p.HasCertainSource(gate) || HuntFor(gate, copies) is not null;

    // Why a gate item can't be had: the step of the quest that hands it over is behind
    // (lost since) or still ahead, or nothing the run knows of gives it.
    private string WhyNoGateItem(QuestRunPlan? plan, int stage, int gate, RoomKey to, string? refused)
    {
        string name = ItemName(gate);
        if (refused is not null) return $"{refused}, and the way to {to} needs it";
        if (plan?.Steps.SelectMany(s => s.Choices ?? new[] { s }).FirstOrDefault(s => s.GivesItems.Contains(gate)) is { } maker)
            return maker.SetsValue <= stage
                ? string.Create(CultureInfo.InvariantCulture,
                    $"the way to {to} needs {name}, which the step to {maker.SetsValue} ({maker.Text}) handed over, and none is carried: bring it back, then Resume")
                : string.Create(CultureInfo.InvariantCulture,
                    $"the way to {to} needs {name}, which only the later step to {maker.SetsValue} ({maker.Text}) hands over");
        return $"the way to {to} needs {name}, and nothing the run knows of gives it: bring it, then Resume";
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

    private void Arrived()
    {
        Action? then = _onArrive;
        // Through the gates its items opened: they are no longer the run's to keep.
        if (_gates is { } gates && gates.To == _walkTarget) _gates = null;
        _walkTarget = null;
        _walkLeg = null;
        _onArrive = null;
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
        else _stepTries[step.SetsValue] = _stepTries.GetValueOrDefault(step.SetsValue) + 1;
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
    private void ReadThen(Action<bool> then) => _ = Guarded(() => ReadThenAsync(then), "reading the flag");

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
        _readTries = 0;
        Arm(SettleWindow, ConfirmRead);
    }

    private void ConfirmRead() => _ = Guarded(ConfirmReadAsync, "confirming the step");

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
            if (tick != _tick) return;
            try { then(); }
            catch (Exception ex) when (ex is not OutOfMemoryException) { Faulted("a timed step", ex); }
        });
    }

    // Work the run sets going and nobody awaits. A fault in it fails the run, logged,
    // rather than leaving it standing "running" with nothing driving it.
    private async Task Guarded(Func<Task> work, string what)
    {
        try { await work().ConfigureAwait(true); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Faulted(what, ex); }
    }

    // A fault in the run's own logic (bad game data, a bug): the run ends with it, and the
    // client goes on. Off the timer it would have taken the client down.
    private void Faulted(string what, Exception ex)
    {
        _p.Log?.Error(LogCategory, $"Quest run fault while {what}: {ex}");
        string reason = $"{what} failed ({ex.GetType().Name}: {ex.Message}); see the program log";
        if (Active) Fail(reason);
        else
        {
            _reason = reason;
            Publish();
        }
    }

    // The same for what the client tells the run (a walk's event, the pack, a death): a
    // fault there would otherwise land in the engine that raised it.
    private void Guarded(Action work, string what)
    {
        try { work(); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Faulted(what, ex); }
    }

    // ----- Ending ------------------------------------------------------------------------------

    private void Confirmed(QuestFlagReading reading)
    {
        // The first reading says where the flag stands, not when it got there.
        if (_stage != reading.Stage) _reachedAt = _stage is null ? null : reading.At;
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

    private void Pause(string reason)
    {
        if (!Active) return;
        CancelWork(reason);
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
    // while the walker is still on it) and its Auto-Lair hunt.
    private void CancelWork(string reason)
    {
        _tick++;
        _p.ExpectResponse(0, 0);
        _cts.Cancel();
        _cts.Dispose();
        _cts = new CancellationTokenSource();
        DropOwnWalk(reason);
        EndHunt(reason);
        _onInventory = null;
        _gathering = null;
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
        _gates = null;
        _gateChain.Clear();
        _reachedAt = null;
        _waited.Clear();
        _disclosedHandIns.Clear();
        _disclosed = false;
        _choices.Clear();
    }

    // ----- Disclosure --------------------------------------------------------------------------

    private sealed record Disclosure(QuestRunPreview Preview, HashSet<int> HandIns);

    // Walks the plan from stage on, on paper, the way a run takes it: the step each flag
    // value leaves next (QuestRunPlanner.Next), where each item a step needs and doesn't
    // hold comes from (GetOrFetch's order: the quest's own hand-over or kill, an Auto-Lair
    // hunt, else the walk's path-item engines), what is handed over, and the fights that
    // are evil acts. picked are the ways the player chose for the steps that are theirs.
    private Disclosure Disclose(QuestRunPlan plan, int stage, IReadOnlyDictionary<int, string> picked)
    {
        List<string> actions = new(), handIns = new(), unsupported = new();
        List<QuestRunChoice> choices = new();
        HashSet<int> handInIds = new();
        SortedSet<string> evilActs = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<int, int> held = new();
        int Held(int id) => held.TryGetValue(id, out int n) ? n : held[id] = _p.CarriedCount(id);
        RoomKey? at = _p.CurrentRoom();
        string? firstProblem = null;
        int atStage = stage;

        // A fight that is an evil act says so before Start, and Start asks the player to
        // agree to it (QuestRunPreview.EvilActs).
        string EvilAct(IEnumerable<int> monsters)
        {
            List<int> good = monsters.Where(IsGoodMonster).ToList();
            foreach (int m in good)
                evilActs.Add(_p.GameData.FindNameByNumber("Monsters", m) ?? string.Create(CultureInfo.InvariantCulture, $"monster #{m}"));
            return good.Count > 0 ? " (an evil act: Start asks you to agree to it)" : string.Empty;
        }

        string Copies(int n, int item) => n > 1
            ? string.Create(CultureInfo.InvariantCulture, $"{n} {ItemName(item)}") : ItemName(item);

        // The walk to the nearest of rooms, by a sys goto when only one reaches it. A room
        // with no way as things stand is listed under the pauses, but Start stays allowed:
        // the walker may open the way (a key it fetches), the steps before it can still run,
        // and the walker says what is in the way when the run gets there.
        void Walk(IReadOnlyList<RoomKey> rooms, string place, int depth = 0)
        {
            if (at is not RoomKey from || rooms.Count == 0 || rooms.Contains(from)) return;
            RoomKey? nearest = Nearest(from, rooms)?.Room;
            RoomKey to = nearest ?? rooms[0];
            // The items the only way there wants are got first (TravelTo), and the way is
            // open once they are.
            bool opened = false;
            if (nearest is null && _p.GateItems(from, to) is { Count: > 0 } gates)
            {
                opened = true;
                int copies = Math.Max(1, _p.PartyCopies());
                string way = $"{to} ({place})";
                foreach (int gate in gates.Distinct())
                {
                    if (Held(gate) >= copies) continue;
                    if (depth < MaxFetchDepth && (plan.QuestGives.ContainsKey(gate) || _p.HasCertainSource(gate) || HuntFor(gate, copies) is not null))
                        Fetch(gate, copies, way, depth + 1, gate: true);
                    else if (Held(gate) == 0)
                        unsupported.Add(WhyNoGateItem(plan, atStage, gate, to, refused: null));
                }
            }
            if (nearest is null && !opened)
                unsupported.Add($"no route as things stand from {from} to {rooms[0]} ({place})"
                    + (_p.NoRouteReason(from, rooms[0]) is { Length: > 0 } why ? ": " + WithoutNoRoute(why) : string.Empty));
            else if (nearest is RoomKey near && _p.Distance(from, near) is null && _p.SysGotoWay(from, near) is { } jump)
                actions.Add($"sys goto {jump.Name}, then walk on to {near}");
            at = to;
        }

        // gate: the item opens the only way to forWhat, a room and what is done there.
        void Fetch(int item, int need, string forWhat, int depth, bool gate = false)
        {
            string needer = gate ? $"the way to {forWhat}" : forWhat;
            for (int guard = 0; Held(item) < need && guard < 64; guard++)
            {
                IReadOnlyList<QuestItemSource> gives = plan.QuestGives.TryGetValue(item, out IReadOnlyList<QuestItemSource>? listed)
                    ? listed : Array.Empty<QuestItemSource>();
                if (gives.FirstOrDefault(g => g.Kind == QuestItemSourceKind.QuestGive) is { } give)
                {
                    if (depth < MaxFetchDepth)
                        foreach ((int taken, int count) in give.Takes) Fetch(taken, count, give.Label, depth + 1);
                    Walk(new[] { give.Room }, give.Label, depth);
                    string lands = give.LandsIn is RoomKey landing ? $", which carries the character to {landing}" : string.Empty;
                    string pays = give.Price > 0 ? $", for {ShopPriceCalculator.FormatCopper(give.Price)}" : string.Empty;
                    actions.Add($"get {ItemName(item)}: {give.Command} ({give.Room}){pays}{lands}");
                    if (give.LandsIn is RoomKey landed) at = landed;
                    foreach ((int taken, int count) in give.Takes)
                    {
                        handIns.Add(string.Create(CultureInfo.InvariantCulture, $"{count} {ItemName(taken)} ({give.Command})"));
                        handInIds.Add(taken);
                        held[taken] = Held(taken) - count;
                    }
                    held[item] = Held(item) + 1;
                    continue;
                }
                List<QuestItemSource> kills = gives.Where(g => g.Kind == QuestItemSourceKind.Kill).ToList();
                if (kills.FirstOrDefault(k => KillRefusal(k, atStage, Held) is null) is { } kill)
                {
                    // One fight hands over everything its line gives, so the next item it
                    // covers is already held when its turn comes.
                    Walk(new[] { kill.Room }, kill.Label, depth);
                    IReadOnlyList<int> hands = kill.Kill!.Hands(Held);
                    string brought = kill.Summon is { Length: > 0 } summon ? $", brought by `{summon}`" : string.Empty;
                    actions.Add($"kill {kill.Label} for {string.Join(", ", hands.Distinct().Select(ItemName))} ({kill.Room}{brought})"
                        + EvilAct(kill.Kill.Monsters));
                    foreach (int got in hands) held[got] = Held(got) + 1;
                    if (!hands.Contains(item)) held[item] = Held(item) + 1;
                    continue;
                }
                int more = need - Held(item);
                if (kills.Count > 0)
                {
                    string why = $"{KillRefusal(kills[0], atStage, Held)}, which {needer} needs";
                    unsupported.Add(why);
                    firstProblem ??= why;
                }
                else if (!_p.HasCertainSource(item) && HuntFor(item, more) is { } hunt)
                    actions.Add($"farm {Copies(more, item)} {HuntPlace(hunt)}" + (gate ? $" for {needer}" : string.Empty));
                else if (_p.HasCertainSource(item))
                    actions.Add($"get {Copies(more, item)} on the walk to {forWhat} (a hand-over, a shop or a summon)");
                else
                    unsupported.Add($"nothing certain gives {ItemName(item)}, which {needer} needs: the walk asks the client's item engines for it, "
                        + "and the run pauses if it doesn't come");
                held[item] = need;
            }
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
                    IReadOnlyList<QuestRunStep> open = key is null ? WaysWithAWay(ways, at) : ways;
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
                    way = at is RoomKey here
                        ? ways.MinBy(w => Nearest(here, w.Rooms)?.Steps ?? int.MaxValue)!
                        : ways[0];
                step = way;
            }

            if (at is RoomKey standing && KillCircuit(step, standing) is { Count: > 0 } circuit)
            {
                int until = KillRunEnd(plan, step, atStage, Held);
                actions.Add(string.Create(CultureInfo.InvariantCulture,
                    $"kill {MonsterNames(step).ToLowerInvariant()} until flag {plan.Flag} is {until} ({until - atStage} kill(s)), on a loop through the {circuit.Count} nearest of the {step.Rooms.Count} rooms they turn up in")
                    + EvilAct(step.Monsters));
                at = circuit[^1];
                atStage = until;
                continue;
            }

            bool heldASet = step.NeedsOneOf is { } sets && sets.Any(set => set.All(i => Held(i) > 0));
            if (!heldASet)
                foreach (int item in step.NeedsItems)
                    Fetch(item, step.Need(item), step.Text, 0);

            if (plan.Waits.TryGetValue(step.SetsValue, out TimeSpan wait))
                actions.Add(string.Create(CultureInfo.InvariantCulture,
                    $"wait {wait.TotalMinutes:0.#} min after the step to {atStage}, as the quest's guide says"));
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
            actions, handIns, unsupported)
        {
            Stage = stage, Choices = choices, EvilActs = evilActs.ToList(),
        };
        return new Disclosure(preview, handInIds);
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

    // The walker's reason without its own "no route: " lead, after the preview's.
    private static string WithoutNoRoute(string why) =>
        why.StartsWith("no route: ", StringComparison.OrdinalIgnoreCase) ? why["no route: ".Length..] : why;

    private string ItemName(int id) => _p.ItemName(id) ?? string.Create(CultureInfo.InvariantCulture, $"item #{id}");

    // The step's action in a few words, without its rooms: "kill pharaoh rastep", "ask seeress return".
    private string Doing(QuestRunStep step) => step.Kind == QuestRunStepKind.Kill
        ? "kill " + MonsterNames(step).ToLowerInvariant()
        : step.Command ?? step.Text;

    private string MonsterNames(QuestRunStep step) => MonsterNames(step.Monsters);

    private string MonsterNames(IEnumerable<int> monsters) =>
        string.Join(" or ", monsters.Select(m => _p.GameData.FindNameByNumber("Monsters", m)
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
