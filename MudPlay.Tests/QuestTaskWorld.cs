using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using MudPlay.Game;
using MudPlay.Game.Map;
using MudPlay.Game.Quests;
using MudPlay.Game.Quests.Runner;
using MudPlay.Game.Quests.Tasks;
using MudPlay.Game.Remote;
using MudPlay.Models.Profile;
using MudPlay.Services;

namespace MudPlay.Tests;

// Anomaly's daily and weekly tasks as the tracker and the task runner meet them: a
// game-data set with Winterhawk's dialogue, list and task notes (v1.0.4's blocks, trimmed
// to four dailies and the weekly), a loaded profile, the server's lines through
// ServerFeed, the commands the client sends, and the timers on ManualTimers. Respond
// answers a command as the game would. The runner walks with the walker on a small map
// of the rooms the notes name, bound as AppServices binds it; the loop engine and the
// combat engine are stood in for, as the quest run's tests stand them in.
//
//                                1/2448 Woodard's Orchards ─E─ 1/2449 Woodard's Orchards, Fenced Edge
//                                  |S
//   9/218 Sleeping Quarters ─W─ 9/200 Smugglers' Den ─E─ 9/223 Large Office
//                                  |N
//   1/750 Sewer Tunnel ─U─ 1/254 Silver Street, Western End ─E─ 1/300 Darkwood Forest, Main Road
//    |E                                                            |E
//   1/751 Sewer Tunnel ─E─ 1/756 Sewer Tunnel, Dead End           1/301 Darkwood Forest, Main Road ─E─ 1/2124 Crystal-Studded Cavern, Southern End
//    |S
//   1/752 Sewer Tunnel, Drain (no lair)
internal sealed class QuestTaskWorld : IDisposable
{
    private static readonly (int Number, string Action, string CalledFrom)[] TextBlocks =
    {
        (22072, "hello:11457\ndaily:22057\nweekly:22059\nvermin control:22061\nroad patrol:22065\n"
            + "smuggler investigation:22069\nhealer's supplies:22067\nchampion of the labyrinth:22071\n", "Monster #3160"),
        (22056, "Daily tasks (five a day) from Noble Paladin Winterhawk\n- Vermin Control\n- Road Patrol\n- Smuggler Investigation\n- Healer's Supplies\nIn the game, ASK the giver for a DAILY task, then ACCEPT one.\n", "Textblock #22057"),
        (22057, "", "Textblock #22072"),
        (22058, "Weekly tasks (one a week) from Noble Paladin Winterhawk\n- Champion of the Labyrinth\nIn the game, ASK the giver for a WEEKLY task, then ACCEPT one.\n", "Textblock #22059"),
        (22059, "", "Textblock #22072"),
        (22060, "Vermin Control (daily, levels 1 to 14) from Noble Paladin Winterhawk\n"
            + "- giant rats killed (25). Kill giant rats anywhere in the sewers under Silvermere; every Sewer Tunnel room counts.\n"
            + "- Greater Rat defeated. Go to Sewer Tunnel, Dead End (1/756); if it is not there, type CALL RAT. Defeat the Greater Rat.\n"
            + "Then go back to Noble Paladin Winterhawk at Silver Street, Western End (1/254) and type TURN IN.\n"
            + "Reward 50 gold, 20% of a level in experience, a 20% chance of a wooden box.\ngivecoins 50 g:giveitem 906\n", "Textblock #22061"),
        (22061, "", "Textblock #22072"),
        (22064, "Road Patrol (daily, levels 1 to 14) from Noble Paladin Winterhawk\n"
            + "- monsters killed on the Darkwood Forest main road (25). Kill any monsters on the main road through the Darkwood Forest, east of Silvermere's town gates; every Darkwood Forest, Main Road room counts.\n"
            + "Then go back to Noble Paladin Winterhawk at Silver Street, Western End (1/254) and type TURN IN.\n"
            + "Reward 50 gold, 20% of a level in experience, a 20% chance of a wooden box.\ngivecoins 50 g:giveitem 906\n", "Textblock #22065"),
        (22065, "", "Textblock #22072"),
        (22068, "Smuggler Investigation (daily, levels 1 to 14) from Noble Paladin Winterhawk\n"
            + "- smugglers' desk searched. Type SEARCH DESK in Large Office (9/223).\n"
            + "- smugglers' bedding searched. Type SEARCH BEDDING in Sleeping Quarters (9/218).\n"
            + "Then go back to Noble Paladin Winterhawk at Silver Street, Western End (1/254) and type TURN IN.\n"
            + "Reward 50 gold, 20% of a level in experience, a 20% chance of a wooden box.\ngivecoins 50 g:giveitem 906\n", "Textblock #22069"),
        (22069, "", "Textblock #22072"),
        (22066, "Healer's Supplies (daily, levels 1 to 14) from Noble Paladin Winterhawk\n"
            + "- apples carried (10). Buy a wooden ladder at the General Store (1/334), carry it to Woodard's Orchards and type CLIMB APPLE TREE to pick apples; bruised apples count too.\n"
            + "Then go back to Noble Paladin Winterhawk at Silver Street, Western End (1/254) and type TURN IN.\n"
            + "Reward 50 gold, 20% of a level in experience, a 20% chance of a wooden box.\ngivecoins 50 g:giveitem 906\n", "Textblock #22067"),
        (22067, "", "Textblock #22072"),
        (22070, "Champion of the Labyrinth (weekly, levels 1 to 14) from Noble Paladin Winterhawk\n"
            + "- minotaur champion defeated. Defeat the minotaur champion. It sleeps in the Crystal-Studded Cavern - attack it to wake it. It cannot be called.\n"
            + "Then go back to Noble Paladin Winterhawk at Silver Street, Western End (1/254) and type TURN IN.\n"
            + "Reward 100% of a level in experience, an alder chest.\ngiveitem 974\n", "Textblock #22071"),
        (22071, "", "Textblock #22072"),
    };

