using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.Game.Quests.Runner;

// The existing client services a quest run drives, each reached through one delegate
// so the run uses the walker (and the path-item engines its walks fetch with), the loop
// engine, the combat engine and the quest-flag reader the rest of the client uses.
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
    // The same, with the gates the walker opens on its way by fetching their item (a key a
    // shop sells) counted open: a task hunt's lairs behind such a door are walked to, the
    // walk getting the item (the skeleton key into the Shadow Fist Temple).
    public Func<RoomKey, IReadOnlyCollection<RoomKey>, IReadOnlyDictionary<RoomKey, int>> DistancesThroughGates { get; init; } =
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
    // under way, else the walker's own reason it isn't (QuestRunWalkStart). goesRound:
    // null for a walk like any other; else the walk is planned through the gates whose
    // items the fetch carries, the run having seen to every one of them (QuestRunner
    // .TravelTo), and round the gates of the items listed (QuestRunWay.GoesRound).
    // enterBossRoom: the walk ends inside a room that is a boss room marked "stop before
    // entering", the player having agreed to that at Start; without it the walker ends
    // such a walk a room short.
    public required Func<RoomKey, IReadOnlyDictionary<int, int>, IReadOnlyCollection<int>?, bool, string?> WalkTo { get; init; }
    // The boss whose room this is when the room is marked "stop before entering" (the
    // Bosses tab); null for any other room.
    public Func<RoomKey, string?> StopBeforeBoss { get; init; } = static _ => null;
    // Where the walk under way is going: the walker's destination or, while the walker
    // has handed the walk to its maze or pyramid solver, the room that solve is for.
    public required Func<RoomKey?> WalkDestination { get; init; }
    // Where the journey the walker is on is going, across the legs it makes it in (a side
    // trip to a giver or a shop, then the leg on): AutoWalkManager.Journey's destination.
    // Null with no journey standing.
    public Func<RoomKey?> WalkJourney { get; init; } = static () => null;
    // Stops the walker, and a solve it handed the walk to. Called only while the walk
    // under way is the run's own.
    public required Action<string> StopWalk { get; init; }
    // Why movement belongs to something else right now (a loop, Auto-Lair, an errand), or null.
    public required Func<string?> MovementBusy { get; init; }
    // A run the player just pressed Auto-run on takes movement back from their own loop,
    // Auto-Lair or walk, as the toolbar's Stop would; returns what it stopped, or null when
    // nothing was or what holds it isn't the player's to hand over (an errand, Auto-All off).
    public Func<string?> TakeMovement { get; init; } = static () => null;

    // For a room inside a maze of random teleports (the Warped Asylum), the room outside
    // it whose exit is the maze's one-way mouth (TeleportMazeIndex.TryGetEntrance); null
    // for any other room. No walk is planned into such a maze or out of it: the walker's
    // maze solver takes a character in from the mouth, and the way out is to leave the
    // game and enter it again (LeaveAndEnterGame).
    public Func<RoomKey, RoomKey?> MazeMouth { get; init; } = static _ => null;
    // Whether the maze solver takes such a walk: Settings → Other's "Enable the asylum
    // (random-teleport maze) solver".
    public Func<bool> MazeSolverOn { get; init; } = static () => true;
    // In a party as a follower: getting the party out of such a maze is the leader's.
    public Func<bool> Following { get; init; } = static () => false;
    // Sends `@relog` to every member of the party this character leads, each of whom
    // leaves the game and comes back in at the maze's exit (RelogHandler).
    public Action RelogParty { get; init; } = static () => { };
    // For a room no walk leads to that lies one step past a room the walker's pyramid
    // solver climbs to (the Pharaoh's tomb, above the Great Pyramid's top, 12/2085): the
    // room to walk to next from where the character stands. That is the firepit the
    // climb starts from (12/1239) from anywhere outside the pyramid, and its top from
    // the firepit or a floor of it; the step on from the top is the walker's own. Null
    // for any other room, at the top itself, and while that solver is switched off.
    public Func<RoomKey, RoomKey, RoomKey?> ClimbTo { get; init; } = static (_, _) => null;
    // Where a room throws whoever stands in it once it holds no monster (the Elemental
    // Plane of Earth after the Dao Lord): a plan's walks after a kill there are laid out
    // from that room. Null for any other room.
    public Func<RoomKey, RoomKey?> EmptiedRoomLanding { get; init; } = static _ => null;
    // Sends the game's exit with the client's entry at the realm's menu armed first, so
    // the character leaves the game and comes straight back in (the way out of such a
    // maze): null when the exit is on its way, else why it isn't.
    public Func<string?> LeaveAndEnterGame { get; init; } = static () => "this client has no way to enter the game again by itself";

    // ----- Items ---------------------------------------------------------------
    // Whether the client gets the item for a walk by itself with nothing left to chance: a
    // free hand-over, a shop slot that always restocks, a guaranteed summon.
    public Func<int, bool> HasCertainSource { get; init; } = static _ => false;
    // The library loop named for an item whose circuit meets its droppers
    // (QuestFarmLoop.Find), or null.
    public Func<int, string?> FarmLoop { get; init; } = static _ => null;
    // The lairs the item's droppers spawn in that a walk reaches, nearest first.
    public Func<int, IReadOnlyList<RoomKey>> DropperLairs { get; init; } = static _ => Array.Empty<RoomKey>();
    // The monsters that drop an item: a farm's prey (QuestRunHunt.Monsters), fought for
    // as long as the farm lasts whatever relationship the player has them at.
    public Func<int, IReadOnlyList<int>> Droppers { get; init; } = static _ => Array.Empty<int>();
    // The rooms an item's droppers stand in for sure, each with the dropper and its
    // chance: where the dropper is the room's own placed monster, or a lair of it. A
    // dropper met only roaming has no such room. A run kills one that always carries
    // the item there, when nothing else gives it for certain and no farm on a loop
    // fits (the wererat emissary's greasy leather bracelet, in the Guest Quarters).
    public Func<int, IReadOnlyList<MonsterDropSpawn>> DropKills { get; init; } = static _ => Array.Empty<MonsterDropSpawn>();
    // Whether an item lies on the floor of the room the character stands in, by the
    // last survey of it ("You notice … here.").
    public Func<int, bool> ItemOnFloor { get; init; } = static _ => false;
    // The trades the game data has for a key nothing gives for certain: an NPC's keyword
    // that hands it over for another item (the sleazy shopkeeper's moldy key for the
    // dark blue orb), as a hand-over that takes that item. A run makes one only when the
    // plan shown before Start listed what it hands over, and gets that first.
    public Func<int, IReadOnlyList<QuestItemSource>> Trades { get; init; } = static _ => Array.Empty<QuestItemSource>();
    // Whether the player's Game Data keeps a monster out of fights, as a Friend or a
    // Neutral. A farm fights its prey all the same, so the plan shown before Start names
    // the ones it does that to.
    public Func<int, bool> KeptOutOfFights { get; init; } = static _ => false;
    // The ways from one room to another when none is open as things stand, each with the
    // items gating it (a door's key, an `(Item: N)` exit's, the potion an item-use
    // teleport is used with), carried or not, and the counter of a room hazard on it when
    // something gives one for certain (QuestRunGates). Empty when a way is open without
    // any, or when a hazard on the way has no such counter, which leaves the whole way to
    // the walker. The run takes one whose items it can get, and gets each before it walks.
    public Func<RoomKey, RoomKey, IReadOnlyList<QuestRunWay>> GateWays { get; init; } = static (_, _) => Array.Empty<QuestRunWay>();
    // Where the run goes for an item before a walk from one room to another that is to
    // get it on its way, when that can't be left to the walk. A walk turns aside to the
    // source that adds the fewest steps with every gate taken for open (a free
    // hand-over, else a shop, else a summon), and stands at the first gate on that side
    // trip it can't cross. Null while a walk reaches that source as things stand, and
    // when nothing certain gives the item; else the nearest source a walk does reach,
    // or failing that the nearest that isn't behind a gate the item itself opens.
    public Func<int, RoomKey, RoomKey, RoomKey?> FetchFirst { get; init; } = static (_, _, _) => null;
    // The copies a gate item is wanted in: one for each member of the party this
    // character leads, 1 alone.
    public Func<int> PartyCopies { get; init; } = static () => 1;
    // Where a quest flag stands for each member of the party, asked with `@quest <flag>`
    // and answered within the window (PartyQuestProbe): a party run's check that the
    // members have the step the leader just passed.
    public Func<int, TimeSpan, Task<Game.Remote.PartyQuestProbe.Result<int>>> PartyFlags { get; init; } =
        static (_, _) => Task.FromResult(Game.Remote.PartyQuestProbe.Result<int>.Empty);
    // Each party member's task of a kind under way, with its counts, asked with `@quest
    // task` (PartyQuestProbe): a party task run's check of the members.
    public Func<Tasks.QuestTaskKind, TimeSpan, Task<Game.Remote.PartyQuestProbe.Result<Game.Remote.PartyQuestProbe.TaskAnswer>>> PartyTasks { get; init; } =
        static (_, _) => Task.FromResult(Game.Remote.PartyQuestProbe.Result<Game.Remote.PartyQuestProbe.TaskAnswer>.Empty);
    // Farms with the loop engine (a library loop, or one through the hunt's Circuit):
    // null when it started, else why it didn't.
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
    // The character's value of a roll's skill word (`intellect`), null when the client
    // doesn't know it or how that realm's roll is made: a roll the value can't pass pauses
    // the run rather than being tried for ever.
    public Func<string, int?> RollSkill { get; init; } = static _ => null;
    // The name of the weapon in the character's hand, null with none or unknown: the
    // plan says so when a step's monster is hit only by another (QuestKillWeapons).
    public Func<string?> WieldedWeapon { get; init; } = static () => null;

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
