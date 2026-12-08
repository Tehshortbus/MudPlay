using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MudPlay.Game.Map;
using MudPlay.Game.Quests.Crafts;
using MudPlay.Game.Quests.Runner;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// The run that gets the key a walk stops for and walks on through its door: the dragon
// key made at the Unholy Temple door (GAME_MECHANICS "The dragon key — five fangs in
// order at the Unholy Temple door"): to the door, a farm for the fangs the pack is short
// of on a lap through the serpents' lairs near it, the fangs put in in order with the
// room clear, and the walk on; and a key that only drops, farmed near its door.
public sealed class KeyCraftRunnerTests : IDisposable
{
    private readonly World _w = new();

    public void Dispose() => _w.Dispose();

    // Short of three fangs: the run walks to the door, farms them on a lap through the
    // lairs near it (picking a drop off the floor), comes back, waits out a monster in the
    // room, puts the five in order, and walks on through the door with the key.
    [Fact]
    public void MakesTheKey_FarmingWhatThePackIsShortOf_ThenWalksThrough()
    {
        _w.Carried[KeyRecipeReaderTests.BlackFang] = 1;
        _w.Carried[KeyRecipeReaderTests.GreenFang] = 1;

        Assert.Null(_w.Start());
        Assert.Contains(_w.Notices, n => n.Contains("short of white fang, blue fang, red fang", StringComparison.Ordinal));
        _w.Wait(TimeSpan.Zero);
        Assert.Equal(World.Door, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(_w.Runner.PollInterval);

        QuestRunHunt hunt = Assert.Single(_w.Hunts);
        Assert.Contains(World.ShopNorth, hunt.Circuit!);
        Assert.Contains(World.ShopSouth, hunt.Circuit!);
        Assert.Equal(new[] { World.White, World.Blue, World.Red }, hunt.Monsters.Order());
        Assert.True(_w.Runner.Hunts(KeyRecipeReaderTests.WhiteFang));
        Assert.False(_w.Runner.Hunts(KeyRecipeReaderTests.BlackFang));

        _w.OnFloor.Add(KeyRecipeReaderTests.WhiteFang);
        _w.Runner.OnFloorSurveyed();
        Assert.Contains("get white fang", _w.Sent);

        foreach (int fang in new[] { KeyRecipeReaderTests.WhiteFang, KeyRecipeReaderTests.BlueFang, KeyRecipeReaderTests.RedFang })
            _w.Carried[fang] = 1;
        _w.MonsterInRoom = true;
        _w.Wait(_w.Runner.PollInterval);
        Assert.Single(_w.HuntsStopped);
        Assert.Contains("clear of monsters", _w.Runner.Status.Doing, StringComparison.Ordinal);
        Assert.DoesNotContain(_w.Sent, c => c.StartsWith("put ", StringComparison.Ordinal));

        _w.MonsterInRoom = false;
        for (int i = 0; i < 60 && _w.Runner.Running; i++) _w.Wait(_w.Runner.PollInterval);

        Assert.Equal(new[] { "put white fang in slot", "put black fang in slot", "put green fang in slot", "put blue fang in slot", "put red fang in slot" },
            _w.Sent.Where(c => c.StartsWith("put ", StringComparison.Ordinal)));
        Assert.Equal(KeyCraftState.Done, _w.Runner.Status.State);
        Assert.Equal(World.Temple, _w.Walker.Destination);
        Assert.Contains(_w.Notices, n => n.Contains("Made the dragon key", StringComparison.Ordinal));
    }

    // A fang the slot doesn't take (a monster walked in between the look and the command)
    // is put in again; one that stays in the pack try after try ends the run, said.
    [Fact]
    public void AStepTheRoomKeepsRefusing_EndsTheRun()
    {
        foreach (int fang in new[] { KeyRecipeReaderTests.WhiteFang, KeyRecipeReaderTests.BlackFang, KeyRecipeReaderTests.GreenFang,
                     KeyRecipeReaderTests.BlueFang, KeyRecipeReaderTests.RedFang })
            _w.Carried[fang] = 1;
        _w.Refuses = true;
        _w.Rooms.SetLocated(World.Door);

        Assert.Null(_w.Start());
        for (int i = 0; i < 30 && _w.Runner.Running; i++) _w.Wait(_w.Runner.PollInterval);

        Assert.Empty(_w.Hunts);
        Assert.Equal(_w.Runner.MaxTries, _w.Sent.Count(c => c == "put white fang in slot"));
        Assert.Equal(KeyCraftState.Failed, _w.Runner.Status.State);
        Assert.Contains(_w.Notices, n => n.Contains("white fang stayed in the pack", StringComparison.Ordinal));
    }

    // The loop the run farms on stopping by itself (the player's Stop, a failure) before
    // the pack holds every fang ends the run; the toolbar's Stop ends it too.
    [Fact]
    public void TheFarmStoppingShort_EndsTheRun()
    {
        _w.Rooms.SetLocated(World.Door);
        Assert.Null(_w.Start());
        _w.Wait(TimeSpan.Zero);
        Assert.Single(_w.Hunts);

        _w.Runner.OnHuntEnded("stopped by the user");

        Assert.Equal(KeyCraftState.Failed, _w.Runner.Status.State);
        Assert.Contains("farm stopped", _w.Runner.Status.Reason, StringComparison.Ordinal);
        Assert.False(_w.Runner.Hunts(KeyRecipeReaderTests.WhiteFang));
    }

    // A key that only drops: the run walks to its door, farms it on a lap through its
    // dropper's lairs, picks it up, and walks on through the door; nothing is put in.
    [Fact]
    public void ADroppedKey_IsFarmedNearItsDoor_ThenWalkedThrough()
    {
        _w.Rooms.SetLocated(World.Door);
        Assert.Null(_w.Runner.Start(KeyRecipe.Dropped(KeyRecipeReaderTests.DragonKey, World.Door), World.Temple, onFoot: true));
        _w.Wait(TimeSpan.Zero);

        QuestRunHunt hunt = Assert.Single(_w.Hunts);
        Assert.Equal(new[] { World.Red }, hunt.Monsters);
        Assert.Contains(World.ShopSouth, hunt.Circuit!);
        Assert.True(_w.Runner.Hunts(KeyRecipeReaderTests.DragonKey));
        _w.OnFloor.Add(KeyRecipeReaderTests.DragonKey);
        _w.Runner.OnFloorSurveyed();
        Assert.Contains("get dragon key", _w.Sent);

        _w.Carried[KeyRecipeReaderTests.DragonKey] = 1;
        _w.Wait(_w.Runner.PollInterval);

        Assert.Single(_w.HuntsStopped);
        Assert.Equal(KeyCraftState.Done, _w.Runner.Status.State);
        Assert.Equal(World.Temple, _w.Walker.Destination);
        Assert.DoesNotContain(_w.Sent, c => c.StartsWith("put ", StringComparison.Ordinal));
        Assert.Contains(_w.Notices, n => n.Contains("Got the dragon key", StringComparison.Ordinal));
    }

    // A dropper found in one room only gets no loop: the run waits in that room and fights
    // it there when it turns up.
    [Fact]
    public void ADropperInOneRoom_IsWaitedForThere()
    {
        _w.KeyDropper = World.Keeper;
        _w.Rooms.SetLocated(World.Door);
        Assert.Null(_w.Runner.Start(KeyRecipe.Dropped(KeyRecipeReaderTests.DragonKey, World.Door), World.Temple, onFoot: true));
        _w.Wait(TimeSpan.Zero);

        Assert.Empty(_w.Hunts);
        Assert.Equal(World.ShopSouth, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(_w.Runner.PollInterval);
        Assert.Contains("waiting in", _w.Runner.Status.Doing, StringComparison.Ordinal);

        _w.MonsterHere = "key keeper";
        _w.Wait(_w.Runner.PollInterval);
        Assert.Equal(new[] { "key keeper" }, _w.Engaged);

        _w.Carried[KeyRecipeReaderTests.DragonKey] = 1;
        _w.Wait(_w.Runner.PollInterval);
        Assert.Equal(KeyCraftState.Done, _w.Runner.Status.State);
        Assert.Equal(World.Temple, _w.Walker.Destination);
    }

    // The dragon key's door, its room and the serpents' lairs about it, on Paradigm's room
    // numbers; the walker walks it, and the loop engine and the pack are stood in for.
    //
    //   3/605 Ruined Shop (lair)
    //     |S
    //   3/604 Dark Alleyway ─W─ 3/600 Dark Alleyway (entry)
    //     |E
    //   3/606 Dark Alleyway, Dead End (lair, CMD 475) ─W (Key: 757)─ 3/607 Unholy Temple
    //     |S
    //   3/611 Ruined Shop (lair; the key keeper's only one)
    private sealed class World : IDisposable
    {
        public static readonly RoomKey Entry = new(3, 600);
        public static readonly RoomKey Alley = new(3, 604);
        public static readonly RoomKey ShopNorth = new(3, 605);
        public static readonly RoomKey Door = KeyRecipeReaderTests.DoorRoom;
        public static readonly RoomKey Temple = new(3, 607);
        public static readonly RoomKey ShopSouth = new(3, 611);
        public const int White = 298, Black = 299, Green = 300, Blue = 301, Red = 302, Keeper = 303;

        private readonly string _root;

        public World()
        {
            _root = Path.Combine(Path.GetTempPath(), "mudplay-keycraft-" + Path.GetRandomFileName());
            string set = Path.Combine(_root, "alpha");
            Directory.CreateDirectory(set);
            const string Lair = "(Max 2): 298,299,300,301,302,[21-29-40-2]";
            (RoomKey Key, string Name, string Lair, int Cmd, (string Dir, string To)[] Exits)[] map =
            {
                (Entry, "Dark Alleyway", "", 0, new[] { ("E", Alley.ToString()) }),
                (Alley, "Dark Alleyway", "", 0, new[] { ("W", Entry.ToString()), ("N", ShopNorth.ToString()), ("E", Door.ToString()) }),
                (ShopNorth, "Ruined Shop", Lair, 0, new[] { ("S", Alley.ToString()) }),
                (Door, "Dark Alleyway, Dead End", Lair, 475, new[] { ("E", Alley.ToString()), ("S", ShopSouth.ToString()), ("W", $"{Temple} (Key: 757 [or 81 picklocks])") }),
                (ShopSouth, "Ruined Shop", "(Max 2): 298,299,300,301,302,303,[21-29-40-2]", 0, new[] { ("N", Door.ToString()) }),
                (Temple, "Unholy Temple", "", 0, new[] { ("E", $"{Door} (Key: 757 [or 81 picklocks/strength])") }),
            };
            File.WriteAllText(Path.Combine(set, "Rooms.json"), JsonSerializer.Serialize(map.Select(r =>
            {
                Dictionary<string, object> row = new()
                {
                    ["Map Number"] = r.Key.Map, ["Room Number"] = r.Key.Room, ["Name"] = r.Name, ["Light"] = 0, ["Shop"] = 0,
                    ["Lair"] = r.Lair, ["Delay"] = 0, ["NPC"] = 0, ["CMD"] = r.Cmd,
                };
                foreach (string dir in new[] { "N", "S", "E", "W", "NE", "NW", "SE", "SW", "U", "D" })
                    row[dir] = r.Exits.FirstOrDefault(e => e.Dir == dir) is { Dir: not null } exit ? exit.To : "0";
                return row;
            })));
            File.WriteAllText(Path.Combine(set, "TBInfo.json"), JsonSerializer.Serialize(new[]
            {
                new Dictionary<string, object> { ["Number"] = 475, ["Action"] = KeyRecipeReaderTests.DragonScript(), ["Called From"] = "Room 3/606" },
            }));
            File.WriteAllText(Path.Combine(set, "Monsters.json"), JsonSerializer.Serialize(
                new[] { (White, "white dragon serpent"), (Black, "black dragon serpent"), (Green, "green dragon serpent"), (Blue, "blue dragon serpent"),
                    (Red, "red dragon serpent"), (Keeper, "key keeper") }.Select(m =>
                    new Dictionary<string, object> { ["Number"] = m.Item1, ["Name"] = m.Item2, ["Summoned By"] = "", ["DeathSpell"] = 0 })));
            File.WriteAllText(Path.Combine(set, "Items.json"), JsonSerializer.Serialize(new[]
            {
                (KeyRecipeReaderTests.WhiteFang, "white fang", "Monster #298(50%)"),
                (KeyRecipeReaderTests.BlackFang, "black fang", "Monster #299(50%)"),
                (KeyRecipeReaderTests.GreenFang, "green fang", "Monster #300(50%)"),
                (KeyRecipeReaderTests.BlueFang, "blue fang", "Monster #301(50%)"),
                (KeyRecipeReaderTests.RedFang, "red fang", "Monster #302(50%)"),
                (KeyRecipeReaderTests.DragonKey, "dragon key", "Textblock #475, Room(put red fang in slot|insert red fang) 3/606"),
            }.Select(i => new Dictionary<string, object> { ["Number"] = i.Item1, ["Name"] = i.Item2, ["Obtained From"] = i.Item3 })));
            Cache = new GameDataCache(_root);
            Cache.SwitchSet("alpha");

            TBInfoStore textblocks = new(Cache);
            textblocks.OnActiveSetChanged("alpha");
            Graph = new RoomGraphManager(Cache, log: null, textblocks);
            Graph.OnActiveSetChanged("alpha");
            Bfs = new BfsMapper(Graph);
            Rooms = new RoomTracker(Graph);
            MovementFilter filter = new(Profile)
            {
                StrengthProvider = () => 0,
                PicklocksProvider = () => 0,
                InventoryReadyProbe = () => true,
                ItemCarriedProbe = item => Carried.GetValueOrDefault(item) > 0,
            };
            Walker = new AutoWalkManager(Graph, Bfs, Rooms, new MovementCoordinator(), filter);
            Walker.SetWireSender(_ => { });
            RoomSearchService search = new(Graph, Cache, Bfs, new RoomBlacklistStore());
            Dictionary<int, int> dropper = new()
            {
                [KeyRecipeReaderTests.WhiteFang] = White, [KeyRecipeReaderTests.BlackFang] = Black,
                [KeyRecipeReaderTests.GreenFang] = Green, [KeyRecipeReaderTests.BlueFang] = Blue, [KeyRecipeReaderTests.RedFang] = Red,
            };
            Recipe = KeyRecipeReader.Find(KeyRecipeReaderTests.DragonKey,
                "Textblock #475, Room(put red fang in slot|insert red fang) 3/606",
                room => Graph.GetRoom(room) is { Cmd: > 0 } r ? textblocks.GetEntry(r.Cmd)?.Action : null)!;
            Runner = new KeyCraftRunner(new QuestRunPorts
            {
                GameData = Cache,
                QuestFor = (_, _) => null,
                Ineligible = _ => null,
                MonsterRooms = id => search.QuestKillRooms().TryGetValue(id, out IReadOnlyList<RoomKey>? rooms) ? rooms : Array.Empty<RoomKey>(),
                ReadFresh = (flag, _) => System.Threading.Tasks.Task.FromResult(Game.Quests.QuestFlagReading.Unknown(flag, Now)),
                Epoch = () => 0,
                CannotRead = () => null,
                Identity = () => "Test BBS/Paradigm/Shetan",
                CurrentRoom = () => Rooms.State.CurrentRoom?.Key,
                Distance = (a, b) => Bfs.DistanceBetween(a, b, Walker.AutomaticWalkFilter()),
                Distances = (from, rooms) =>
                {
                    IReadOnlyDictionary<RoomKey, int> found = Bfs.ComputeDistancesTo(from, rooms, Walker.AutomaticWalkFilter());
                    return rooms.Where(found.ContainsKey).Distinct().ToDictionary(r => r, r => found[r]);
                },
                LairRooms = search.LairRooms,
                Droppers = item => item == KeyRecipeReaderTests.DragonKey ? new[] { KeyDropper }
                    : dropper.TryGetValue(item, out int monster) ? new[] { monster } : Array.Empty<int>(),
                // The run walks through its own walk, never through this.
                WalkTo = (_, _, _, _) => "the key run walks on its own",
                WalkDestination = () => Walker.Destination,
                WalkJourney = () => Walker.Journey?.Destination,
                StopWalk = reason => Walker.Stop(reason),
                MovementBusy = () => null,
                StartHunt = hunt =>
                {
                    Hunts.Add(hunt);
                    return null;
                },
                StopHunt = reason => HuntsStopped.Add(reason),
                SurvivalBusy = () => null,
                Fighting = () => false,
                AutoCombatOn = () => true,
                MonsterHere = id => id == KeyDropper ? MonsterHere : null,
                Engage = Engaged.Add,
                Send = Send,
                CarriedCount = id => Carried.GetValueOrDefault(id),
                InventoryLoaded = () => true,
                RefreshInventory = () => Sent.Add("i"),
                ItemName = id => Cache.FindNameByNumber("Items", id),
                ItemOnFloor = OnFloor.Contains,
                ArmTimer = Timers.Schedule,
                Now = () => Now,
            },
            roomClear: () => !MonsterInRoom,
            walk: (to, onFoot) => QuestRunWalkStart.Start(Walker, () => Walker.WalkTo(to, avoidTeleports: onFoot)),
            otherRun: () => null,
            notice: Notices.Add);
            Rooms.SetLocated(Entry);
        }

        public GameDataCache Cache { get; }
        public ProfileService Profile { get; } = TestProfiles.Loaded();
        public RoomGraphManager Graph { get; }
        public BfsMapper Bfs { get; }
        public RoomTracker Rooms { get; }
        public AutoWalkManager Walker { get; }
        public KeyRecipe Recipe { get; }
        public KeyCraftRunner Runner { get; }
        public ManualTimers Timers { get; } = new();
        public DateTimeOffset Now { get; set; } = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

        public Dictionary<int, int> Carried { get; } = new();
        public HashSet<int> OnFloor { get; } = new();
        public bool MonsterInRoom { get; set; }
        // What drops the key when it only drops, and its name while it stands in the room.
        public int KeyDropper { get; set; } = Red;
        public string? MonsterHere { get; set; }
        public List<string> Engaged { get; } = new();
        // The slot takes nothing: each fang stays in the pack.
        public bool Refuses { get; set; }
        public List<string> Sent { get; } = new();
        public List<string> Notices { get; } = new();
        public List<QuestRunHunt> Hunts { get; } = new();
        public List<string> HuntsStopped { get; } = new();

        public string? Start() => Runner.Start(Recipe, Temple, onFoot: true);

        // The slot takes the fang typed for, and the red fang, last, gives the key: the
        // order is the runner's to keep, so the stand-in doesn't check it.
        private void Send(string command)
        {
            Sent.Add(command);
            if (Refuses) return;
            foreach (KeyRecipeStep step in Recipe.Steps.Where(s => s.Command == command))
            {
                Carried[step.Item] = Carried.GetValueOrDefault(step.Item) - 1;
                if (step.Item == KeyRecipeReaderTests.RedFang) Carried[KeyRecipeReaderTests.DragonKey] = 1;
            }
        }

        public void Arrive(RoomKey key)
        {
            Room r = Graph.GetRoom(key)!;
            Rooms.NoteRoomObserved(new RoomObservation(r.Name, new HashSet<Direction>(r.Exits.Keys)));
        }

        public void WalkThere()
        {
            RoomKey dest = Walker.Destination ?? throw new InvalidOperationException("no walk under way");
            IReadOnlyList<RoomKey> route = Walker.TryComputeRouteKeys(Rooms.State.CurrentRoom!.Key, dest)
                ?? throw new InvalidOperationException($"no route to {dest}");
            foreach (RoomKey room in route.Where(r => !r.Equals(Rooms.State.CurrentRoom?.Key))) Arrive(room);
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
}
