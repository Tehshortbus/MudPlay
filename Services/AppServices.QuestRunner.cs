using MudPlay.Game.Map;
using MudPlay.Game.Quests;
using MudPlay.Game.Quests.Runner;

namespace MudPlay.Services;

// The quest runner's adapters: every port bound to the member the rest of the client
// already uses for it, so a run walks with the walker, buys at the route cards' price,
// reads the flag the way the login sync does and engages through the @kill retarget.
public sealed partial class AppServices
{
    // Also hooks the inputs AppServices.cs doesn't forward: a whole `i` read (the only
    // pack a run's hand-in decision rests on) and a `buy` that bought nothing for a
    // reason other than the price.
    private QuestRunner BuildQuestRunner()
    {
        QuestRunner run = new(QuestRunPortsBound());
        Inventory.FullInventoryParsed += run.OnFullInventoryParsed;
        // A key a run is hunting is picked up wherever the floor shows it.
        GroundItems.SurveyUpdated += run.OnFloorSurveyed;
        Router.Subscribe(Patterns.KnownPatterns.UserBuyRefused, m => run.OnBuyNotMade(m.Text));
        Router.Subscribe(Patterns.KnownPatterns.UserBuyNotInShop, m => run.OnBuyNotMade(m.Text));
        // The game's refusal of an attack the run asked for: evil warnings on, or a
        // reason no setting changes.
        Router.Subscribe(Patterns.KnownPatterns.EvilWarningsRefusal, m => run.OnAttackRefused(m.Text));
        Router.Subscribe(Patterns.KnownPatterns.PlayerAttackRefused, m => run.OnAttackRefused(m.Text));
        // The loop a run farms an item on, ended by anything but the run itself.
        LoopRunner.Event += e =>
        {
            if (e.Kind is LoopEventKind.Stopped or LoopEventKind.Failed) run.OnLoopEnded(e.Detail, e.WillResume);
        };
        return run;
    }

    private QuestRunPorts QuestRunPortsBound() => new()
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
        Distance = (a, b, terms) => QuestRunRoutes.Steps(Bfs, Walker, Movement, terms, a, b),
        StepsToEach = (from, rooms, terms) => QuestRunRoutes.StepsToEach(Bfs, Walker, Movement, terms, from, rooms),
        // The jump a walk takes when no walking route leads there (Walker.WalkTo plans it
        // the same way): Rhudaur's rooms lie behind a key-or-picklocks door, so the walk in
        // is a `sys goto rhudaur` for a character with the goto power.
        SysGotoWay = (a, b) => Walker.SysGotoCardPlan(a, b, stepsToBeat: null) is { } jump
            ? (jump.Location.Name, jump.LandHops) : null,

