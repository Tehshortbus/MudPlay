using MudPlay.Game.Map;
using MudPlay.Game.Quests;
using MudPlay.Game.Quests.Runner;

namespace MudPlay.Services;

// The quest runner's adapters: every port bound to the member the rest of the client
// already uses for it, so a run walks with the walker (whose path-item engines get what
// its steps need on the way), hunts with Auto-Lair, reads the flag the way the login sync
// does and engages through the @kill retarget.
public sealed partial class AppServices
{
    // Also hooks the inputs AppServices.cs doesn't forward: a whole `i` read (the only
    // pack a run's hand-in decision rests on), the game's refusal of an attack, and
    // Auto-Lair stopping while a run hunts with it.
    private QuestRunner BuildQuestRunner()
    {
        QuestRunner run = new(QuestRunPortsBound(() =>
            QuestTaskRun is { Running: true } ? "the daily or weekly task run" : QuestRunMovementBusy()));
        Inventory.FullInventoryParsed += run.OnFullInventoryParsed;
        // The game's refusal of an attack the run asked for: evil warnings on, or a
        // reason no setting changes.
        Router.Subscribe(Patterns.KnownPatterns.EvilWarningsRefusal, m => run.OnAttackRefused(m.Text));
        Router.Subscribe(Patterns.KnownPatterns.PlayerAttackRefused, m => run.OnAttackRefused(m.Text));
        // The engine a run farms with stopping by itself: a bank or sell trip stops either
        // only to start it again.
        AutoLair.ActiveChanged += active =>
        {
            if (!active && !AutoLair.StoppedForResume) run.OnHuntEnded("Auto-Lair stopped; its program-log lines say why");
        };
        LoopRunner.Event += e =>
        {
            // A start that fails is answered by QuestRunStartHunt's own return.
            if (e.Kind is LoopEventKind.Stopped or LoopEventKind.Failed && !e.WillResume && !_questFarmStarting)
                run.OnHuntEnded(e.Detail);
        };
        return run;
    }

    // A task run walks, hunts and fights through the quest run's ports; the two never run
    // at once.
    private Game.Quests.Tasks.QuestTaskRunner BuildQuestTaskRunner()
    {
        Game.Quests.Tasks.QuestTaskRunner run = new(QuestRunPortsBound(QuestRunMovementBusy), QuestTasks,
            () => PlayerStats.Level,
            () => QuestRun.Status.State is QuestRunState.Starting or QuestRunState.Running ? "a quest run" : null);
        LoopRunner.Event += e =>
        {
            if (e.Kind is LoopEventKind.Stopped or LoopEventKind.Failed && !e.WillResume && !_questFarmStarting)
                run.OnHuntEnded(e.Detail);
        };
        DeathWatcher.PlayerDied += run.OnPlayerDied;
        Profile.ProfileLoaded += _ => run.OnIdentityChanged();
        GameData.ActiveSetChanged += _ => run.OnIdentityChanged();
        return run;
    }

