using System.Globalization;
using MudPlay.Game.Map;
using MudPlay.Game.Quests;
using MudPlay.Game.Quests.Runner;

namespace MudPlay.Services;

// The quest runner's adapters: every port bound to the member the rest of the client
// already uses for it, so a run walks with the walker (whose path-item engines get what
// its steps need on the way), farms on the loop engine, reads the flag the way the login sync
// does and engages through the @kill retarget.
public sealed partial class AppServices
{
    // Also hooks the inputs AppServices.cs doesn't forward: a whole `i` read (the only
    // pack a run's hand-in decision rests on), the game's refusal of an attack, and
    // the loop engine stopping while a run farms with it.
    private QuestRunner BuildQuestRunner()
    {
        QuestRunner run = new(QuestRunPortsBound(() =>
            QuestTaskRun is { Running: true } ? "the daily or weekly task run"
            : KeyCraft is { Running: true } ? KeyCraftRun
            : QuestRunMovementBusy()));
        Inventory.FullInventoryParsed += run.OnFullInventoryParsed;
        // The game's refusal of an attack the run asked for: evil warnings on, or a
        // reason no setting changes.
        Router.Subscribe(Patterns.KnownPatterns.EvilWarningsRefusal, m => run.OnAttackRefused(m.Text));
        Router.Subscribe(Patterns.KnownPatterns.PlayerAttackRefused, m => run.OnAttackRefused(m.Text));
        Router.Subscribe(Patterns.KnownPatterns.RequiredToHitRefusal, m => run.OnWeaponRefused(m.Text));
        // The game called off the wait of an exit, which a run sends to get out of a maze.
        Router.Subscribe(Patterns.KnownPatterns.RealmExitInterrupted, _ => run.OnExitCalledOff());
        // A drop the run is out for lies on the floor with no line of its own: the survey
        // of the room shows it, and the run picks it up.
        GroundItems.SurveyUpdated += run.OnFloorSurveyed;
        // A solve the walker handed the run's walk to ended: by its own word through the
        // walker when it arrived or failed, without one when it was stopped.
        MazeSolver.StateChanged += () => { if (!MazeSolver.Active) run.OnSolveEnded(); };
        PyramidSolver.StateChanged += () => { if (!PyramidSolver.Active) run.OnSolveEnded(); };
        // The loop a run farms on stopping by itself: a bank or sell trip stops it only
        // to start it again.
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
            () => QuestRun.Status.State is QuestRunState.Starting or QuestRunState.Running ? "a quest run"
                : KeyCraft is { Running: true } ? KeyCraftRun
                : null);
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

    private const string KeyCraftRun = "the key run";

    // The key run farms, walks and fights through the quest run's ports too, and holds
    // the character as they do: none of the three starts while another is under way.
    // The toolbar's Stop ends it with the walk or loop it has going.
    private Game.Quests.Crafts.KeyCraftRunner BuildKeyCraftRunner()
    {
        Game.Quests.Crafts.KeyCraftRunner run = new(QuestRunPortsBound(QuestRunMovementBusy),
            roomClear: () => RoomClassifier.Current?.Entities.Any(e => e.Kind == Game.Combat.EntityKind.Monster) != true,
            walk: (to, onFoot) => QuestRunWalkStart.Start(Walker,
                () => onFoot ? Walker.WalkTo(to, avoidTeleports: true) : Walker.WalkTo(to, preferTeleportFree: true)),
            otherRun: () => QuestRun.Status.State is QuestRunState.Starting or QuestRunState.Running ? "a quest run"
                : QuestTaskRun.Running ? "the daily or weekly task run"
                : null,
            notice: WriteTerminalNotice);
        LoopRunner.Event += e =>
        {
            if (e.Kind is LoopEventKind.Stopped or LoopEventKind.Failed && !e.WillResume && !_questFarmStarting)
                run.OnHuntEnded(e.Detail);
        };
        GroundItems.SurveyUpdated += run.OnFloorSurveyed;
        MovementControl.Stopping += () => run.Stop(MovementControl.GameDataChangeStop ?? "stopped by the user");
        DeathWatcher.PlayerDied += run.OnPlayerDied;
        Profile.ProfileLoaded += _ => run.OnIdentityChanged();
        GameData.ActiveSetChanged += _ => run.OnIdentityChanged();
        return run;
    }