        WalkTo = QuestRunWalk,
        WalkDestination = () => Walker.Destination,
        WalkJourney = () => Walker.Journey?.Destination,
        StopWalk = reason => Walker.Stop(reason),
        MovementBusy = QuestRunMovementBusy,
        RouteFetches = QuestRouteItems,
        // A door key the walk can't fetch by itself (only a chance drop): hunted round the
        // droppers' lairs nearest the door, on this side of it.
        KeyHunt = (from, to, terms) => QuestKeyHuntPlanner.Plan(
            QuestRunRoutes.Gates(Bfs, RoomGraph, Walker, Movement, terms, from, to),
            MonsterDrops, RoomGraph.GetRoom, from,
            room => Bfs.ComputeDistancesFrom(room, QuestRunRoutes.WalkFilter(Walker, Movement, terms)), QuestKeyHasCertainSource),
        TeleportsNeeded = (from, to, terms) => QuestRunRoutes.TeleportsNeeded(Bfs, RoomGraph, Walker, Movement, terms, from, to),
        RouteGates = (from, to, terms) => QuestRunRoutes.GateItems(Bfs, RoomGraph, Walker, Movement, terms, from, to),
        FarmLoops = QuestRunFarmLoops,
        StartLoop = QuestRunStartLoop,
        StopLoop = reason => LoopRunner.Stop(reason),
        LoopRunning = () => LoopRunner.State != LoopState.Idle ? LoopRunner.CurrentLoop?.Name : null,
        PartySize = QuestRunPartySize,
        EachCarries = (from, to, terms) => QuestRunRoutes.EachCarries(Bfs, RoomGraph, Walker, Movement, terms, from, to),
        Transports = () => GameData.Derived("quest transports", () => QuestTransport.Find(GameData, QuestRunMonsterRooms)),
        LairReadyAt = room => LairTimers.NextReadyAt(room),
        OnFloor = IsItemOnFloor,
        Collect = id =>
        {
            if (ItemNames.GetName(id) is { Length: > 0 } name) AutoGetItems.CollectNamed(name, 1, "a quest run's key hunt");
        },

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
        SpendableCopper = SpendableCopper,
        ReserveCopper = copper => Movement.ReservedCopper = copper,
        ShopOffers = QuestRunShopOffers,
        ItemName = id => ItemNames.GetName(id),
        // Hand-overs the game data holds outside the quest's own lines, and where an item's
        // droppers stand or lair as this run's walks can reach them.
        ItemGives = id => QuestItemSources.Gives(id, ItemSources, QuestRunMonsterRooms),
        QuestStepGiving = (item, flag) => QuestItemSources.QuestStepGiving(item, flag, ItemSources, QuestRunMonsterRooms, QuestRunTierName),
        ItemHunt = (item, count, from, terms) => QuestKeyHuntPlanner.PlanItem(item, count, MonsterDrops, ItemSources,
            RoomGraph.GetRoom, QuestRunMonsterRooms, from,
            room => Bfs.ComputeDistancesFrom(room, QuestRunRoutes.WalkFilter(Walker, Movement, terms)),
            monster => QuestRunPlanner.BringersOf(GameData, monster)),