    // movementBusy: why movement belongs to something else (QuestRunPorts.MovementBusy).
    private QuestRunPorts QuestRunPortsBound(Func<string?> movementBusy) => new()
    {
        GameData = GameData,

        QuestFor = QuestRunTargetFor,
        Ineligible = QuestRunIneligible,
        MonsterRooms = QuestRunMonsterRooms,
        EvilPoints = () => Alignment.SelfEvilPoints(GameData.ActiveRealm) is { } range ? (range.Lo, range.Hi) : null,
        AskAlignment = () => SendGameCommand("who"),

        ReadFresh = QuestFlagSync.ReadAsync,
        Epoch = () => QuestFlagSync.Epoch,
        CannotRead = QuestFlagSync.CannotRead,
        ExpectResponse = StockQuestResponses.Expect,
        RecordGuide = (flag, value) => QuestFlagSync.MarkObserved(new Dictionary<int, int> { [flag] = value }),

        // The game-data set is part of who the run is for: its plan is that set's quest graph.
        Identity = () => Profile.CurrentProfileName is { } name
            ? $"{Profile.CurrentBbsName}/{Profile.Current?.Realm}/{name}/{GameData.ActiveSet}"
            : null,
        CurrentRoom = () => RoomTracker.State.CurrentRoom?.Key,
        Distance = (a, b) => Bfs.DistanceBetween(a, b, Walker.AutomaticWalkFilter()),
        Distances = QuestRunDistances,
        RoomsNamed = QuestRunRoomsNamed,
        LairRooms = RoomSearch.LairRooms,
        HasLair = QuestRunHasLair,
        // The jump a walk takes when no walking route leads there (Walker.WalkTo plans it
        // the same way): Rhudaur's rooms lie behind a key-or-picklocks door, so the walk in
        // is a `sys goto rhudaur` for a character with the goto power.
        SysGotoWay = (a, b) => Walker.SysGotoCardPlan(a, b, stepsToBeat: null) is { } jump
            ? (jump.Location.Name, jump.LandHops) : null,
        NoRouteReason = Walker.RefusedTeleportReason,
        GuideWaits = QuestRunGuideWaits,

        WalkTo = QuestRunWalk,
        WalkDestination = () => Walker.Destination,
        WalkJourney = () => Walker.Journey?.Destination,
        StopWalk = reason => Walker.Stop(reason),
        MovementBusy = movementBusy,

        HasCertainSource = QuestRunHasCertainSource,
        FarmLoop = id => QuestRunFarmLoops(id).FirstOrDefault()?.Name,
        DropperLairs = QuestRunDropperLairs,
        GateItems = QuestRunGateItems,
        PartyCopies = QuestRunPartySize,
        StartHunt = QuestRunStartHunt,
        StopHunt = QuestRunStopHunt,

        SurvivalBusy = QuestRunSurvivalBusy,
        Fighting = () => CombatTracker.IsServerEngaged || CombatTracker.HasEngageableHostiles,
        AutoCombatOn = () => !AutoModeController.KillSwitchEngaged
            && ReadAutoModeFlag(d => d.AutoCombat) && !CombatSuppressedInCurrentRoom(),
        MonsterHere = id => RoomClassifier.Current?.Entities
            .FirstOrDefault(e => e.Kind == Game.Combat.EntityKind.Monster && e.MonsterNumber == id) is { RawName: { Length: > 0 } shown }
            ? shown : null,
        Engage = name => Combat.RetargetTo(name),

        Send = cmd => SendGameCommand(cmd),
        CarriedCount = CountItemHeld,
        InventoryLoaded = () => Inventory.IsLoaded,
        RefreshInventory = () => SendGameCommand("i"),
        ItemName = id => ItemNames.GetName(id),

        ArmTimer = (delay, action) => _ = Task.Delay(delay)
            .ContinueWith(_ => Avalonia.Threading.Dispatcher.UIThread.Post(action), TaskScheduler.Default),
        Now = () => DateTimeOffset.Now,
        Log = Log,
    };

    // A task note's area ("every Sewer Tunnel room counts"): the rooms of that name, and
    // those it heads ("Sewer Tunnel, Dead End").
    private IReadOnlyList<RoomKey> QuestRunRoomsNamed(string area) => RoomGraph.Rooms
        .Where(r => r.Name.Equals(area, StringComparison.OrdinalIgnoreCase)
            || r.Name.StartsWith(area + ",", StringComparison.OrdinalIgnoreCase))
        .Select(r => r.Key).ToList();

    private bool QuestRunHasLair(RoomKey key)
    {
        if (RoomGraph.GetRoom(key) is not { RawLairTag: { Length: > 0 } tag }) return false;
        Game.Map.RoomTooltipBuilder.ParseLairTag(tag, out _, out IReadOnlyList<int> monsters);
        return monsters.Count > 0;
    }