    // The `quest` reply with the day's five dailies done (user's screenshot, 2026-12-04).
    public static readonly string[] AllDoneReply =
    {
        "Daily: none.",
        "Weekly: No weekly quest accepted. Type QUEST GUIDE to find a giver.",
        "Daily tasks reset in 1 hour, 24 minutes; weekly tasks in 5 days, 1 hour.",
        "You have finished all five daily tasks today.",
    };

    // The `quest` reply of the user's screenshot (2026-12-03), Vermin Control under way.
    public static readonly string[] VerminReply =
    {
        "Daily: Vermin Control, for Noble Paladin Winterhawk.",
        "  giant rats killed: 18 of 25",
        "  Greater Rat defeated: 0 of 1",
        "  Next (7 more): Kill giant rats anywhere in the sewers under Silvermere; every",
        "Sewer Tunnel room counts.",
        "  Then, once giant rats killed is finished: Defeat the Greater Rat.",
        "Weekly: No weekly quest accepted. Type QUEST GUIDE to find a giver.",
        "Daily tasks reset in 5 hours, 17 minutes; weekly tasks in 5 days, 5 hours.",
        "You may finish 1 more daily task today.",
    };

    public static readonly RoomKey Giver = new(1, 254);
    public static readonly RoomKey Sewer = new(1, 750);
    public static readonly RoomKey SewerBend = new(1, 751);
    // A sewer room the giant rat roams to and has no lair in.
    public static readonly RoomKey SewerDrain = new(1, 752);
    public static readonly RoomKey DeadEnd = new(1, 756);
    public static readonly RoomKey Road = new(1, 300);
    public static readonly RoomKey RoadEast = new(1, 301);
    public static readonly RoomKey Cavern = new(1, 2124);
    public static readonly RoomKey Den = new(9, 200);
    public static readonly RoomKey Office = new(9, 223);
    public static readonly RoomKey Quarters = new(9, 218);
    public static readonly RoomKey Orchard = new(1, 2448);
    public static readonly RoomKey OrchardEdge = new(1, 2449);
    // A path on from the orchard whose far end is more than QuestKillLoop.LairReach steps
    // from the sewer's lairs.
    public const int FarPathRooms = 30;
    public static RoomKey FarPath(int i) => new(1, 3000 + i);
    public static readonly RoomKey FarEnd = FarPath(FarPathRooms - 1);
    // A cellar whose one way out is a door into the sewer locked with the skeleton key.
    public static readonly RoomKey Cellar = new(1, 760);
    public const int SkeletonKey = 976;
    public const int Apple = 2038;
    public const int BruisedApple = 2039;
    public const int Ladder = 2040;
    public const int GiantRat = 1;
    public const int GreaterRat = 2;
    public const int MinotaurChampion = 3;
    // Two more records named "minotaur champion": its woken form, summoned in the cavern,
    // and an unrelated one summoned on the road, as the data's sand dragons are.
    public const int WokenChampion = 6;
    public const int StrayChampion = 7;
    public const int Thief = 4;
    public const int Wolfman = 5;