        ArmTimer = (delay, action) => _ = Task.Delay(delay)
            .ContinueWith(_ => Avalonia.Threading.Dispatcher.UIThread.Post(action), TaskScheduler.Default),
        Now = () => DateTimeOffset.Now,
        Log = Log,
    };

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
    // The tier of a flag's chain whose steps reach a value: the first that completes at it
    // or above.
    private string? QuestRunTierName(int flag, int value)
    {
        int? classId = CompletedQuestBonuses.ResolveClassId(GameData, PlayerStats.Class);
        CrawledQuest? tier = QuestCrawler.Crawl(GameData, classId)
            .Where(q => q.Flag == flag && !q.IsProgressMark)
            .OrderBy(q => q.Step)
            .FirstOrDefault(q => (Quests.Resolve(q.Flag, q.Step).CompleteValueOverride ?? q.CompleteValue) is int complete && complete >= value);
        return tier is null ? null : ViewModels.CharacterWorkshop.QuestTextFormatter.Title(Quests, tier);
    }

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

    // Seam A. What a quest run's walk from one room to another fetches on its way:
    // nothing while a gate-free way exists (a run never buys a shortcut), else the gate
    // items the walk can come by itself — a free hand-over, a shop, a guaranteed summon,
    // never a trade. An item with no such source is the run's own to get before the
    // walk (QuestRunPorts.RouteGates), whatever kind of gate it opens.
    private IReadOnlyList<int> QuestRouteItems(RoomKey from, RoomKey to)
    {
        if (RouteChoicePlanner.Evaluate(Bfs, Movement, RoomGraph, from, to) is not { HasFreeRoute: false } route)
            return Array.Empty<int>();
        return RouteChoicePlanner.SourceableGateItems(route.Requirements, QuestWalkerFetches)
            .Where(QuestWalkerFetches).ToList();
    }

    // A gate's item the walker goes and gets by itself on a run's walk: a room command
    // summons a monster that always drops it, or an NPC hands it over for the asking. A
    // shop's is the run's own to buy (QuestRunShopOffers): it buys only where the item is
    // restocked for certain, at a price it showed before Start.
    private bool QuestWalkerFetches(int itemId)
        => SummonSourcesForItem(itemId).Count > 0 || DeterministicGiveExists(itemId);

    // Nothing to hunt for: the walker fetches it, or a shop that restocks it sells it.
    private bool QuestKeyHasCertainSource(int itemId)
        => QuestWalkerFetches(itemId) || ShopStock.ShopsRestocking(itemId).Count > 0;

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

    // Starts a loop of the library's for a run's farm: null once the loop engine has
    // taken it, else its own reason it didn't (the reason a start fails with is in the
    // Failed event it raises on the way out).
    private string? QuestRunStartLoop(string name)
    {
        if (Loops.Loops.FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)) is not { } loop)
            return $"no loop named '{name}' is loaded";
        if (LoopRunner.RefusalFor(loop) is { } refusal) return refusal;
        string? failure = null;
        void NoteFailure(LoopEvent e)
        {
            if (e.Kind == LoopEventKind.Failed) failure ??= e.Detail;
        }
        LoopRunner.Event += NoteFailure;
        bool started;
        try { started = LoopRunner.Start(loop); }
        finally { LoopRunner.Event -= NoteFailure; }
        return started ? null : failure ?? "it has fewer than two rooms";
    }

    // This character and the members following it, when it leads a party; 1 otherwise.
    // A member invited and not yet joined follows nobody.
    private int QuestRunPartySize() => PartyState.IsInParty && PartyState.SelfIsLeader
        ? 1 + PartyState.Members.Count(m => !m.IsSelf && !m.IsInvited)
        : 1;

    // Null when the walk is under way, else the walker's own reason it isn't.
    private string? QuestRunWalk(RoomKey to, IReadOnlyCollection<(RoomKey From, RoomKey To)> allowed)
    {
        if (RoomTracker.State.CurrentRoom?.Key is not { } here) return "the current room isn't known";
        IReadOnlyList<int> items = QuestRouteItems(here, to);
        // Leading a party, the items each member has to carry across go on the journey's
        // order as well: that is what has the party counted and the leader's spare
        // copies handed out before the exit (PartyPathItemGate).
        if (QuestRunPartySize() > 1)
            items = items.Concat(QuestRunRoutes.EachCarries(Bfs, RoomGraph, Walker, Movement,
                new QuestRunWalkTerms(allowed, Array.Empty<int>()), here, to)).Distinct().ToList();
        if (items.Count == 0) return QuestRunWalkStart.Start(Walker, () => Walker.WalkTo(to, alsoAllowTeleports: allowed));
        Log.Info(QuestRunner.LogCategory, $"walk {here} -> {to} fetches item(s) {string.Join(", ", items)} on the way");
        return QuestRunWalkStart.Start(Walker,
            () => Walker.WalkTo(to, planThroughAcquirableGates: true, fetch: NewJourneyFetch(items), alsoAllowTeleports: allowed));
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

    // What keeps the character busy staying alive: the run waits for it, and sends nothing meanwhile.
    private string? QuestRunSurvivalBusy()
    {
        if (AutoModeController.KillSwitchEngaged) return "the master switch (Auto-All) is off";
        if (Health.IsFleeing) return "fleeing";
        if (CombatTracker.IsServerEngaged) return "in combat";
        if (CombatTracker.HasEngageableHostiles) return "hostile monsters here";
        if (Health.IsRecoveringRest || Health.RestInFlight) return "resting";
        return null;
    }

    // Each shop that stocks the item, priced as the route cards price it.
    private IReadOnlyList<QuestItemSource> QuestRunShopOffers(int itemId)
    {
        string? name = ItemNames.GetName(itemId);
        if (string.IsNullOrWhiteSpace(name)) return Array.Empty<QuestItemSource>();
        List<QuestItemSource> offers = new();
        // Only a shop that restocks the item for certain: one that trickles it, or sells
        // it only when a player has sold it one, has it now and then at best.
        IReadOnlyCollection<int> restocking = ShopStock.ShopsRestocking(itemId);
        foreach (RoomKey room in ShopRoomsSellingItem(itemId))
        {
            if (RoomGraph.GetRoom(room) is not { } at || !restocking.Contains(at.Shop)) continue;
            string shop = RoomGraph.GetRoom(room)?.Name ?? $"the shop at {room}";
            offers.Add(new QuestItemSource(QuestItemSourceKind.Buy, itemId, room, $"buy {name}", shop,
                PathItemBuyCost(itemId, room)));
        }
        return offers;
    }
}