    // The card that gets the key a walk stops for at a key door, when every item the pack
    // is short of drops from a monster: a key made in a room on the way there from items
    // put in in order (KeyRecipeReader), or a key that only drops (the black star key, the
    // black serpent key; user, 2026-12-07), farmed near the door. A key the walk can
    // already fetch (DoorKeyFetchableIfPicked) has its own way and gets no card.
    // path: the walk to the room before the door, source first. onFoot: the walk to the
    // door took no teleport, so neither do the run's.
    public KeyCraftCard? PlanKeyCraft(BlockedRoutePlan block, IReadOnlyList<RoomKey> path, bool onFoot)
    {
        ArgumentNullException.ThrowIfNull(block);
        return block.BlockExit.KeyItemId is > 0 and var key ? PlanKeyCraft(key, block.StopRoom, path, onFoot) : null;
    }

    public KeyCraftCard? PlanKeyCraft(int key, RoomKey door, IReadOnlyList<RoomKey> path, bool onFoot)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (CountItemHeld(key) > 0) return null;
        Game.Quests.Crafts.KeyRecipe? recipe = KeyRecipeFor(key);
        if (recipe is null)
        {
            if (DoorKeyFetchableIfPicked(key)) return null;
            recipe = Game.Quests.Crafts.KeyRecipe.Dropped(key, door);
        }
        int at = path.ToList().IndexOf(recipe.Room);
        if (at < 0) return null;
        Dictionary<int, int> shortOf = recipe.Needs
            .Select(kv => (Item: kv.Key, Short: kv.Value - CountItemHeld(kv.Key)))
            .Where(n => n.Short > 0).ToDictionary(n => n.Item, n => n.Short);
        if (shortOf.Keys.Any(item => !MonsterDrops.DroppersOf(item).Any(d => d.DropPercent > 0))) return null;
        List<KeyDropper> droppers = recipe.IsDropped
            ? MonsterDrops.DroppersOf(key).Where(d => d.DropPercent > 0)
                .GroupBy(d => d.MonsterId).Select(g => g.MaxBy(d => d.DropPercent)!)
                .OrderByDescending(d => d.DropPercent).ThenBy(d => d.MonsterName, StringComparer.OrdinalIgnoreCase)
                .Select(d => new KeyDropper(d.MonsterName, d.DropPercent)).ToList()
            : new List<KeyDropper>();
        string room = RoomGraph.GetRoom(recipe.Room)?.Name is { Length: > 0 } name ? $"{name} ({recipe.Room})" : recipe.Room.ToString();
        return new KeyCraftCard(recipe, path.Take(at + 1).ToList(), shortOf, room, droppers, onFoot);
    }

    // How the game data makes a key in a room from items put in in order, or null.
    private Game.Quests.Crafts.KeyRecipe? KeyRecipeFor(int key) =>
        GameData.FindRowByNumber("Items", key) is { } row
        && row.TryGetProperty("Obtained From", out GameValue from) && from.ValueKind == System.Text.Json.JsonValueKind.String
            ? Game.Quests.Crafts.KeyRecipeReader.Find(key, from.GetString(),
                room => RoomGraph.GetRoom(room) is { Cmd: > 0 } r ? TBInfo.GetEntry(r.Cmd)?.Action : null)
            : null;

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
        DistancesThroughGates = QuestRunDistancesThroughGates,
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
        StopBeforeBoss = room => BossStopRooms().Contains(room) ? BossInRoom(room) ?? "a boss" : null,
        // The walker hands a walk into the Warped Asylum to the maze solver, and one up
        // the Great Pyramid to the pyramid solver, and goes idle for it: the room the
        // solve is for is where that walk is going, and stopping the walk ends the solve.
        WalkDestination = () => MazeSolver.Goal ?? PyramidSolver.Goal ?? Walker.Destination,
        WalkJourney = () => Walker.Journey?.Destination,
        StopWalk = reason =>
        {
            Walker.Stop(reason);
            MazeSolver.Cancel(reason);
            PyramidSolver.Cancel(reason);
        },
        MovementBusy = movementBusy,
        TakeMovement = QuestRunTakeMovement,
        MazeMouth = room => MazeIndex.TryGetEntrance(room, out RoomKey mouth, out _) ? mouth : null,
        MazeSolverOn = () => MazeSolver.Enabled,
        Following = () => PartyState.IsInParty && !PartyState.SelfIsLeader,
        RelogParty = () => PartyBroadcaster.Broadcast("@relog", skipInvited: true),
        ClimbTo = QuestRunClimbTo,
        LeaveAndEnterGame = QuestRunLeaveAndEnterGame,
        EmptiedRoomLanding = room => RoomGraph.GetRoom(room) is { Spell: > 0 } spelled
            ? QuestRunPlanner.EmptiedRoomLanding(GameData, spelled.Spell) : null,

        HasCertainSource = QuestRunHasCertainSource,
        FarmLoop = id => QuestRunFarmLoops(id).FirstOrDefault()?.Name,
        DropperLairs = QuestRunDropperLairs,
        Droppers = id => MonsterDrops.DroppersOf(id).Where(d => d.DropPercent > 0).Select(d => d.MonsterId).Distinct().ToList(),
        DropKills = QuestRunDropKills,
        ItemOnFloor = IsItemOnFloor,
        Trades = QuestRunTrades,
        KeptOutOfFights = id => KeepsOutOfFights(MonsterOverlaySeed.Resolve(Resolver, id)),
        GateWays = QuestRunGateWays,
        FetchFirst = QuestRunFetchFirst,
        PartyCopies = QuestRunPartySize,
        PartyFlags = (flag, window) => PartyQuests.QueryFlagAsync(flag, window),
        PartyTasks = (kind, window) => PartyQuests.QueryTasksAsync(kind, window),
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
        RollSkill = QuestRunRollSkill,
        WieldedWeapon = () => Inventory.IsLoaded
            ? Inventory.Snapshot.EquippedItems.FirstOrDefault(w => w.Slot == Game.Inventory.EquippedItem.WeaponHand).Name
            : null,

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
    private string? QuestRunWalk(RoomKey to, IReadOnlyDictionary<int, int> fetch, IReadOnlyCollection<int>? goesRound, bool enterBossRoom)
    {
        if (RoomTracker.State.CurrentRoom?.Key is not { } here) return "the current room isn't known";
        JourneyFetch? gates = LoopApproachFetch(here, to, "quest run walk");
        List<int> items = (gates?.Items ?? Array.Empty<int>()).Concat(fetch.Keys).Distinct().ToList();
        RoomKey? enter = enterBossRoom ? to : null;
        if (items.Count == 0) return QuestRunWalkStart.Start(Walker, () => Walker.WalkTo(to), enter);
        // A walk planned through its gates takes every gate for open, so it is told
        // which the run's way goes round: left to itself it takes the shortest way and
        // stands at a gate nothing was got for.
        string? refused = QuestRunWalkStart.Start(Walker,
            () => Walker.WalkTo(to, planThroughAcquirableGates: gates is not null || goesRound is not null,
                keepGatesClosedFor: goesRound is { Count: > 0 } ? goesRound : null, fetch: NewJourneyFetch(items)),
            enter);
        if (refused is null)
            foreach ((int item, int copies) in fetch) PathItemDemand.OnPathItemsRequired(new[] { item }, copies);
        return refused;
    }

    // The next room to walk to for a room the Great Pyramid's last sphinx opens the way
    // up to (the Pharaoh's tomb, 12/2250, from the top, 12/2085). No walk is planned up
    // the pyramid: its climb is the pyramid solver's, which starts only from the firepit
    // below it or from one of its floors, so the firepit is walked to first from anywhere
    // else. The ramp from the top is an exit the walker takes by asking the sphinx.
    private RoomKey? QuestRunClimbTo(RoomKey here, RoomKey to)
    {
        RoomKey top = new(PyramidScript.PyramidMap, PyramidScript.TargetRoom);
        if (!PyramidSolver.Enabled || here == top || RoomGraph.GetRoom(top) is not { } room
            || !room.Exits.Values.Any(e => e.Target == to))
            return null;
        return PyramidScript.FloorOf(here.Map, here.Room) is PyramidFloor.None
            ? new RoomKey(PyramidScript.PyramidMap, PyramidScript.FirepitLow)
            : top;
    }

    // The game's exit (`x`: some seconds of silent meditation, then the realm's menu) with
    // the entry at that menu armed first, as a login arms it: MainMenuEntryAutomation then
    // answers the menu with the realm's entry command and reads `stat` and `i` afresh.
    // After a hang-up the entry is held back for the player, and so is this.
    private string? QuestRunLeaveAndEnterGame()
    {
        MainMenuEntry.Arm();
        if (!MainMenuEntry.IsArmed) return "the client's entry into the game is held back after a hang-up";
        // The word that starts the logout: `quit` on Stock, `exit` on Paradigm and Anomaly
        // (GAME_MECHANICS "Realm exit / logoff sequence").
        return SendGameCommand(GameData.ActiveRealm == Game.RealmType.ParaMud || GameData.ActiveSetIsAnomaly ? "exit" : "quit")
            ? null : "the client isn't connected";
    }

    // An item the walk's path-item engines get for certain: a summon that always drops it,
    // a free hand-over, or a shop slot that always restocks it (GAME_MECHANICS "Shop stock
    // & restock data": a trickling slot is no source for a run).
    private bool QuestRunHasCertainSource(int itemId)
        => SummonSourcesForItem(itemId).Count > 0 || DeterministicGiveExists(itemId)
           || ShopStock.ShopsRestocking(itemId).Count > 0;

    // The lairs an item's droppers spawn in that an automatic walk reaches, nearest first.
    // A lair on the doorstep of an entrance this character's alignment shuts is left out
    // while two or more others are reached: its monsters guard the other alignment's way
    // in (the woodelf rangers at Silverwood's Warded Arch, 3/479, for an evil character,
    // whose own way in is under the Dark Cave, 3/317), and the farm is for the ground
    // past the character's own entrance.
    private IReadOnlyList<RoomKey> QuestRunDropperLairs(int itemId)
    {
        HashSet<RoomKey> lairs = MonsterDrops.DroppersOf(itemId)
            .Where(d => d.DropPercent > 0)
            .SelectMany(d => MonsterDrops.SpawnRoomsOf(d.MonsterId))
            .Where(r => RoomGraph.GetRoom(r) is { HasLair: true })
            .ToHashSet();
        if (lairs.Count == 0 || RoomTracker.State.CurrentRoom?.Key is not { } here) return Array.Empty<RoomKey>();
        IReadOnlyDictionary<RoomKey, int> steps = QuestRunDistances(here, lairs);
        List<RoomKey> reached = lairs.Where(steps.ContainsKey).OrderBy(r => steps[r]).ToList();
        List<RoomKey> own = reached.Where(r => !AtAnEntranceAlignmentShuts(r)).ToList();
        if (own.Count == reached.Count || own.Count < 2) return reached;
        Log.Info(QuestRunner.LogCategory, $"Not farming at {string.Join(", ", reached.Except(own))}: "
            + "a lair at an entrance this character's alignment shuts.");
        return own;
    }

    // The rooms an item's droppers stand in for sure: where the dropper is the room's own
    // placed monster, or in a lair (QuestRunPorts.DropKills). The rooms a monster is
    // only met roaming in (its `Group:` tokens) are left out: a run that waited in those
    // met none.
    private IReadOnlyList<MonsterDropSpawn> QuestRunDropKills(int itemId) =>
        DropSpawnsForItem(itemId)
            .Where(s => s.DropPercent > 0 && RoomGraph.GetRoom(s.Room) is { } room && (room.Npc == s.MonsterId || room.HasLair))
            .ToList();

    // The trades the game data has for a key nothing else gives for certain, as
    // hand-overs a run can make once it holds what they take (QuestRunPorts.Trades).
    private IReadOnlyList<QuestItemSource> QuestRunTrades(int itemId) =>
        GiveSources.PlannedTrades(itemId)
            .Select(t => new QuestItemSource(QuestItemSourceKind.QuestGive, itemId, t.Room, t.Command, t.GiverName, t.TakesItemId)
            {
                Npc = t.GiverMonster > 0 ? t.GiverMonster : null,
            })
            .ToList();

    // Whether one of a room's own exits is shut to this character by its alignment.
    private bool AtAnEntranceAlignmentShuts(RoomKey key)
    {
        if (RoomGraph.GetRoom(key) is not { } room) return false;
        foreach (RoomExit exit in room.Exits.Values)
            if (Movement.DescribeExitBlock(in exit).HasFlag(ExitBlockReason.Alignment)) return true;
        return false;
    }

    // Steps from one room to each of some rooms by an automatic walk's rules, the rooms
    // with no way to them left out (the search reports the rooms it passed as well).
    //
    // The one search for all of them never crosses a quest-gated portal (a gateway
    // teleport: the Ancient Darkwood Tree's `go portal` into Morukai's rooms), which a
    // walk does take when nothing else leads there. So when it reaches none of the rooms,
    // the first few are asked for one by one, the way the walker plans its own walk; each
    // of those is a search of the whole map, hence only a few.
    private IReadOnlyDictionary<RoomKey, int> QuestRunDistances(RoomKey from, IReadOnlyCollection<RoomKey> rooms)
    {
        IRoomFilter? filter = Walker.AutomaticWalkFilter();
        IReadOnlyDictionary<RoomKey, int> found = Bfs.ComputeDistancesTo(from, rooms, filter);
        Dictionary<RoomKey, int> steps = rooms.Where(found.ContainsKey).Distinct().ToDictionary(r => r, r => found[r]);
        if (steps.Count > 0) return steps;
        foreach (RoomKey room in rooms.Distinct().Take(GatewayDistanceChecks))
            if (Bfs.DistanceBetween(from, room, filter) is int through) steps[room] = through;
        return steps;
    }

    private const int GatewayDistanceChecks = 4;

    private IReadOnlyDictionary<RoomKey, int> QuestRunDistancesThroughGates(RoomKey from, IReadOnlyCollection<RoomKey> rooms)
    {
        using (Movement.SuspendAcquirableGatesButUncounteredHazards())
            return QuestRunDistances(from, rooms);
    }

    // The ways from one room to another with none open as things stand (QuestRunGates
    // .Ways): the route search's own, and the shorter one it set aside when there is
    // one, each with the items a quest run gets before it walks it.
    private IReadOnlyList<QuestRunWay> QuestRunGateWays(RoomKey from, RoomKey to)
    {
        if (RouteChoicePlanner.Evaluate(Bfs, Movement, RoomGraph, from, to) is not { HasFreeRoute: false } route)
            return Array.Empty<QuestRunWay>();
        IReadOnlyList<QuestRunWay> ways = QuestRunGates.Ways(route, QuestRunHasCertainSource);
        string Names(IEnumerable<int> items) => string.Join(", ", items.Select(id => ItemNames.GetName(id) ?? $"item #{id}"));
        Log.Debug(QuestRunner.LogCategory, string.Create(CultureInfo.InvariantCulture,
            $"No way open from {from} to {to}. The route search's way ({route.GatedStepCount} step(s)) is gated by ")
            + string.Join("; ", route.Requirements.Select(r => $"{r.Kind} {string.Join("/", r.ItemIds.Select(id => ItemNames.GetName(id) ?? $"item #{id}"))}"
                + (r.Carried ? " (carried)" : string.Empty) + (r.NoProtection ? " (nothing protects)" : string.Empty)))
            + (ways.Count == 0 ? ". Nothing for a run to get: a hazard on it has no counter with a certain source."
                : ". For a run: " + string.Join(" | ", ways.Select(w => Names(w.Items)
                    + (w.GoesRound.Count > 0 ? $" (going round the gates of {Names(w.GoesRound)})" : string.Empty))) + "."));
        return ways;
    }

    // Where a quest run goes for an item before a walk that is to get it on its way, when
    // that can't be left to the walk (QuestRunPorts.FetchFirst). The walk's path-item
    // routers turn aside to the source that adds the fewest steps with the gates an item
    // opens stood down: a free hand-over, else a shop, else a guaranteed summon, each
    // kind keeping the next out. Null while a walk reaches that source as things stand.
    // Otherwise the nearest source of that kind a walk does reach; failing that, the
    // nearest behind gates other than the item's own (at the bottom of the Large Hole a
    // rope and grapple is sold past the hole, which wants one, and in the Musty Store
    // past the Black Steel Gate, which wants its key); failing that, the routers' pick.
    private RoomKey? QuestRunFetchFirst(int itemId, RoomKey from, RoomKey to)
    {
        int? Steps(RoomKey a, RoomKey b) => GiveSources.DetourDistance(a, b);
        IReadOnlyList<RoomKey> sources;
        RoomKey? pick;
        if (GiveSources.Free(itemId) is { Count: > 0 } givers)
        {
            sources = givers.Select(g => g.Room).Distinct().ToList();
            pick = PathItemGiveRouter.TrySelectGiver(givers, from, to, Steps, out GiveSource giver) ? giver.Room : null;
        }
        else if (ShopRoomsSellingItem(itemId) is { Count: > 0 } shops)
        {
            sources = shops;
            RouteFloors floors;
            using (Movement.SuspendAcquirableGatesExceptUnprotectable(Array.Empty<int>()))
                floors = RouteFloors.Via(Bfs, from, to, shops, Movement);
            pick = PathItemShopRouter.TrySelectShop(shops, from, to, Steps, out RoomKey shop, floors) ? shop : null;
        }
        else if (SummonSourcesForItem(itemId) is { Count: > 0 } summons)
        {
            sources = summons.Select(s => s.Room).Distinct().ToList();
            pick = PathItemSummonRouter.TrySelectSource(summons, from, to, Steps, out SummonSource summon) ? summon.Room : null;
        }
        else return null;

        IRoomFilter? walk = Walker.AutomaticWalkFilter();
        if (pick is RoomKey chosen && (chosen == from || SideTripIsClear(from, chosen, walk))) return null;
        RoomKey? Nearest(IReadOnlyDictionary<RoomKey, int> steps) =>
            sources.Where(steps.ContainsKey).OrderBy(r => steps[r]).Select(r => (RoomKey?)r).FirstOrDefault();
        RoomKey? first = Nearest(Bfs.ComputeDistancesTo(from, sources, walk));
        string how = "the nearest source a walk reaches as things stand";
        if (first is null)
        {
            using (Movement.SuspendAcquirableGatesExceptUnprotectable(new[] { itemId }))
                first = Nearest(Bfs.ComputeDistancesTo(from, sources, Movement));
            how = "the nearest source behind gates other than its own";
        }
        if (first is null) how = "no source lies short of a gate it opens itself";
        Log.Debug(QuestRunner.LogCategory, $"A walk from {from} to {to} would turn aside for {ItemNames.GetName(itemId) ?? $"item #{itemId}"} "
            + $"to {pick?.ToString() ?? "nowhere it can plan a way to"}, by a side trip that crosses something shut as things stand. "
            + $"The run goes for it first to {(first ?? pick)?.ToString() ?? "nowhere"}: {how} (of {sources.Count}).");
        return first ?? pick;
    }

    // Whether the side trip a walk would make to a source crosses nothing shut as things
    // stand. The walker plans such a trip with the gates an item opens stood down
    // (WalkToForPathItemDetour), so it takes the shortest way whatever that way wants,
    // and holds at a gate for good while nothing is fetching that gate's item.
    private bool SideTripIsClear(RoomKey from, RoomKey source, IRoomFilter? walk)
    {
        IReadOnlyList<Direction>? trip;
        using (Movement.SuspendAcquirableGatesButUncounteredHazards())
            trip = Bfs.FindPath(from, source, walk);
        return trip is not null && RouteChoicePlanner.PositionedGates(RoomGraph, Movement, from, trip).Count == 0;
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
    // The character's value for a quest roll's skill word, from `stat`: null before one is
    // read, for a word the stat screen doesn't show, and on Paradigm, whose roll isn't the
    // one on record (GAME_MECHANICS "`testskill` obstacle checks"; Anomaly rolls as Stock).
    private int? QuestRunRollSkill(string skill)
    {
        if (GameData.ActiveRealm == Game.RealmType.ParaMud && !GameData.ActiveSetIsAnomaly) return null;
        int value = skill switch
        {
            "strength" => PlayerStats.Strength,
            "intellect" => PlayerStats.Intellect,
            "agility" => PlayerStats.Agility,
            "health" => PlayerStats.Health,
            "charm" => PlayerStats.Charm,
            _ => 0,
        };
        return value > 0 ? value : null;
    }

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
        // The lap a run would farm them on: through their lairs when they have them
        // (QuestRunner.KillCircuit), else the nearest of their rooms.
        List<RoomKey> lairs = monsters.SelectMany(RoomSearch.LairRooms).Distinct().ToList();
        IReadOnlyList<RoomKey> loop = RoomTracker.State.CurrentRoom?.Key is not { } here
            ? rooms.Take(QuestKillLoop.Rooms).ToList()
            : QuestKillLoop.LairLoopNear(here, lairs, QuestRunDistances) is { Count: >= 2 } lap
                ? lap
                : QuestKillLoop.Nearest(rooms, QuestRunDistances(here, rooms), QuestKillLoop.Rooms);
        Log.Info(QuestRunner.LogCategory, $"Showing {loop.Count} kill-loop room(s) of {rooms.Count} on the map.");
        ShowRoomsOnMap(loop);
    }

    // The farm a quest run has under way; null with none.
    private QuestRunHunt? _questFarm;
    private bool _questFarmStarting;

    // Whether a monster is the prey of a quest run's farm under way: fought for as long
    // as the farm lasts (ResolveMonsterOverlay). A task run's hunt is no such farm.
    private bool IsQuestFarmPrey(int monster) =>
        _questFarm is { FightsPreyKeptOut: true } farm && farm.Monsters.Contains(monster);

    // A library loop, or the run's own through a hunt's circuit, on the loop engine.
    private string? QuestRunStartHunt(QuestRunHunt hunt)
    {
        if (AutoLair.IsActive) return "Auto-Lair is already running";
        // Starting a loop stops one under way, and that stop would read as the farm's own.
        if (LoopRunner.State != LoopState.Idle) return "a loop is already running";
        Loop? circuit = hunt.Circuit is { } rooms
            ? new Loop { Name = hunt.Label, Waypoints = rooms.Select(r => new LoopWaypoint { Room = r.ToString() }).ToList() }
            : null;
        if ((circuit ?? Loops.Loops.FirstOrDefault(l => string.Equals(l.Name, hunt.Loop, StringComparison.OrdinalIgnoreCase))) is not { } loop)
            return hunt.Loop is null ? "the farm names no loop and no rooms" : $"no loop named '{hunt.Loop}' is loaded";
        if (LoopRunner.RefusalFor(loop) is { } refusal) return refusal;
        string? failure = null;
        void NoteFailure(LoopEvent e)
        {
            if (e.Kind == LoopEventKind.Failed) failure ??= e.Detail;
        }
        _questFarm = hunt;
        LoopRunner.Event += NoteFailure;
        bool started;
        _questFarmStarting = true;
        // The run's own circuit isn't the player's loop to re-open or re-run later.
        try { started = LoopRunner.Start(loop, keepAsLastRun: circuit is null); }
        finally
        {
            _questFarmStarting = false;
            LoopRunner.Event -= NoteFailure;
        }
        if (started) return null;
        _questFarm = null;
        return failure ?? "it has fewer than two rooms";
    }

    private void QuestRunStopHunt(string reason)
    {
        if (_questFarm is not { } held) return;
        _questFarm = null;
        LoopRunner.Stop($"quest run: {reason}");
        // A drop sets the loop aside to start again on reconnect; the farm is the quest
        // run's, which revalidates first, so it isn't started again by itself.
        string farmed = held.Loop ?? held.Label;
        if (string.Equals(LoopRunner.PendingReconnectResumeName, farmed, StringComparison.OrdinalIgnoreCase))
            LoopRunner.ClearPendingReconnectResume();
        Log.Info(QuestRunner.LogCategory, $"Farm on the loop '{farmed}' over ({reason}).");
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

    // A run the player started takes movement back from their loop, Auto-Lair or walk
    // through the toolbar's Stop (user, 2026-12-05). An errand, the spell-shop trip, the
    // master switch and a run's own farm loop aren't the player's to hand over: the run
    // still waits on them.
    private string? QuestRunTakeMovement()
    {
        if (AutoModeController.KillSwitchEngaged || ErrandOwnsWalk() || ShopSpells.IsBusy || _questFarm is not null)
            return null;
        string? what = AutoLair.IsActive ? "Auto-Lair"
            : LoopRunner.State != LoopState.Idle ? $"the loop '{LoopRunner.CurrentLoop?.Name ?? "loop"}'"
            : MovementControl.IsActive || Walker.State != WalkState.Idle ? "the walk under way"
            : null;
        if (what is null) return null;
        MovementControl.Stop("a quest run took over");
        return what;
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