    private static readonly (RoomKey Key, string Name, (string Dir, RoomKey To)[] Exits)[] Map =
    new (RoomKey Key, string Name, (string Dir, RoomKey To)[] Exits)[]
    {
        (Giver, "Silver Street, Western End", new[] { ("D", Sewer), ("E", Road), ("S", Den), ("N", Orchard) }),
        (Sewer, "Sewer Tunnel", new[] { ("U", Giver), ("E", SewerBend) }),
        (SewerBend, "Sewer Tunnel", new[] { ("W", Sewer), ("E", DeadEnd), ("S", SewerDrain) }),
        (SewerDrain, "Sewer Tunnel, Drain", new[] { ("N", SewerBend) }),
        (DeadEnd, "Sewer Tunnel, Dead End", new[] { ("W", SewerBend) }),
        (Road, "Darkwood Forest, Main Road", new[] { ("W", Giver), ("E", RoadEast) }),
        (RoadEast, "Darkwood Forest, Main Road", new[] { ("W", Road), ("E", Cavern) }),
        (Cavern, "Crystal-Studded Cavern, Southern End", new[] { ("W", RoadEast) }),
        (Den, "Smugglers' Den", new[] { ("N", Giver), ("E", Office), ("W", Quarters) }),
        (Office, "Large Office", new[] { ("W", Den) }),
        (Quarters, "Sleeping Quarters", new[] { ("E", Den) }),
        (Orchard, "Woodard's Orchards", new[] { ("S", Giver), ("E", OrchardEdge) }),
        (OrchardEdge, "Woodard's Orchards, Fenced Edge", new[] { ("W", Orchard), ("E", FarPath(0)) }),
        (Cellar, "Damp Cellar", new[] { ("E", Sewer) }),
    }.Concat(Enumerable.Range(0, FarPathRooms).Select(i => (Key: FarPath(i), Name: "Long Path", Exits: PathExits(i)))).ToArray();

    private static (string Dir, RoomKey To)[] PathExits(int i) => i + 1 < FarPathRooms
        ? new[] { ("W", i == 0 ? OrchardEdge : FarPath(i - 1)), ("E", FarPath(i + 1)) }
        : new[] { ("W", FarPath(i - 1)) };

    // The apple trees' gives as v1.0.4's Items table writes them, cut to the two orchard
    // rooms, and the ladder the climb asks for.
    private static readonly (int Number, string Name, string ObtainedFrom)[] Items =
    {
        (Apple, "apple", "Textblock #4409(50%), Room(climb apple tree|climb tree) 1/2448-2449(50%)"),
        (BruisedApple, "bruised apple", "Textblock #4409(50%), Room(climb apple tree|climb tree) 1/2448-2449(50%)"),
        (Ladder, "wooden ladder", "Shop #3"),
    };

    private static readonly (int Number, string Name)[] Monsters =
    {
        (GiantRat, "giant rat"), (GreaterRat, "Greater Rat"), (MinotaurChampion, "minotaur champion"),
        (WokenChampion, "minotaur champion"), (StrayChampion, "minotaur champion"),
        (Thief, "thief"), (Wolfman, "wolfman"), (3160, "Noble Paladin Winterhawk"),
    };

    private static string RoomsJson() => JsonSerializer.Serialize(Map.Select(r =>
    {
        Dictionary<string, object> row = new()
        {
            ["Map Number"] = r.Key.Map, ["Room Number"] = r.Key.Room, ["Name"] = r.Name, ["Light"] = 0, ["Shop"] = 0,
            ["Lair"] = r.Name.StartsWith("Sewer Tunnel", StringComparison.Ordinal) && r.Key != SewerDrain ? "(Max 1): 1" : "", ["Delay"] = 0,
            // The weekly's minotaur champion is placed in its cavern, as the data places
            // Morukai's sleeping sand dragon; its note names no room.
            ["NPC"] = r.Key == Cavern ? MinotaurChampion : 0,
        };
        foreach (string dir in new[] { "N", "S", "E", "W", "NE", "NW", "SE", "SW", "U", "D" })
            row[dir] = r.Exits.FirstOrDefault(e => e.Dir == dir) is { Dir: not null } exit ? exit.To.ToString() : "0";
        if (r.Key == Cellar) row["E"] = $"{Sewer} (Key: {SkeletonKey} [or 201 picklocks/strength])";
        return row;
    }));