    private IReadOnlyList<RoomKey> QuestRunMonsterRooms(int monster) =>
        RoomSearch.QuestKillRooms().TryGetValue(monster, out IReadOnlyList<RoomKey>? rooms) ? rooms : Array.Empty<RoomKey>();

    // The quest the journal shows under (flag, step) for this character's class, its
    // journal title, and the value it reads complete at (the Quest editor's override first).
    private QuestRunTarget? QuestRunTargetFor(int flag, int step)
    {
        int? classId = CompletedQuestBonuses.ResolveClassId(GameData, PlayerStats.Class);
        if (QuestCrawler.Crawl(GameData, classId).FirstOrDefault(q => q.Flag == flag && q.Step == step) is not { } quest)
            return null;
        Models.Profile.QuestDefinition def = Quests.Resolve(flag, step);
        return new QuestRunTarget(quest, ViewModels.CharacterWorkshop.QuestTextFormatter.Title(Quests, quest),
            def.CompleteValueOverride ?? quest.CompleteValue, classId, QuestRunRaceId());
    }

    private int? QuestRunRaceId() =>
        GameData.FindRowByName("Races", PlayerStats.Race) is { } race
        && race.TryGetProperty("Number", out GameValue n) && n.ValueKind == System.Text.Json.JsonValueKind.Number
        && n.TryGetInt32(out int r) && r > 0 ? r : null;

    // Why this character can't take the quest, by the journal's own rules (class, race,
    // the alignment chain the player declared, the Quest editor's class limit, level).
    private string? QuestRunIneligible(CrawledQuest quest)
    {
        Models.Profile.QuestDefinition def = Quests.Resolve(quest.Flag, quest.Step);
        if (def.Blocked) return "it is marked blocked in Edit Quests";
        int? classId = CompletedQuestBonuses.ResolveClassId(GameData, PlayerStats.Class);
        int? raceId = QuestRunRaceId();
        Models.Profile.CharacterProfile? p = Profile.Current;
        if (QuestEligibilityResolver.IsIneligible(quest, classId, raceId, def.ClassRestrict,
                p?.QuestAlignGood ?? false, p?.QuestAlignNeutral ?? false, p?.QuestAlignEvil ?? false))
            return "its class, race or alignment chain isn't this character's";
        int level = def.RequiredLevel ?? quest.RequiredLevel;
        return level > PlayerStats.Level ? $"it needs level {level}" : null;
    }

    // Null when the walk is under way, else the walker's own reason it isn't. The walk
    // fetches what any automatic walk fetches for its own gates (LoopApproachFetch) and
    // the items the run asked for, through the path-item engines: the journey's fetch
    // order is their consent, and each item is posted as a need for its copies.
    // throughGates: the run has seen to every item the only way there wants (its fetch
    // order carries them), so the walk is planned through those gates. Quest items such
    // as the titanium fork are never fetched by a walk on its own (GAME_MECHANICS "Route
    // gate items — crossing vs acquiring, required vs optional, reliable vs unreliable");
    // a run's Start is the player's word for its quest's (user, 2026-12-04).
    private string? QuestRunWalk(RoomKey to, IReadOnlyDictionary<int, int> fetch, bool throughGates)
    {
        if (RoomTracker.State.CurrentRoom?.Key is not { } here) return "the current room isn't known";
        JourneyFetch? gates = LoopApproachFetch(here, to, "quest run walk");
        List<int> items = (gates?.Items ?? Array.Empty<int>()).Concat(fetch.Keys).Distinct().ToList();
        if (items.Count == 0) return QuestRunWalkStart.Start(Walker, () => Walker.WalkTo(to));
        string? refused = QuestRunWalkStart.Start(Walker,
            () => Walker.WalkTo(to, planThroughAcquirableGates: gates is not null || throughGates, fetch: NewJourneyFetch(items)));
        if (refused is null)
            foreach ((int item, int copies) in fetch) PathItemDemand.OnPathItemsRequired(new[] { item }, copies);
        return refused;
    }

