using System.Globalization;
using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// Carries one selected flag quest through its steps, from the Start button only.
//
// Every decision starts from a fresh server reading of the quest flag (QuestFlagAuthority
// through QuestRunPorts.ReadFresh): the step to work is the first whose value is above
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
    // A buy's or a give's item to arrive.
    public TimeSpan ItemWindow { get; set; } = TimeSpan.FromSeconds(6);
    public TimeSpan InventoryWindow { get; set; } = TimeSpan.FromSeconds(6);
    public int MaxStepTries { get; set; } = 2;
    public int MaxGatherTries { get; set; } = 2;
    public int MaxReadTries { get; set; } = 2;
    // A hunt for a door key only monsters drop ends at whichever comes first: this many
    // kills of its droppers, or this long. At 20% a kill, 15 kills leave a run without the
    // key about one time in 30.
    public int MaxKeyHuntKills { get; set; } = 15;
    public TimeSpan KeyHuntWindow { get; set; } = TimeSpan.FromMinutes(20);

    private readonly QuestRunPorts _p;

    private QuestRunState _state = QuestRunState.Idle;
    private QuestRunPhase _phase;
    private QuestRunTarget? _target;
    private QuestRunPlan? _plan;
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
    // Set while the run itself is starting or stopping a walk: the walker raises Stopped
    // for the walk it supersedes, and that churn is ours, not someone taking over.
    private bool _drivingWalker;

    private readonly Dictionary<int, int> _stepTries = new();
    private readonly Dictionary<int, int> _gatherTries = new();
    // Items whose tries were fights (a kill source), for the pause that ends them.
    private readonly HashSet<int> _gatherByKill = new();

    // A door key being hunted (QuestKeyHunt): which of its spawn rooms the hunt is at, the
    // kills so far, when it began, the walk it is for and what carries on once it is held.
    private QuestKeyHunt? _hunt;
    private int _huntSpawn;
    private int _huntKills;
    private DateTimeOffset _huntStarted;
    private string _huntFor = string.Empty;
    private Action? _afterHunt;
    // Keys hunted this run: kept out of Auto-Sell / Auto-Discard while the run lasts, since
    // the way back through the door may want them again.
    private readonly HashSet<int> _huntedKeys = new();
    private QuestItemSource? _gathering;
    private int _gatherBaseline;
    private bool _gatherSent;
    private Dictionary<int, int> _handInBaseline = new();
    private Action? _onInventory;
    private int _readTries;
    private DateTimeOffset _fightStarted;
    private DateTimeOffset? _quietSince;
    private string _fighting = string.Empty;

    // What Start disclosed: a run buys and hands over only these.
    private readonly Dictionary<int, long> _disclosedBuys = new();
    private readonly HashSet<int> _disclosedHandIns = new();
    private readonly HashSet<int> _disclosedRouteItems = new();
    // Route items a later leg turned out to need: the pause names them, and Resume agrees.
    private readonly HashSet<int> _pendingRouteItems = new();
    private long _disclosedSpend;
    private long _spent;
    private bool _disclosed;

    public QuestRunner(QuestRunPorts ports)
    {
        _p = ports ?? throw new ArgumentNullException(nameof(ports));
    }

    public QuestRunStatus Status { get; private set; } = QuestRunStatus.Idle;

    public event Action? StatusChanged;

    private bool Active => _state is QuestRunState.Starting or QuestRunState.Running or QuestRunState.Paused;

    // ----- Preview ---------------------------------------------------------------

    // What a run of the quest would do from the flag's value read now. Nothing is sent
    // but the read's own `abil`.
    public async Task<QuestRunPreview> PreviewAsync(int flag, int step, CancellationToken ct = default)
    {
        (QuestRunTarget? target, QuestRunPlan? plan, string? cannot) = Prepare(flag, step);
        if (cannot is not null || plan is null)
            return new(flag, step, target?.Name ?? string.Empty, false, cannot, [], [], [], []);

        QuestFlagReading reading = await _p.ReadFresh(flag, ct).ConfigureAwait(true);
        if (!reading.IsKnown)
            return new(flag, step, plan.QuestName, false, NoReading(flag), [], [], [], []);
        return Disclose(plan, reading.Stage).Preview;
    }

    // ----- Control -------------------------------------------------------------------

    public async Task StartAsync(int flag, int step)
    {
        if (Active)
        {
            _p.Log?.Info(LogCategory, $"Start ignored — a run of {_plan?.QuestName ?? "a quest"} is already {_state}.");
            return;
        }

        ResetRun();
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
        _identity = _p.Identity();
        _epoch = _p.Epoch();
        _state = QuestRunState.Starting;
        _phase = QuestRunPhase.Planning;
        _action = $"reading flag {flag}";
        _p.Log?.Info(LogCategory, $"Run started: {plan.QuestName} (flag {flag}, step {step}, complete at {plan.CompleteValue}).");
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
        Disclosure d = Disclose(plan, stage);
        foreach ((int item, long price) in d.Buys) _disclosedBuys[item] = price;
        _disclosedHandIns.UnionWith(d.HandIns);
        _disclosedRouteItems.UnionWith(d.RouteItems);
        _disclosedSpend = d.Buys.Values.Sum();
        if (d.Preview.Purchases.Count > 0 || d.Preview.HandIns.Count > 0)
            _p.Log?.Info(LogCategory, "Disclosed — purchases: " + Join(d.Preview.Purchases)
                + "; hand-ins: " + Join(d.Preview.HandIns) + ".");
    }

    public void Pause()
    {
        if (_state is QuestRunState.Starting or QuestRunState.Running) Pause("paused by the player");
    }

    public void Resume()
    {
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

        // The player's Resume agrees to the route items the pause named, and gives
        // every step and fetch a fresh set of tries.
        _disclosedRouteItems.UnionWith(_pendingRouteItems);
        _pendingRouteItems.Clear();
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
        if (!_p.OnAnomaly())
        {
            Revalidating("not connected to an Anomaly server yet");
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
        int stage = _stage ?? 0;
        int takes = 0;
        bool checks = false;
        foreach (QuestRunStep step in _plan.Steps)
        {
            if (step.SetsValue <= stage) continue;
            takes += step.TakesItems.Count(i => i == itemId);
            checks |= step.NeedsItems.Contains(itemId) || step.NeedsOneOf?.Any(set => set.Contains(itemId)) == true;
        }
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
        string walk = _walkTarget is { } w ? $"; walking to {w}" : string.Empty;
        string gather = _gathering is { } g
            ? g.Kind == QuestItemSourceKind.Kill
                ? $"; killing {g.Label} ({g.Room}) for {ItemName(g.ItemId)} (fights {_gatherTries.GetValueOrDefault(g.ItemId)}/{MaxGatherTries})"
                : $"; getting {ItemName(g.ItemId)} from {g.Label} ({g.Room})"
            : string.Empty;
        string hunting = _hunt is { } h
            ? string.Create(CultureInfo.InvariantCulture,
                $"; hunting {Droppers(h)} for {ItemName(h.KeyItemId)} for {_huntFor} (kills {_huntKills}/{MaxKeyHuntKills}, "
                + $"{(_p.Now() - _huntStarted).TotalMinutes:0} of {KeyHuntWindow.TotalMinutes:0} min)")
            : string.Empty;
        string money = _disclosedSpend > 0
            ? string.Create(CultureInfo.InvariantCulture, $"; spent {_spent}/{_disclosedSpend} copper")
            : string.Empty;
        string reason = _reason is null ? string.Empty : $"; reason: {_reason}";
        string reval = _needsRevalidation ? "; needs revalidation" : string.Empty;
        return $"{_state}/{_phase} — {_plan?.QuestName} (flag {_plan?.Flag}, step {_plan?.Step}, complete at {_plan?.CompleteValue}); "
            + reading + step + walk + gather + hunting + money + reval + reason;
    }

    // ----- Lifecycle inputs (UI thread) -----------------------------------------------

    public void OnWalkEvent(WalkEvent e)
    {
        if (_walkTarget is not RoomKey target || _onArrive is null) return;
        bool ours = e.Destination is null || e.Destination == target;
        switch (e.Kind)
        {
            case WalkEventKind.Stopped when !_drivingWalker && ours:
                // The walk is already over (often superseded by someone else's, which
                // the walker may still be starting): forget it, so the pause stops nothing.
                _walkTarget = null;
                Pause($"the walk to {target} was stopped ({e.Detail})");
                break;
            case WalkEventKind.Finished when _p.CurrentRoom() == target:
                Arrived();
                break;
            // A failure inside the run's own WalkTo call comes back as WalkTo's answer,
            // which TravelTo pauses with; pausing here as well would say it twice.
            case WalkEventKind.Failed or WalkEventKind.Finished when ours && !_drivingWalker:
                _walkTarget = null;
                Pause($"couldn't reach {target} ({e.Detail})");
                break;
        }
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
        if (_hunt is { } hunt && _walkTarget is null && _p.CarriedCount(hunt.KeyItemId) > 0)
        {
            _tick++;
            HuntDone();
            return;
        }
        if (_phase == QuestRunPhase.Gathering && _gathering is { } g && _walkTarget is null
            && _p.CarriedCount(g.ItemId) > _gatherBaseline)
        {
            if (g.Kind == QuestItemSourceKind.Buy && _gatherSent) _spent += g.PriceCopper ?? 0;
            _p.Log?.Info(LogCategory, $"Got {ItemName(g.ItemId)} from {g.Label}.");
            _gathering = null;
            _tick++;
            _p.ReserveCopper(0);
            if (_step is { } step) Begin(step);
        }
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

    public void OnPlayerDied()
    {
        if (!Active) return;
        // A hunt is the run's own fight away from the quest: say where it stood, and leave the
        // run to be taken up again rather than end it.
        if (_hunt is { } hunt)
        {
            Pause(string.Create(CultureInfo.InvariantCulture,
                $"the character died hunting {Droppers(hunt)} for {ItemName(hunt.KeyItemId)} ({_huntKills} kill(s) of at most {MaxKeyHuntKills}): "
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
        if (!_p.OnAnomaly())
            return (target, null, _p.Identity() is null || _p.CurrentRoom() is null
                ? "not in the game: connect to an Anomaly server and enter the realm first"
                : "quest runs need an Anomaly server, whose ability package reports quest flags");
        if (_p.Ineligible(target.Quest) is { } why)
            return (target, null, $"this character can't take it: {why}");
        QuestRunPlan plan = QuestRunPlanner.Build(_p.GameData, target.Quest, target.Name, target.CompleteValue, _p.MonsterRooms,
            target.ClassId, target.RaceId);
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

        QuestRunNext next = QuestRunPlanner.Next(plan, reading.Stage);
        if (next.Step is not { } step)
        {
            Pause(next.Problem ?? "no step to run");
            return;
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

    private void Begin(QuestRunStep step)
    {
        _step = step;
        _stepFrom = _stage;
        if (step.NeedsOneOf is { } sets && sets.Any(set => set.All(i => _p.CarriedCount(i) > 0)))
        {
            TravelTo(step.Rooms, () => Act(step), to => $"{to} for \"{Doing(step)}\"");
            return;
        }
        foreach (int item in step.NeedsItems)
        {
            if (_p.CarriedCount(item) > 0) continue;
            Gather(item);
            return;
        }
        TravelTo(step.Rooms, () => Act(step), to => $"{to} for \"{Doing(step)}\"");
    }

    // ----- Gathering -----------------------------------------------------------------------

    private void Gather(int item)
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

        if (ChooseSource(item, out string? refused) is not { } source)
        {
            Pause(refused ?? $"no trusted source for {name}");
            return;
        }

        if (source.Kind == QuestItemSourceKind.Buy)
        {
            if (BuyRefusal(source) is { } why)
            {
                Pause(why);
                return;
            }
            _p.ReserveCopper(source.PriceCopper ?? 0);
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

    // The nearest trusted source: the quest's own hand-over first, then a shop the plan
    // disclosed, then a kill whose death hands it over. A source that takes an item in
    // trade is used only when that item is carried and the plan disclosed handing it over;
    // a kill only when its line runs at the flag's value now and nothing carried stops it
    // before the item (KillRefusal).
    private QuestItemSource? ChooseSource(int item, out string? refused)
    {
        refused = null;
        List<QuestItemSource> candidates = new();
        IReadOnlyList<QuestItemSource> gives = _plan!.QuestGives.TryGetValue(item, out IReadOnlyList<QuestItemSource>? listed)
            ? listed : Array.Empty<QuestItemSource>();
        candidates.AddRange(gives.Where(g => g.Kind == QuestItemSourceKind.QuestGive
            && (g.TakesItemId == 0 || (_disclosedHandIns.Contains(g.TakesItemId) && _p.CarriedCount(g.TakesItemId) > 0))));
        if (candidates.Count == 0)
            candidates.AddRange(_p.ShopOffers(item).Where(o =>
                o.Kind == QuestItemSourceKind.Buy && o.PriceCopper is not null && !QuestRunPlanner.IsMirrorCommand(o.Command)));
        List<QuestItemSource> kills = gives.Where(g => g.Kind == QuestItemSourceKind.Kill).ToList();
        if (candidates.Count == 0)
            candidates.AddRange(kills.Where(k => KillRefusal(k, _stage ?? 0, _p.CarriedCount) is null));
        if (candidates.Count == 0)
        {
            refused = kills.Count > 0
                ? KillRefusal(kills[0], _stage ?? 0, _p.CarriedCount)
                : $"no trusted source for {ItemName(item)} (the quest's own lines and shops hold none; drops aren't hunted)";
            return null;
        }

        // The nearest one there is a way to, the quest's own give first. With a way to
        // none, the first listed: the walk to it then pauses with the walker's reason,
        // because a source that exists is not "no trusted source".
        RoomKey? here = _p.CurrentRoom();
        return candidates
            .Select(c => (Source: c, Steps: here is RoomKey h ? (c.Room == h ? 0 : StepsTo(h, c.Room)) : null))
            .Where(c => c.Steps is not null)
            .OrderBy(c => c.Source.Kind == QuestItemSourceKind.QuestGive ? 0 : 1)
            .ThenBy(c => c.Steps)
            .Select(c => c.Source)
            .FirstOrDefault() ?? candidates[0];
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
        return terms.StoppedBy(kill.ItemId, carried) is int blocker
            ? $"{kill.Label}'s death hands over {item} only to a character not carrying {ItemName(blocker)} (its line stops there), and a run never drops anything"
            : null;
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
            if (_gathering is not { } g) return;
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
                _p.ReserveCopper(0);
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
    // pack rather than a flag read, since the item is all the death changes. The flag and
    // the pack are looked at again first: the walk there may have changed either.
    private void GatherByKill(QuestItemSource kill)
    {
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
        _gatherBaseline = _p.CarriedCount(kill.ItemId);
        if (Here(fight) is { } name)
        {
            FightOrWatch(fight, name);
            return;
        }
        WhenIdle(() => WhenPresent(fight, n => FightOrWatch(fight, n), _p.Now(),
            () => Pause($"{kill.Label} isn't here (not spawned yet, or killed by someone else) — Resume to look again")), _p.Now());
    }

    // The fight a kill source asks for, in the shape the kill step's fight code reads.
    private QuestRunStep KillFight(QuestItemSource kill) =>
        new(_stage ?? 0, QuestRunStepKind.Kill, $"kill {kill.Label} for {ItemName(kill.ItemId)} ({kill.Room})", null,
            new[] { kill.Room }, kill.Kill!.Monsters, Array.Empty<int>(), Array.Empty<int>(),
            kill.Kill.Hands(_p.CarriedCount));

    // The fight for an item is over: a fresh pack says whether it came; either way the
    // step starts again from what is held, and Gather counts the fight as a try.
    private void AfterKillForItem()
    {
        if (_gathering is not { Kind: QuestItemSourceKind.Kill } g) return;
        FreshInventoryThen(() =>
        {
            _gathering = null;
            _p.Log?.Info(LogCategory, _p.CarriedCount(g.ItemId) > _gatherBaseline
                ? $"Got {ItemName(g.ItemId)} from {g.Label}'s death."
                : $"The fight with {g.Label} is over and {ItemName(g.ItemId)} isn't in the pack.");
            if (_step is { } step) Begin(step);
        }, $"no fresh inventory after the fight for {ItemName(g.ItemId)}");
    }

    // ----- Key hunt ----------------------------------------------------------------------------

    // A door on the way wants a key only monsters drop. The run hunts its droppers where
    // they spawn on this side of the door, nearest lair first, with the client's combat
    // engine (Auto-combat on, as for a kill step), looks at the floor after each kill (a
    // drop lands loose and unannounced: GAME_MECHANICS "Monster drops land on the ground"),
    // picks the key up, and goes on with the walk once a fresh inventory shows it carried.
    // MaxKeyHuntKills kills or KeyHuntWindow, whichever comes first, ends it with a pause.
    private void StartHunt(QuestKeyHunt hunt, RoomKey here, string purpose, Action resume)
    {
        string key = ItemName(hunt.KeyItemId);
        if (hunt.Spawns.Count == 0)
        {
            Pause(NoHuntReason(hunt, here, purpose));
            return;
        }
        if (!_p.AutoCombatOn())
        {
            Pause($"{purpose} is past a door that wants {key}, which only {Droppers(hunt)} can drop: hunting it needs Auto-combat on. "
                + "Turn it on and Resume, or bring the key yourself and Resume");
            return;
        }
        _hunt = hunt;
        _huntSpawn = 0;
        _huntKills = 0;
        _huntStarted = _p.Now();
        _huntFor = purpose;
        _afterHunt = resume;
        _huntedKeys.Add(hunt.KeyItemId);
        _phase = QuestRunPhase.Gathering;
        _p.Log?.Info(LogCategory, string.Create(CultureInfo.InvariantCulture,
            $"{purpose} is past a door that wants {key}: hunting {Droppers(hunt)} for it, nearest at {hunt.Spawns[0].Spawn.Room}, "
            + $"at most {MaxKeyHuntKills} kills or {KeyHuntWindow.TotalMinutes:0} minutes."));
        HuntNext();
    }

    // To the hunt's current lair, then a look round it there.
    private void HuntNext()
    {
        if (_hunt is not { } hunt) return;
        if (HuntOver(hunt) is { } why)
        {
            Pause(why);
            return;
        }
        MonsterDropSpawn lair = hunt.Spawns[_huntSpawn % hunt.Spawns.Count].Spawn;
        TravelTo(new[] { lair.Room }, HuntHere, to => $"{to} to hunt {lair.MonsterName} for {ItemName(hunt.KeyItemId)}");
    }

    // At a lair: a dropper here is fought; none showing within PresenceWindow sends the
    // hunt on to the next lair.
    private void HuntHere()
    {
        if (_hunt is not { } hunt) return;
        if (_p.CarriedCount(hunt.KeyItemId) > 0)
        {
            HuntDone();
            return;
        }
        if (HuntOver(hunt) is { } why)
        {
            Pause(why);
            return;
        }
        QuestRunStep fight = HuntFight(hunt);
        _action = string.Create(CultureInfo.InvariantCulture,
            $"hunting {Droppers(hunt)} for {ItemName(hunt.KeyItemId)} ({_huntKills} of at most {MaxKeyHuntKills} kills)");
        Publish();
        if (Here(fight) is { } name)
        {
            FightOrWatch(fight, name);
            return;
        }
        WhenIdle(() => WhenPresent(fight, n => FightOrWatch(fight, n), _p.Now(), () =>
        {
            _huntSpawn++;
            HuntNext();
        }), _p.Now());
    }

    // The fight a hunt asks for, in the shape the kill step's fight code reads: any of the
    // key's droppers standing here.
    private QuestRunStep HuntFight(QuestKeyHunt hunt) =>
        new(_stage ?? 0, QuestRunStepKind.Kill,
            $"kill {Droppers(hunt)} for {ItemName(hunt.KeyItemId)} ({_p.CurrentRoom()})", null,
            _p.CurrentRoom() is RoomKey here ? new[] { here } : Array.Empty<RoomKey>(),
            hunt.Droppers.Select(d => d.MonsterId).Distinct().ToArray(),
            Array.Empty<int>(), Array.Empty<int>(), new[] { hunt.KeyItemId });

    // A hunt's fight is over: count it, look at the floor, pick the key up if it lies there,
    // then trust only a fresh inventory.
    private void AfterHuntFight()
    {
        if (_hunt is not { } hunt) return;
        _huntKills++;
        _action = "looking for a drop";
        Publish();
        // Armed before the send: the room's survey can land at once.
        Arm(SettleWindow, () =>
        {
            if (_hunt is not { } still) return;
            string key = ItemName(still.KeyItemId);
            if (_p.CarriedCount(still.KeyItemId) == 0 && _p.OnFloor(still.KeyItemId))
            {
                _p.Log?.Info(LogCategory, $"{key} is on the floor after kill {_huntKills} — picking it up.");
                _p.Send("get " + key);
                // The get's own inventory line may already have shown it carried and ended
                // the hunt (OnInventoryChanged): the walk is under way then.
                if (_hunt is null) return;
            }
            FreshInventoryThen(() =>
            {
                if (_hunt is not { } now) return;
                if (_p.CarriedCount(now.KeyItemId) > 0)
                {
                    HuntDone();
                    return;
                }
                _p.Log?.Info(LogCategory, string.Create(CultureInfo.InvariantCulture,
                    $"No {key} after kill {_huntKills} of at most {MaxKeyHuntKills}."));
                HuntHere();
            }, $"no fresh inventory after the hunt's kill {_huntKills} for {key}");
        });
        _p.Send("look");
    }

    private void HuntDone()
    {
        if (_hunt is not { } hunt) return;
        Action? resume = _afterHunt;
        // A key can arrive before the hunt fights at a lair: the combat engine kills a dropper
        // met on the walk there and the floor check picks the key up.
        _p.Log?.Info(LogCategory, _huntKills == 0
            ? $"{ItemName(hunt.KeyItemId)} is carried before the hunt's first kill — on to {_huntFor}."
            : string.Create(CultureInfo.InvariantCulture,
                $"{ItemName(hunt.KeyItemId)} is carried after {_huntKills} kill(s) — on to {_huntFor}."));
        _hunt = null;
        _afterHunt = null;
        resume?.Invoke();
    }

    // Why the hunt stops here (its kills or its time spent), with what to do next; null
    // while it may go on.
    private string? HuntOver(QuestKeyHunt hunt)
    {
        string key = ItemName(hunt.KeyItemId);
        if (_huntKills >= MaxKeyHuntKills)
            return string.Create(CultureInfo.InvariantCulture,
                $"{_huntKills} kill(s) of {Droppers(hunt)} brought no {key} ({hunt.Droppers.Max(d => d.DropPercent)}% a kill): "
                + $"Resume to hunt up to {MaxKeyHuntKills} more, or bring the key yourself and Resume");
        TimeSpan spent = _p.Now() - _huntStarted;
        return spent >= KeyHuntWindow
            ? string.Create(CultureInfo.InvariantCulture,
                $"{spent.TotalMinutes:0} minute(s) hunting {Droppers(hunt)} for {key} ({_huntKills} kill(s), "
                + $"none showing at the last lair) brought none: Resume to hunt again, or bring the key yourself and Resume")
            : null;
    }

    private string NoHuntReason(QuestKeyHunt hunt, RoomKey from, string purpose) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{purpose} is past a door that wants {ItemName(hunt.KeyItemId)}, which only {Droppers(hunt)} can drop "
            + $"({hunt.Droppers.Max(d => d.DropPercent)}% a kill), and none of their lairs can be reached from {from} without that door: "
            + $"bring the key, or go in yourself, then Resume");

    // "dark monk or dark mystic".
    private static string Droppers(QuestKeyHunt hunt) =>
        string.Join(" or ", hunt.Droppers.Select(d => d.MonsterName.ToLowerInvariant()).Distinct());

    // ----- Travel ----------------------------------------------------------------------------

    // Steps to a room the way the run's walk gets there: on foot, else by the sys goto the
    // walker jumps with when no walking route leads there (counted as one step plus the
    // walk on from its landing). Null when neither does.
    private int? StepsTo(RoomKey from, RoomKey to) =>
        _p.Distance(from, to) ?? (_p.SysGotoWay(from, to) is { } jump ? jump.Steps + 1 : null);

    // purpose names, from the room walked to, what the walk is for in a pause
    // ("Frothing Mug Tavern (6/1332) for dwarven ale", "12/2250 for \"kill pharaoh rastep\"").
    private void TravelTo(IReadOnlyList<RoomKey> rooms, Action onArrive, Func<RoomKey, string> purpose)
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
        if (_p.MovementBusy() is { } busy)
        {
            Pause($"movement belongs to {busy}");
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

        // No way there as things stand, past a door whose key only monsters drop: the key
        // is hunted first, and this walk is taken up again once it is carried.
        if (reachable is null && _p.KeyHunt(here, to) is { } hunt && _p.CarriedCount(hunt.KeyItemId) == 0)
        {
            StartHunt(hunt, here, purpose(to), () => TravelTo(rooms, onArrive, purpose));
            return;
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
        _onArrive = onArrive;
        string? refused;
        _drivingWalker = true;
        try { refused = _p.WalkTo(to); }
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
        // The walk can end inside WalkTo (already there, an instant jump): what came
        // after it has run, and a travel timer armed now would cut its own timers short.
        if (_walkTarget != to) return;
        _p.Log?.Info(LogCategory, $"Walking to {to}.");
        Publish();
        Arm(TravelWindow, () => Pause($"the walk to {to} didn't finish in {TravelWindow.TotalMinutes:0} minutes"));
    }

    private void Arrived()
    {
        Action? then = _onArrive;
        _walkTarget = null;
        _onArrive = null;
        _tick++;
        then?.Invoke();
    }

    // ----- Acting ------------------------------------------------------------------------------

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
                () => Pause($"{MonsterNames(step)} isn't here (not spawned yet, or gone) — Resume to look again"));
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
            WhenIdle(() => WhenPresent(step, n => FightOrWatch(step, n), _p.Now(),
                () =>
                {
                    _p.Log?.Info(LogCategory, $"{MonsterNames(step)} didn't show — reading the flag before pausing.");
                    ReadThen(movedSince =>
                {
                        if (!movedSince)
                            Pause($"{MonsterNames(step)} isn't here (not spawned yet, or killed by someone else) — Resume to look again");
                    });
                }), _p.Now());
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
                _phase = QuestRunPhase.Confirming;
                if (_gathering is { Kind: QuestItemSourceKind.Kill })
                {
                    _p.Log?.Info(LogCategory, $"{_fighting} is listed but nothing is fighting it — reading the pack.");
                    AfterKillForItem();
                    return;
                }
                if (_hunt is not null)
                {
                    _p.Log?.Info(LogCategory, $"{_fighting} is listed but nothing is fighting it — looking at the floor.");
                    AfterHuntFight();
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
            QuestFlagReading reading = await _p.ReadFresh(flag, _cts.Token).ConfigureAwait(true);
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
        _state = QuestRunState.Failed;
        _phase = QuestRunPhase.None;
        _reason = reason;
        _action = string.Empty;
        _p.Log?.Warn(LogCategory, $"Run failed for {_plan?.QuestName}: {reason}.");
        Publish();
    }

    // Ends the run's own work and nothing else: its timers, its read, its walk (only
    // while the walker is still on it), its coin reserve.
    private void CancelWork(string reason)
    {
        _tick++;
        _cts.Cancel();
        _cts.Dispose();
        _cts = new CancellationTokenSource();
        if (_walkTarget is RoomKey target && _p.WalkDestination() == target)
        {
            _drivingWalker = true;
            try { _p.StopWalk($"quest run: {reason}"); }
            finally { _drivingWalker = false; }
        }
        _walkTarget = null;
        _onArrive = null;
        _onInventory = null;
        _gathering = null;
        _hunt = null;
        _afterHunt = null;
        _p.ReserveCopper(0);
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
        _huntedKeys.Clear();
        _disclosedBuys.Clear();
        _disclosedHandIns.Clear();
        _disclosedRouteItems.Clear();
        _pendingRouteItems.Clear();
        _disclosedSpend = 0;
        _spent = 0;
        _disclosed = false;
    }

    // ----- Disclosure --------------------------------------------------------------------------

    private sealed record Disclosure(
        QuestRunPreview Preview, Dictionary<int, long> Buys, HashSet<int> HandIns, HashSet<int> RouteItems);

    // Walks the plan from stage on, on paper: what each step needs that isn't held and
    // where it comes from, what the walks fetch, what is handed over.
    private Disclosure Disclose(QuestRunPlan plan, int stage)
    {
        List<string> actions = new(), handIns = new(), purchases = new(), unsupported = new();
        Dictionary<int, long> buys = new();
        HashSet<int> handInIds = new(), routeItems = new();
        Dictionary<int, int> held = new();
        int Held(int id) => held.TryGetValue(id, out int n) ? n : held[id] = _p.CarriedCount(id);
        RoomKey? at = _p.CurrentRoom();
        string? firstProblem = null;

        // A leg with no way as things stand is listed under the pauses, but Start stays
        // allowed: the steps before it can still run, and the way can be opened meanwhile.
        // A leg the walk can only make by a sys goto is listed with the jump, as it is taken.
        void Walk(IReadOnlyList<RoomKey> rooms, string place)
        {
            if (at is not RoomKey from || rooms.Count == 0 || rooms.Contains(from)) return;
            (RoomKey Room, int Steps, string? Jump)? reachable = rooms
                .Select(r => _p.Distance(from, r) is int walked ? (r, walked, (string?)null)
                    : _p.SysGotoWay(from, r) is { } jump ? (r, jump.Steps + 1, jump.Name) : ((RoomKey, int, string?)?)null)
                .Where(r => r is not null)
                .OrderBy(r => r!.Value.Item2)
                .FirstOrDefault();
            if (reachable is not { } way)
            {
                // Past a door whose key only monsters drop, the run hunts the key first; with
                // the key already hunted on an earlier leg, the way is through that door.
                QuestKeyHunt? hunt = _p.KeyHunt(from, rooms[0]);
                if (hunt is not null && Held(hunt.KeyItemId) > 0)
                {
                    actions.Add($"through the door to {rooms[0]} with the {ItemName(hunt.KeyItemId)}");
                    at = rooms[0];
                    return;
                }
                if (hunt is not null)
                {
                    if (hunt.Spawns.Count == 0)
                    {
                        unsupported.Add(NoHuntReason(hunt, from, $"{rooms[0]} ({place})"));
                    }
                    else
                    {
                        MonsterDropSpawn lair = hunt.Spawns[0].Spawn;
                        actions.Add(string.Create(CultureInfo.InvariantCulture,
                            $"hunt {lair.MonsterName.ToLowerInvariant()} at {lair.Room} for {ItemName(hunt.KeyItemId)} "
                            + $"({lair.DropPercent}% a kill; at most {MaxKeyHuntKills} kills or {KeyHuntWindow.TotalMinutes:0} minutes), "
                            + $"then through the door to {rooms[0]}"));
                        held[hunt.KeyItemId] = 1;
                    }
                    at = rooms[0];
                    return;
                }
                unsupported.Add($"no route as things stand from {from} to {rooms[0]} ({place})");
                at = rooms[0];
                return;
            }
            RoomKey to = way.Room;
            if (way.Jump is { } via) actions.Add($"sys goto {via}, then walk on to {to}");
            foreach (int key in _p.RouteFetches(from, to))
                if (routeItems.Add(key)) purchases.Add($"{ItemText(key)}, fetched on the way to {to}");
            at = to;
        }

        if (stage < plan.FirstValue)
            firstProblem = string.Create(CultureInfo.InvariantCulture,
                $"flag {plan.Flag} is at {stage}: finish the tier before this one first");

        // The flag's value as each step comes up: what the steps before it leave.
        int atStage = stage;
        foreach (QuestRunStep step in plan.Steps.Where(s => s.SetsValue > stage))
        {
            if (step.Kind == QuestRunStepKind.Unsupported)
            {
                unsupported.Add(step.Text);
                actions.Add(step.Text);
                firstProblem ??= step.Text;
                atStage = step.SetsValue;
                continue;
            }

            bool heldASet = step.NeedsOneOf is { } sets && sets.Any(set => set.All(i => Held(i) > 0));
            foreach (int item in step.NeedsItems.Where(i => !heldASet && Held(i) <= 0))
            {
                IReadOnlyList<QuestItemSource> gives = plan.QuestGives.TryGetValue(item, out IReadOnlyList<QuestItemSource>? listed)
                    ? listed : Array.Empty<QuestItemSource>();
                QuestItemSource? give = gives.FirstOrDefault(g =>
                    g.Kind == QuestItemSourceKind.QuestGive && (g.TakesItemId == 0 || Held(g.TakesItemId) > 0));
                QuestItemSource? shop = give is null
                    ? _p.ShopOffers(item).Where(o => o.PriceCopper is not null).MinBy(o => o.PriceCopper) : null;
                List<QuestItemSource> kills = gives.Where(g => g.Kind == QuestItemSourceKind.Kill).ToList();
                List<QuestItemSource> openKills = give is null && shop is null
                    ? kills.Where(k => KillRefusal(k, atStage, Held) is null).ToList() : new();
                if (give is not null)
                {
                    Walk(new[] { give.Room }, give.Label);
                    actions.Add($"get {ItemName(item)}: {give.Command} ({give.Room})");
                    if (give.TakesItemId > 0)
                    {
                        handIns.Add($"1 {ItemName(give.TakesItemId)} ({give.Command})");
                        handInIds.Add(give.TakesItemId);
                        held[give.TakesItemId] = Held(give.TakesItemId) - 1;
                    }
                }
                else if (shop is not null)
                {
                    Walk(new[] { shop.Room }, shop.Label);
                    long price = shop.PriceCopper!.Value;
                    buys[item] = Math.Max(buys.GetValueOrDefault(item), price);
                    purchases.Add(string.Create(CultureInfo.InvariantCulture, $"1 {ItemName(item)} at {shop.Label} ({shop.Room}) for {price} copper"));
                    actions.Add($"buy {ItemName(item)} at {shop.Label} ({shop.Room})");
                }
                else if (openKills.Count > 0)
                {
                    // One fight hands over everything its line gives, so the next item it
                    // covers is already held when its turn comes.
                    QuestItemSource kill = openKills[0];
                    Walk(openKills.Select(k => k.Room).Distinct().ToList(), kill.Label);
                    IReadOnlyList<int> hands = kill.Kill!.Hands(Held);
                    actions.Add($"kill {kill.Label} for {string.Join(", ", hands.Distinct().Select(ItemName))} ({at ?? kill.Room})");
                    foreach (int got in hands) held[got] = Held(got) + 1;
                    continue;
                }
                else
                {
                    string why = kills.Count > 0
                        ? $"{KillRefusal(kills[0], atStage, Held)}, which {step.Text} needs"
                        : $"no trusted source for {ItemName(item)}, which {step.Text} needs (drops aren't hunted)";
                    unsupported.Add(why);
                    firstProblem ??= why;
                    continue;
                }
                held[item] = Held(item) + 1;
            }

            Walk(step.Rooms, step.Text);
            actions.Add(step.Text);
            foreach (int item in step.TakesItems)
            {
                handIns.Add($"1 {ItemName(item)} ({step.Text})");
                handInIds.Add(item);
                held[item] = Held(item) - 1;
            }
            foreach (int item in step.GivesItems) held[item] = Held(item) + 1;
            atStage = step.SetsValue;
        }

        if (stage >= plan.CompleteValue) firstProblem = $"flag {plan.Flag} is already at {stage}: the quest is complete";
        QuestRunPreview preview = new(plan.Flag, plan.Step, plan.QuestName, firstProblem is null, firstProblem,
            actions, handIns, purchases, unsupported);
        return new Disclosure(preview, buys, handInIds, routeItems);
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

    private static string NoReading(int flag) =>
        string.Create(CultureInfo.InvariantCulture, $"no current reading of flag {flag} from the server");

    private string WentDown(int prior, int now) =>
        string.Create(CultureInfo.InvariantCulture,
            $"flag {_plan?.Flag} went down from {prior} to {now}: contradictory progress, the run won't guess");

    private static string Join(IReadOnlyList<string> items) => items.Count == 0 ? "none" : string.Join("; ", items);
}