    private readonly string _root;

    // withOrchard: the Items table, whose entries place the apple climbs.
    public QuestTaskWorld(bool withTasks = true, bool withOrchard = true)
    {
        _root = Path.Combine(Path.GetTempPath(), "mudplay-tasks-" + Path.GetRandomFileName());
        string set = Path.Combine(_root, "alpha");
        Directory.CreateDirectory(set);
        File.WriteAllText(Path.Combine(set, "TBInfo.json"), JsonSerializer.Serialize((withTasks ? TextBlocks : TextBlocks.Take(0)).Select(b =>
            new Dictionary<string, object> { ["Number"] = b.Number, ["Action"] = b.Action, ["Called From"] = b.CalledFrom })));
        File.WriteAllText(Path.Combine(set, "Rooms.json"), RoomsJson());
        File.WriteAllText(Path.Combine(set, "Monsters.json"), JsonSerializer.Serialize(Monsters.Select(m =>
            new Dictionary<string, object>
            {
                ["Number"] = m.Number, ["Name"] = m.Name, ["DeathSpell"] = 0,
                // The giant rat's record lists rooms it roams to beside its lairs, as v1.0.4
                // writes it ("Group: 1/600, …, [6-0-5][1]Group(lair): 1/766"): the drain is
                // one of those, and no lair.
                ["Summoned By"] = m.Number == WokenChampion ? $"Room {Cavern}" : m.Number == StrayChampion ? $"Room {RoadEast}"
                    : m.Number == GiantRat ? $"Group: {SewerDrain}" : "",
            })));
        if (withOrchard)
            File.WriteAllText(Path.Combine(set, "Items.json"), JsonSerializer.Serialize(Items.Select(i =>
                new Dictionary<string, object> { ["Number"] = i.Number, ["Name"] = i.Name, ["Obtained From"] = i.ObtainedFrom })));
        Cache = new GameDataCache(_root);
        Cache.SwitchSet("alpha");
        // The profile is saved as the ledger changes: each world starts from none.
        Profile.Current!.QuestTasks = null;
        Feed = new ServerFeed();
        Tracker = new QuestTaskTracker(Cache, Profile, Send, () => InGame, () => Now, Timers.Arm);
        Tracker.AttachLineExtractor(Feed.Lines);

        TBInfoStore textblocks = new(Cache);
        textblocks.OnActiveSetChanged("alpha");
        Graph = new RoomGraphManager(Cache, log: null, textblocks);
        Graph.OnActiveSetChanged("alpha");
        Bfs = new BfsMapper(Graph);
        Rooms = new RoomTracker(Graph);
        MovementFilter movement = new(Profile);
        // The pack is read, as a walk on a logged-in character has it: a gate whose item it
        // lacks is shut to the plain search.
        movement.InventoryReadyProbe = () => true;
        movement.ItemCarriedProbe = id => Carried.GetValueOrDefault(id) > 0;
        // A build too weak to pick or bash the cellar door.
        movement.StrengthProvider = () => 40;
        movement.PicklocksProvider = () => 10;
        Walker = new AutoWalkManager(Graph, Bfs, Rooms, new MovementCoordinator(), movement);
        Walker.SetWireSender(_ => { });
        RoomSearchService search = Search = new(Graph, Cache, Bfs, new RoomBlacklistStore());
        Runner = new QuestTaskRunner(new QuestRunPorts
        {
            GameData = Cache,
            QuestFor = (_, _) => null,
            Ineligible = _ => null,
            MonsterRooms = id => search.QuestKillRooms().TryGetValue(id, out IReadOnlyList<RoomKey>? rooms) ? rooms : Array.Empty<RoomKey>(),
            ReadFresh = (flag, _) => System.Threading.Tasks.Task.FromResult(QuestFlagReading.Unknown(flag, Now)),
            Epoch = () => 0,
            CannotRead = () => null,
            Identity = () => Identity,
            CurrentRoom = () => Rooms.State.CurrentRoom?.Key,
            Distance = (a, b) => Bfs.DistanceBetween(a, b, Walker.AutomaticWalkFilter()),
            Distances = (from, rooms) =>
            {
                IReadOnlyDictionary<RoomKey, int> found = Bfs.ComputeDistancesTo(from, rooms, Walker.AutomaticWalkFilter());
                return rooms.Where(found.ContainsKey).Distinct().ToDictionary(r => r, r => found[r]);
            },
            // As AppServices plans through the gates the walk opens by fetching their item.
            DistancesThroughGates = (from, rooms) =>
            {
                using IDisposable gates = movement.SuspendAcquirableGatesButUncounteredHazards();
                IReadOnlyDictionary<RoomKey, int> found = Bfs.ComputeDistancesTo(from, rooms, Walker.AutomaticWalkFilter());
                return rooms.Where(found.ContainsKey).Distinct().ToDictionary(r => r, r => found[r]);
            },
            // As AppServices finds lairs: the giant rat's in each sewer room.
            LairRooms = search.LairRooms,
            HasLair = key => Graph.GetRoom(key) is { RawLairTag: { Length: > 0 } },
            // As AppServices finds an area's rooms.
            RoomsNamed = area => Graph.Rooms
                .Where(r => r.Name.Equals(area, StringComparison.OrdinalIgnoreCase)
                    || r.Name.StartsWith(area + ",", StringComparison.OrdinalIgnoreCase))
                .Select(r => r.Key).ToList(),
            WalkTo = (key, fetch, _, _) =>
            {
                if (fetch.Count > 0) Fetches.Add(fetch.ToDictionary(kv => kv.Key, kv => kv.Value));
                return QuestRunWalkStart.Start(Walker, () => Walker.WalkTo(key));
            },
            WalkDestination = () => Walker.Destination,
            WalkJourney = () => Walker.Journey?.Destination,
            StopWalk = reason => Walker.Stop(reason),
            MovementBusy = () => MovementBusy,
            PartyCopies = () => Party,
            PartyTasks = (_, _) => Task.FromResult(new PartyQuestProbe.Result<PartyQuestProbe.TaskAnswer>(
                MemberTasks.ToDictionary(kv => kv.Key, kv => new PartyQuestProbe.TaskAnswer(kv.Value), StringComparer.OrdinalIgnoreCase),
                SilentMembers.ToList())),
            TakeMovement = () =>
            {
                if (!MovementIsThePlayers || MovementBusy is not { } held) return null;
                MovementBusy = null;
                MovementTaken.Add(held);
                return held;
            },
            StartHunt = hunt =>
            {
                if (HuntRefusal is { } why) return why;
                Hunts.Add(hunt);
                return null;
            },
            StopHunt = reason => HuntsStopped.Add(reason),
            SurvivalBusy = () => SurvivalBusy,
            Fighting = () => false,
            AutoCombatOn = () => AutoCombatOn,
            MonsterHere = id => Present.Contains(id) ? Cache.FindNameByNumber("Monsters", id) : null,
            Engage = name => Engaged.Add(name),
            Send = Send,
            HasCertainSource = CertainSources.Contains,
            CarriedCount = id => Carried.GetValueOrDefault(id),
            InventoryLoaded = () => true,
            RefreshInventory = () => { },
            ItemName = id => Cache.FindNameByNumber("Items", id),
            ArmTimer = Timers.Schedule,
            Now = () => Now,
        }, Tracker, () => Level, () => OtherRun);
        Rooms.SetLocated(Giver);
    }