    // An item the walk's path-item engines get for certain: a summon that always drops it,
    // a free hand-over, or a shop slot that always restocks it (GAME_MECHANICS "Shop stock
    // & restock data": a trickling slot is no source for a run).
    private bool QuestRunHasCertainSource(int itemId)
        => SummonSourcesForItem(itemId).Count > 0 || DeterministicGiveExists(itemId)
           || ShopStock.ShopsRestocking(itemId).Count > 0;

    // The lairs an item's droppers spawn in that an automatic walk reaches, nearest first.
    private IReadOnlyList<RoomKey> QuestRunDropperLairs(int itemId)
    {
        HashSet<RoomKey> lairs = MonsterDrops.DroppersOf(itemId)
            .Where(d => d.DropPercent > 0)
            .SelectMany(d => MonsterDrops.SpawnRoomsOf(d.MonsterId))
            .Where(r => RoomGraph.GetRoom(r) is { HasLair: true })
            .ToHashSet();
        if (lairs.Count == 0 || RoomTracker.State.CurrentRoom?.Key is not { } here) return Array.Empty<RoomKey>();
        IReadOnlyDictionary<RoomKey, int> steps = QuestRunDistances(here, lairs);
        return lairs.Where(steps.ContainsKey).OrderBy(r => steps[r]).ToList();
    }

    // Steps from one room to each of some rooms by an automatic walk's rules, the rooms
    // with no way to them left out (the search reports the rooms it passed as well).
    private IReadOnlyDictionary<RoomKey, int> QuestRunDistances(RoomKey from, IReadOnlyCollection<RoomKey> rooms)
    {
        IReadOnlyDictionary<RoomKey, int> found = Bfs.ComputeDistancesTo(from, rooms, Walker.AutomaticWalkFilter());
        return rooms.Where(found.ContainsKey).Distinct().ToDictionary(r => r, r => found[r]);
    }

    // The items gating the walk from one room to another with no free way round them,
    // carried or not: a quest run gets each before it walks. None when the way also
    // crosses a room hazard: its counter is the walk's own to see to (LoopApproachFetch),
    // and a walk planned through every gate would walk into it without one.
    private IReadOnlyList<int> QuestRunGateItems(RoomKey from, RoomKey to)
    {
        if (RouteChoicePlanner.Evaluate(Bfs, Movement, RoomGraph, from, to) is not { HasFreeRoute: false } route
            || route.Requirements.Any(r => r.Kind == RouteRequirementKind.HazardProtection && !r.Carried))
            return Array.Empty<int>();
        return route.Requirements
            .Where(r => r.Kind != RouteRequirementKind.HazardProtection)
            .SelectMany(r => r.ItemIds)
            .Where(id => id > 0)
            .Distinct().ToList();
    }

    // The waits the quest's written guide puts ahead of its steps (QuestChecklistProofs
    // reads which step each guide line names, as Quest Status does), by step value.
    private IReadOnlyDictionary<int, TimeSpan> QuestRunGuideWaits(CrawledQuest quest)
    {
        Models.Profile.QuestDefinition def = Quests.Resolve(quest.Flag, quest.Step);
        if (string.IsNullOrWhiteSpace(def.Steps)) return new Dictionary<int, TimeSpan>();
        int? classId = CompletedQuestBonuses.ResolveClassId(GameData, PlayerStats.Class);
        IReadOnlyList<ViewModels.CharacterWorkshop.QuestDraftLine> draft = ViewModels.CharacterWorkshop.QuestTextFormatter
            .DraftLines(GameData, quest, RoomSearch.QuestKillRooms(), ItemSources, MonsterDrops, classId);
        return ViewModels.CharacterWorkshop.QuestChecklistProofs.OfWritten(def.Steps, draft).Waits;
    }

