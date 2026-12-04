using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.Game.Quests.Runner;

// The existing client services a quest run drives, each reached through one delegate
// so the run uses the walker (and the path-item engines its walks fetch with), the loop
// engine and Auto-Lair, the combat engine and the quest-flag reader the rest of the client uses. AppServices
// binds them.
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
    // The waits the quest's written guide puts ahead of a step, by the value the step
    // sets (QuestChecklistProofs.Waits): none for a quest with no guide.
    public Func<CrawledQuest, IReadOnlyDictionary<int, TimeSpan>> GuideWaits { get; init; } =
        static _ => new Dictionary<int, TimeSpan>();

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
    // Steps between two rooms by the rules an automatic walk is planned with (the movement
    // filter and Settings → Teleports). Null with no way as things stand.
    public required Func<RoomKey, RoomKey, int?> Distance { get; init; }
    // Steps from one room to each of some rooms by the same rules, in one search; a room
    // with no way to it is left out.
    public Func<RoomKey, IReadOnlyCollection<RoomKey>, IReadOnlyDictionary<RoomKey, int>> Distances { get; init; } =
        static (_, _) => new Dictionary<RoomKey, int>();
    // The rooms whose lair spawns a monster (RoomSearchService.LairRooms), and whether a
    // room has a lair of any monster: a task hunt loops through lairs.
    public Func<int, IReadOnlyList<RoomKey>> LairRooms { get; init; } = static _ => Array.Empty<RoomKey>();
    public Func<RoomKey, bool> HasLair { get; init; } = static _ => false;
    // The rooms of an area a task's note names ("every Sewer Tunnel room counts"): those
    // of that name and those it heads (QuestTaskGoalPlanner).
    public Func<string, IReadOnlyList<RoomKey>> RoomsNamed { get; init; } = static _ => Array.Empty<RoomKey>();
    // The sys goto a walk from one room to another jumps with when no walking route leads
    // there (the walker's own planner, AutoWalkManager.SysGotoCardPlan): the goto's name
    // and the steps walked on from its landing. Null with no such jump, or no goto power.
    public Func<RoomKey, RoomKey, (string Name, int Steps)?> SysGotoWay { get; init; } = static (_, _) => null;
    // Why an automatic walk has no way from one room to another when a teleport Settings
    // → Teleports doesn't allow would give it one, naming the line to tick
    // (AutoWalkManager.RefusedTeleportReason); null otherwise.
    public Func<RoomKey, RoomKey, string?> NoRouteReason { get; init; } = static (_, _) => null;

    // ----- Movement ------------------------------------------------------------
    // Starts a walk that gets the given items on its way (item → copies) through the
    // client's path-item engines, as well as what its own gates need: null when it is
    // under way, else the walker's own reason it isn't (QuestRunWalkStart). throughGates:
    // the walk is planned through the gates whose items the fetch carries, the run having
    // seen to every one of them (QuestRunner.TravelTo).
    public required Func<RoomKey, IReadOnlyDictionary<int, int>, bool, string?> WalkTo { get; init; }
    public required Func<RoomKey?> WalkDestination { get; init; }
    // Where the journey the walker is on is going, across the legs it makes it in (a side
    // trip to a giver or a shop, then the leg on): AutoWalkManager.Journey's destination.
    // Null with no journey standing.
    public Func<RoomKey?> WalkJourney { get; init; } = static () => null;
    // Stops the walker. Called only while the walk under way is the run's own.
    public required Action<string> StopWalk { get; init; }
    // Why movement belongs to something else right now (a loop, Auto-Lair, an errand), or null.
    public required Func<string?> MovementBusy { get; init; }

    // ----- Items ---------------------------------------------------------------
    // Whether the client gets the item for a walk by itself with nothing left to chance: a
    // free hand-over, a shop slot that always restocks, a guaranteed summon.
    public Func<int, bool> HasCertainSource { get; init; } = static _ => false;
    // The library loop named for an item whose circuit meets its droppers
    // (QuestFarmLoop.Find), or null.
    public Func<int, string?> FarmLoop { get; init; } = static _ => null;
    // The lairs the item's droppers spawn in that a walk reaches, nearest first.
    public Func<int, IReadOnlyList<RoomKey>> DropperLairs { get; init; } = static _ => Array.Empty<RoomKey>();
    // The items gating the only way from one room to another (a door's key, an `(Item:
    // N)` exit's, the potion an item-use teleport is used with), carried or not; empty
    // when a way is open without them, or when the way also crosses a room hazard,
    // which the walk sees to itself. The run gets each before it walks.
    public Func<RoomKey, RoomKey, IReadOnlyList<int>> GateItems { get; init; } = static (_, _) => Array.Empty<int>();
    // The copies a gate item is wanted in: one for each member of the party this
    // character leads, 1 alone.
    public Func<int> PartyCopies { get; init; } = static () => 1;
    // Farms with the loop engine (a library loop, or one through the hunt's Circuit) or
    // Auto-Lair (the player's own marks set aside until StopHunt puts them back): null
    // when it started, else why it didn't.
    public Func<QuestRunHunt, string?> StartHunt { get; init; } = static _ => "this client has no hunting engine";
    public Action<string> StopHunt { get; init; } = static _ => { };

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

    // ----- Commands, inventory -------------------------------------------------
    public required Action<string> Send { get; init; }
    // Copies held: the pack and the key ring.
    public required Func<int, int> CarriedCount { get; init; }
    public required Func<bool> InventoryLoaded { get; init; }
    // Asks the game for a fresh `i`; the reply arrives as OnInventoryChanged.
    public required Action RefreshInventory { get; init; }
    public required Func<int, string?> ItemName { get; init; }

    // ----- Time ------------------------------------------------------------------
    public required Action<TimeSpan, Action> ArmTimer { get; init; }
    public required Func<DateTimeOffset> Now { get; init; }
    public LogService? Log { get; init; }
}