    public RoomGraphManager Graph { get; }
    public BfsMapper Bfs { get; }
    public RoomSearchService Search { get; }
    public RoomTracker Rooms { get; }
    public AutoWalkManager Walker { get; }
    public QuestTaskRunner Runner { get; }
    public QuestTaskRunStatus Status => Runner.Status;

    // ----- The character and the engines the runner drives, as a test sets them ----
    public int Level { get; set; } = 5;
    public string? OtherRun { get; set; }
    public string? Identity { get; set; } = "Test BBS/Anomaly/Ermias";
    public string? SurvivalBusy { get; set; }
    public string? MovementBusy { get; set; }
    // The movement holding the character is the player's own loop, Auto-Lair or walk,
    // which a run they start takes back; what it took.
    public bool MovementIsThePlayers { get; set; }
    public List<string> MovementTaken { get; } = new();
    // The party this character leads, counting itself: 1 alone.
    public int Party { get; set; } = 1;
    // Each member's task under way as their `@quest task` answer shows it (null: none), and
    // the members who give no answer: what the PartyTasks port reports.
    public Dictionary<string, QuestTaskProgress?> MemberTasks { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> SilentMembers { get; } = new();

    public static QuestTaskProgress Holding(string name, params (string Label, int Done, int Wanted)[] goals) => new()
    {
        Name = name,
        Goals = goals.Select(g => new QuestTaskGoal { Label = g.Label, Done = g.Done, Wanted = g.Wanted }).ToList(),
    };
    public bool AutoCombatOn { get; set; } = true;
    public HashSet<int> Present { get; } = new();
    public List<string> Engaged { get; } = new();
    // The hunts the runner started on the loop engine, why each ended, and a refusal to start one.
    public List<QuestRunHunt> Hunts { get; } = new();
    public List<string> HuntsStopped { get; } = new();
    public string? HuntRefusal { get; set; }
    // What the pack holds, the items a shop always has, and what each walk was to get on its way.
    public Dictionary<int, int> Carried { get; } = new();
    public HashSet<int> CertainSources { get; } = new();
    public List<Dictionary<int, int>> Fetches { get; } = new();

    // The game shows the room: the step into it lands.
    public void Arrive(RoomKey key)
    {
        Room r = Graph.GetRoom(key)!;
        Rooms.NoteRoomObserved(new RoomObservation(r.Name, new HashSet<Direction>(r.Exits.Keys)));
    }

    // Walk the walker's route to its destination, one room at a time.
    public void WalkThere()
    {
        RoomKey dest = Walker.Destination ?? throw new InvalidOperationException("no walk under way");
        IReadOnlyList<RoomKey> route = Walker.TryComputeRouteKeys(Rooms.State.CurrentRoom!.Key, dest)
            ?? throw new InvalidOperationException($"no route to {dest}");
        foreach (RoomKey room in route.Where(r => !r.Equals(Rooms.State.CurrentRoom?.Key))) Arrive(room);
    }

    // The server's `quest` reply: the daily under way with its counts (null: none) and the
    // dailies left.
    public static string[] Ledger(string? daily, int left, params (string Label, int Done, int Wanted)[] goals)
    {
        List<string> lines = new();
        if (daily is null) lines.Add("Daily: none.");
        else
        {
            lines.Add($"Daily: {daily}, for Noble Paladin Winterhawk.");
            lines.AddRange(goals.Select(g => $"  {g.Label}: {g.Done} of {g.Wanted}"));
        }
        lines.Add("Weekly: No weekly quest accepted. Type QUEST GUIDE to find a giver.");
        lines.Add("Daily tasks reset in 5 hours, 17 minutes; weekly tasks in 5 days, 5 hours.");
        lines.Add(left == 0 ? "You have finished all five daily tasks today."
            : $"You may finish {left} more daily task{(left == 1 ? "" : "s")} today.");
        return lines.ToArray();
    }

    // What `quest` answers from now on.
    public void Answers(params string[] reply) => Respond["quest"] = () => Reply(reply);

    public GameDataCache Cache { get; }
    public ServerFeed Feed { get; }
    public ProfileService Profile { get; } = TestProfiles.Loaded();
    public ManualTimers Timers { get; } = new();
    public QuestTaskTracker Tracker { get; }
    public List<string> Sent { get; } = new();
    public Dictionary<string, Action> Respond { get; } = new(StringComparer.OrdinalIgnoreCase);
    public bool InGame { get; set; } = true;
    public DateTimeOffset Now { get; set; } = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    // A command going out, as the client's outbound fan-out shows it to the tracker.
    public void Type(string command)
    {
        Tracker.ObserveOutbound(Encoding.Latin1.GetBytes(command + "\r\n"));
        if (Respond.TryGetValue(command, out Action? respond)) respond();
    }

    private void Send(string command)
    {
        Sent.Add(command);
        Type(command);
    }

    public void Reply(IEnumerable<string> lines)
    {
        foreach (string line in lines) Feed.Line(line);
    }

    public void Wait(TimeSpan by)
    {
        Now += by;
        Timers.Advance(by);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { /* best-effort cleanup of a temp folder */ }
    }
}
