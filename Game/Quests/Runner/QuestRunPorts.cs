using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.Game.Quests.Runner;

// The existing client services a quest run drives, each reached through one delegate
// so the run uses the walker, the buy path, the combat engine and the flag authority
// the rest of the client uses, and a test can hand it the same objects on a small map.
// AppServices binds them.
public sealed class QuestRunPorts
{
    public required GameDataCache GameData { get; init; }

    // ----- Quest ------------------------------------------------------------
    // (flag, step) → the quest the journal shows under it, or null.
    public required Func<int, int, QuestRunTarget?> QuestFor { get; init; }
    // Why this character can't take the quest (class, race, alignment, level), or null.
    public required Func<CrawledQuest, string?> Ineligible { get; init; }
    // monster → the rooms quests place it in (RoomSearchService.QuestKillRooms).
    public required Func<int, IReadOnlyList<RoomKey>> MonsterRooms { get; init; }

    // Where the character's evil points can lie (AlignmentTracker.SelfEvilPoints), null
    // while not known: a line an alignment check shuts isn't this character's way.
    public Func<(double Lo, double Hi)?> EvilPoints { get; init; } = static () => null;

    // Asks the game who is on, which shows the character's own alignment (`who`): the
    // client knows it only once one has listed them. Unbound, a run goes by what is known.
    public Action? AskAlignment { get; init; }

    // ----- Progress (QuestFlagSyncManager) ----------------------------------
    // Asks the server now; Unknown when nothing current can be had.
    public required Func<int, CancellationToken, Task<QuestFlagReading>> ReadFresh { get; init; }
    // Bumps when held flag data stops being current (disconnect, character or data-set change).
    public required Func<int> Epoch { get; init; }
    // Why a quest flag can't be read now (not in the game), or null when it can.
    public required Func<string?> CannotRead { get; init; }
    // The step the run is about to do, (flag, value it sets): a Stock response several
    // steps print counts for it (StockQuestResponseWatcher.Expect). (0, 0) clears it.
    public Action<int, int> ExpectResponse { get; init; } = static (_, _) => { };
    // Records a step as done on the quest log, (flag, value), when on Stock the pack is
    // its only proof (a hand-in that took its items): the guide, which reads it back.
    public Action<int, int> RecordGuide { get; init; } = static (_, _) => { };

    // ----- Identity and position ---------------------------------------------
    // "bbs/realm/character": a run never carries on under another.
    public required Func<string?> Identity { get; init; }
    public required Func<RoomKey?> CurrentRoom { get; init; }
    // Steps between two rooms by the rules a run's walk is planned with: the movement
    // filter, the teleports automatic walks may use (Settings → Teleports) and what the
    // terms add (QuestRunRoutes.Steps). Null with no way as things stand.
    public required Func<RoomKey, RoomKey, QuestRunWalkTerms, int?> Distance { get; init; }
    // The same for several rooms in one search (QuestRunRoutes.StepsToEach): a key hunt
    // asks it of every lair of its ground at each stop. A room with no way to it is left out.
    public required Func<RoomKey, IReadOnlyCollection<RoomKey>, QuestRunWalkTerms, IReadOnlyDictionary<RoomKey, int>> StepsToEach { get; init; }
    // The sys goto a walk from one room to another jumps with when no walking route leads
    // there (the walker's own planner, AutoWalkManager.SysGotoCardPlan): the goto's name
    // and the steps walked on from its landing. Null with no such jump, or no goto power.
    public Func<RoomKey, RoomKey, (string Name, int Steps)?> SysGotoWay { get; init; } = static (_, _) => null;

    // ----- Movement ------------------------------------------------------------
    // Starts a walk (fetching on the way what the route's gates need) that may use the
    // teleports given on top of the automatic-walk list: null when it is under way, else
    // the walker's own reason it isn't (QuestRunWalkStart).
    public required Func<RoomKey, IReadOnlyCollection<(RoomKey From, RoomKey To)>, string?> WalkTo { get; init; }
    public required Func<RoomKey?> WalkDestination { get; init; }
    // Where the journey the walker is on is going, across the legs it makes it in (a side
    // trip to a giver or a summoning room, then the leg on): AutoWalkManager.Journey's
    // destination. Null with no journey standing.
    public Func<RoomKey?> WalkJourney { get; init; } = static () => null;
    // Stops the walker. Called only while the walk under way is the run's own.
    public required Action<string> StopWalk { get; init; }
    // Why movement belongs to something else right now (a loop, Auto-Lair, an errand), or null.
    public required Func<string?> MovementBusy { get; init; }
    // Gate items the walk from one room to another will fetch on its way (a door key), for the preview.
    public Func<RoomKey, RoomKey, IReadOnlyList<int>> RouteFetches { get; init; } = static (_, _) => Array.Empty<int>();
    // The door key the walk from one room to another needs and can only hunt, with the
    // lairs to hunt it in (QuestKeyHuntPlanner); null when none. Asked by the walk's own
    // rules under the terms.
    public Func<RoomKey, RoomKey, QuestRunWalkTerms, QuestKeyHunt?> KeyHunt { get; init; } = static (_, _, _) => null;
    // The teleports the walk from one room to another needs beyond the terms' and the
    // automatic-walk list (QuestRunRoutes.TeleportsNeeded); empty when none would open
    // a way, or it has one.
    public Func<RoomKey, RoomKey, QuestRunWalkTerms, IReadOnlyList<QuestRunTeleport>> TeleportsNeeded { get; init; }
        = static (_, _, _) => Array.Empty<QuestRunTeleport>();
    // The gates still shut on the walk from one room to another, in the order it meets
    // them, each as the items any one of which opens it (a door's key, a hazard's
    // counters), with what is carried or taken as carried by the terms left out
    // (QuestRunRoutes.Gates). Empty when the walk has no way even with them all.
    public Func<RoomKey, RoomKey, QuestRunWalkTerms, IReadOnlyList<IReadOnlyList<int>>> RouteGates { get; init; }
        = static (_, _, _) => Array.Empty<IReadOnlyList<int>>();
    // The NPC keywords that carry the asker to a room no exit leads to, behind checks a
    // run can answer for (QuestTransport.Find).
    public Func<IReadOnlyList<QuestTransport>> Transports { get; init; } = static () => Array.Empty<QuestTransport>();
    // When a lair is next worth walking into: the server's own word for the room stood
    // in, else its clock from the last visit (LairTimerStore.NextReadyAt). Null when
    // neither is known.
    public Func<RoomKey, DateTimeOffset?> LairReadyAt { get; init; } = static _ => null;