    // The loops of the game data's library made for farming an item: named for it, and
    // passing through rooms its droppers turn up in (QuestFarmLoop.Find). A loop's rooms
    // are its waypoints and the rooms its circuit runs through between them.
    private IReadOnlyList<QuestFarmLoop> QuestRunFarmLoops(int itemId)
    {
        if (ItemNames.GetName(itemId) is not { Length: > 0 } name) return Array.Empty<QuestFarmLoop>();
        List<Loop> named = Loops.Loops.Where(l => QuestFarmLoop.NamedFor(l.Name, name)).ToList();
        if (named.Count == 0) return Array.Empty<QuestFarmLoop>();
        List<(string Name, int Percent, IReadOnlyCollection<RoomKey> Rooms)> droppers = MonsterDrops.DroppersOf(itemId)
            .Where(d => d.DropPercent > 0)
            .Select(d => (d.MonsterName, d.DropPercent, (IReadOnlyCollection<RoomKey>)MonsterDrops.SpawnRoomsOf(d.MonsterId)))
            .ToList();
        return QuestFarmLoop.Find(name, named.Select(l => (l.Name, (IReadOnlyList<RoomKey>)LoopExpander
            .ResolveCycleRoomKeys(l.Waypoints, Bfs, RoomGraph, Movement, LoopLegMemo.Of(RoomGraph))
            .Concat(l.Waypoints.Select(w => w.Key)).Distinct().ToList())), droppers);
    }

    // This character and the members following it, when it leads a party; 1 otherwise.
    // A member invited and not yet joined follows nobody.
    private int QuestRunPartySize() => PartyState.IsInParty && PartyState.SelfIsLeader
        ? 1 + PartyState.Members.Count(m => !m.IsSelf && !m.IsInvited)
        : 1;

    // The rooms a quest run's kill loop for these monsters runs through (QuestKillLoop),
    // shown on the map: the nearest to where the character stands, or the first of them
    // while the room isn't known.
    public void ShowKillLoopRooms(IReadOnlyList<int> monsters)
    {
        ArgumentNullException.ThrowIfNull(monsters);
        List<RoomKey> rooms = monsters.SelectMany(QuestRunMonsterRooms).Distinct().ToList();
        IReadOnlyList<RoomKey> loop = RoomTracker.State.CurrentRoom?.Key is { } here
            ? QuestKillLoop.Nearest(rooms, QuestRunDistances(here, rooms), QuestKillLoop.Rooms)
            : rooms.Take(QuestKillLoop.Rooms).ToList();
        Log.Info(QuestRunner.LogCategory, $"Showing {loop.Count} kill-loop room(s) of {rooms.Count} on the map.");
        ShowRoomsOnMap(loop);
    }

    // The farm a quest run has under way, and the player's own Auto-Lair marks it set
    // aside, put back when it ends; null with no farm.
    private (QuestRunHunt Hunt, IReadOnlyDictionary<RoomKey, int?> Marks, string? MarkedOn)? _questFarm;
    private bool _questFarmStarting;

    // A library loop, or the run's own through a hunt's circuit, goes to the loop engine;
    // lairs to Auto-Lair, over the player's own marks, which are set aside.
    private string? QuestRunStartHunt(QuestRunHunt hunt)
    {
        if (AutoLair.IsActive) return "Auto-Lair is already running";
        // Starting a loop stops one under way, and that stop would read as the farm's own.
        if (LoopRunner.State != LoopState.Idle) return "a loop is already running";
        Loop? circuit = hunt.Circuit is { } rooms
            ? new Loop { Name = hunt.Label, Waypoints = rooms.Select(r => new LoopWaypoint { Room = r.ToString() }).ToList() }
            : null;
        if (circuit is not null || hunt.Loop is not null)
        {
            if ((circuit ?? Loops.Loops.FirstOrDefault(l => string.Equals(l.Name, hunt.Loop, StringComparison.OrdinalIgnoreCase))) is not { } loop)
                return $"no loop named '{hunt.Loop}' is loaded";
            if (LoopRunner.RefusalFor(loop) is { } refusal) return refusal;
            string? failure = null;
            void NoteFailure(LoopEvent e)
            {
                if (e.Kind == LoopEventKind.Failed) failure ??= e.Detail;
            }
            _questFarm = (hunt, AutoLair.Overrides, AutoLair.MarksGameData);
            LoopRunner.Event += NoteFailure;
            bool started;
            _questFarmStarting = true;
            try { started = LoopRunner.Start(loop); }
            finally
            {
                _questFarmStarting = false;
                LoopRunner.Event -= NoteFailure;
            }
            if (started) return null;
            _questFarm = null;
            return failure ?? "it has fewer than two rooms";
        }
        _questFarm = (hunt, AutoLair.Overrides, AutoLair.MarksGameData);
        AutoLair.Clear();
        foreach (RoomKey lair in hunt.Lairs) AutoLair.Mark(lair);
        if (AutoLair.Start(hunt.Label)) return null;
        QuestRunStopHunt("it didn't start");
        return "it didn't start; its program-log lines say why";
    }