    // ----- Combat and survival -------------------------------------------------
    // Why the character is busy keeping alive (fighting, resting, fleeing, Auto-All), or null.
    public required Func<string?> SurvivalBusy { get; init; }
    // The combat engine is fighting, or has hostiles here to fight: a kill step watches
    // that fight rather than engage.
    public required Func<bool> Fighting { get; init; }
    // Auto-combat's master switch: a kill step runs only while it is on.
    public required Func<bool> AutoCombatOn { get; init; }
    // monster → its name as the live room view shows it, or null when it isn't here.
    public required Func<int, string?> MonsterHere { get; init; }
    // Engages a named monster through the combat engine's own chooser (the @kill path).
    public required Action<string> Engage { get; init; }

    // ----- Commands, inventory, money -----------------------------------------
    public required Action<string> Send { get; init; }
    // Copies held: the pack and the key ring.
    public required Func<int, int> CarriedCount { get; init; }
    // The item lies on this room's floor, by the last floor survey (`You notice … here.`).
    public Func<int, bool> OnFloor { get; init; } = static _ => false;
    // Picks one copy of an item up off this room's floor through the client's own
    // auto-get (AutoGetItemsManager.CollectNamed), which sends no second `get` for one
    // it already has out. Unbound, the run sends the `get` itself.
    public Action<int>? Collect { get; init; }
    public required Func<bool> InventoryLoaded { get; init; }
    // Asks the game for a fresh `i`; the reply arrives as OnInventoryChanged.
    public required Action RefreshInventory { get; init; }
    // Coin the client may spend now, under the user's keep-on-hand.
    public required Func<long> SpendableCopper { get; init; }
    // Holds coin back from the walker's toll decisions (0 releases it).
    public Action<long> ReserveCopper { get; init; } = static _ => { };
    // item → shops that stock it, with the price there (QuestItemSourceKind.Buy).
    public required Func<int, IReadOnlyList<QuestItemSource>> ShopOffers { get; init; }
    public required Func<int, string?> ItemName { get; init; }
    // item → the typed hand-overs the game data holds for it outside the quest's own
    // lines, free or in trade (QuestItemSourceKind.Give; QuestItemSources.Gives).
    public Func<int, IReadOnlyList<QuestItemSource>> ItemGives { get; init; } = static _ => Array.Empty<QuestItemSource>();
    // (item, the run's own flag) → the step of some quest that hands the item over, in
    // words for a pause that needs it (QuestItemSources.QuestStepGiving); null when none.
    public Func<int, int, string?> QuestStepGiving { get; init; } = static (_, _) => null;
    // (item, copies, from, terms) → where its droppers are hunted from that room, as the
    // run's walks stand (QuestKeyHuntPlanner.PlanItem); null when nothing drops it.
    public Func<int, int, RoomKey, QuestRunWalkTerms, QuestKeyHunt?> ItemHunt { get; init; } = static (_, _, _, _) => null;

    // ----- Farming on a loop -----------------------------------------------------
    // The loops the game data holds for farming an item (QuestFarmLoop.Find), best first;
    // empty when it has none.
    public Func<int, IReadOnlyList<QuestFarmLoop>> FarmLoops { get; init; } = static _ => Array.Empty<QuestFarmLoop>();
    // Starts a loop by name from where the character stands, on it: null when it is
    // running, else why it isn't.
    public Func<string, string?> StartLoop { get; init; } = static _ => "this client runs no loops";
    // Stops the loop running.
    public Action<string> StopLoop { get; init; } = static _ => { };
    // The loop running now, by name; null when none is.
    public Func<string?> LoopRunning { get; init; } = static () => null;
    // How many characters a run's walk takes through an exit that lets across only those
    // carrying its item: this one and the party following it (GAME_MECHANICS
    // "Protective-item gates — exit-gated vs room-spell-gated"). 1 alone.
    public Func<int> PartySize { get; init; } = static () => 1;
    // The items among the gates of a walk that each character crossing has to carry (an
    // `Item:` exit's), as against a door one key opens for all.
    public Func<RoomKey, RoomKey, QuestRunWalkTerms, IReadOnlyCollection<int>> EachCarries { get; init; }
        = static (_, _, _) => Array.Empty<int>();

    // ----- Time ------------------------------------------------------------------
    public required Action<TimeSpan, Action> ArmTimer { get; init; }
    public required Func<DateTimeOffset> Now { get; init; }
    public LogService? Log { get; init; }
}