    private void QuestRunStopHunt(string reason)
    {
        if (_questFarm is not { } held) return;
        _questFarm = null;
        if (held.Hunt.Loop is not null || held.Hunt.Circuit is not null)
        {
            LoopRunner.Stop($"quest run: {reason}");
            // As for Auto-Lair below: the farm is the run's, which revalidates first.
            string farmed = held.Hunt.Loop ?? held.Hunt.Label;
            if (string.Equals(LoopRunner.PendingReconnectResumeName, farmed, StringComparison.OrdinalIgnoreCase))
                LoopRunner.ClearPendingReconnectResume();
            Log.Info(QuestRunner.LogCategory, $"Farm on the loop '{held.Hunt.Loop ?? held.Hunt.Label}' over ({reason}).");
            return;
        }
        AutoLair.Stop($"quest run: {reason}");
        // A drop sets the run aside to start again on reconnect; the hunt is the quest
        // run's, which revalidates first, so it isn't started again by itself.
        if (AutoLair.LastRunLairName == held.Hunt.Label) AutoLair.ClearPendingReconnectResume();
        AutoLair.Clear();
        if (held.Marks.Count > 0) AutoLair.RestoreMarks(held.Marks, held.MarkedOn);
        Log.Info(QuestRunner.LogCategory, $"Auto-Lair farm over ({reason}): {held.Marks.Count} mark(s) of the player's put back.");
    }

    // Movement that belongs to someone else: the master switch, a loop, Auto-Lair, an
    // errand, or a walk under way. The run asks only before it starts a walk of its
    // own, when none of its own is under way.
    private string? QuestRunMovementBusy()
    {
        if (AutoModeController.KillSwitchEngaged) return "the master switch (Auto-All) being off";
        if (AutoLair.IsActive) return "Auto-Lair";
        if (ErrandOwnsWalk()) return "an errand (deposit or sell trip)";
        if (ShopSpells.IsBusy) return "the spell-shop trip";
        if (MovementControl.IsActive || Walker.State != WalkState.Idle) return "a loop or walk under way";
        return null;
    }

    // What keeps the character busy: the run waits for it, and sends nothing meanwhile.
    // The movement coordinator's holds are the ones every engine waits on (combat, rest,
    // meditation, Auto-All off, looting, a gear swap, a party wait), worded as the
    // navigation strip words them; fleeing, hostiles not yet fought and a rest command
    // still on its way assert no hold of their own.
    private string? QuestRunSurvivalBusy()
    {
        if (Health.IsFleeing) return "fleeing";
        if (MovementCoordinator.IsPaused || Conditions.IsMovementPrevented)
            return ViewModels.Navigation.NavActivity.Describe(
                MovementCoordinator.AssertedGates, MovementCoordinator.IsPaused, Conditions.IsMovementPrevented).Text;
        if (CombatTracker.IsServerEngaged || CombatTracker.HasEngageableHostiles) return "in combat";
        if (Health.RestInFlight) return "resting";
        return null;
    }
}
