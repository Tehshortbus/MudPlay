using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using MudPlay.Game.Map;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using Xunit;

namespace MudPlay.Tests;

// Rooms the game data lacks (RoomDiscoverer, DiscoveredRecordStore's rooms): a room
// display no room of the data could have shown is filed under the number the game
// gives it, or one of the client's own in the map it was walked into from when the
// game can't be asked. Each exit it shows leads to an unvisited room until walked,
// when that room becomes the room it led into. A client number takes the game's
// once the game can be asked, and is folded into the room an import has. A number
// the game gives for a room the data has is checked against the display: one that
// fits was never missing, one that differs is put to the user to update or ignore.
public sealed class DiscoveredRoomTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mudplay-discovered-rooms-" + Guid.NewGuid().ToString("N"));

    public DiscoveredRoomTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { /* a temp folder left behind is harmless */ }
    }

    // Town Square (1/1) leads north to North Road (1/2); east of it is a garden the
    // data leaves out. The cellar (1/3) shipped with no name.
    private const string Rooms = """
        [
          { "Map Number": 1, "Room Number": 1, "Name": "Town Square",
            "Light": 0, "Shop": 0, "Lair": "", "Delay": 0,
            "N": "1/2", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "1/3" },
          { "Map Number": 1, "Room Number": 2, "Name": "North Road",
            "Light": 0, "Shop": 0, "Lair": "", "Delay": 0,
            "N": "0", "S": "1/1", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 3, "Name": "",
            "Light": 0, "Shop": 0, "Lair": "", "Delay": 0,
            "N": "0", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "1/1", "D": "0" }
        ]
        """;

    private sealed class World : IDisposable
    {
        public required GameDataCache Cache { get; init; }
        public required DiscoveredRecordStore Store { get; init; }
        public required RoomGraphManager Graph { get; init; }
        public required RoomTracker Tracker { get; init; }
        public required ServerFeed Feed { get; init; }
        public ParadigmPositionResolver? Rm { get; set; }
        public List<string> Notices { get; } = new();
        public List<string> Sent { get; } = new();
        public List<string> Asked { get; } = new();
        public required LogService Log { get; init; }
        public bool Logged(string text) => Log.Snapshot().Any(e => e.Message.Contains(text, StringComparison.Ordinal));
        public bool Update { get; set; }
        public Direction? Draw { get; set; }
        public List<string> DirectionAsked { get; } = new();
        public required OutboundMovementObserver Outbound { get; init; }

        // A command typed at the terminal, as the wire sends it.
        public void Type(string command) => Outbound.ObserveOutbound(Encoding.Latin1.GetBytes(command + "\r\n"));

        public void Walk(Direction dir) => Tracker.NoteMoveSentByObserver(dir);

        public void Show(string name, params Direction[] exits)
        {
            Feed.Line($"\u001b[1;36m{name}\u001b[0m");
            Feed.Line($"Obvious exits: {string.Join(", ", exits.Select(d => d.ToLongName()))}.");
        }

        public void Dispose() => Rm?.Dispose();
    }

    private World Open(bool paradigm)
    {
        string dir = Path.Combine(_root, "w");
        Directory.CreateDirectory(dir);
        if (!File.Exists(Path.Combine(dir, "Rooms.json"))) File.WriteAllText(Path.Combine(dir, "Rooms.json"), Rooms);
        if (paradigm) File.WriteAllText(Path.Combine(dir, "Info.json"), "[{\"Legit\":2}]");

        GameDataCache cache = new(_root);
        LogService log = new(capacity: 2000);
        DiscoveredRecordStore store = new(log, setDirFor: set => Path.Combine(_root, set));
        RoomGraphManager graph = new(cache);
        cache.ActiveSetChanged += store.OnActiveSetChanged;
        store.Changed += cache.DiscoveredRecordsChanged;
        cache.ActiveSetChanged += graph.OnActiveSetChanged;
        cache.SwitchSet("w");

        MessageRouter router = new();
        DefaultPatterns.Seed(router);
        RoomTracker tracker = new(graph);
        ServerFeed feed = new(router);
        World world = new()
        {
            Cache = cache, Store = store, Graph = graph, Tracker = tracker, Feed = feed, Log = log,
            Outbound = new OutboundMovementObserver(tracker, log),
        };
        if (paradigm)
        {
            EngineRecoveryGate gate = new(graph, tracker);
            world.Rm = new ParadigmPositionResolver(router, tracker, gate, cache, schedule: new ManualTimers().Arm);
            world.Rm.SetWireSender(bytes => world.Sent.Add(Encoding.Latin1.GetString(bytes).Trim()));
        }

        RoomDiscoverer discoverer = new(store, graph, tracker, cache,
            enabled: () => true,
            ensureSet: () => true,
            canLocate: () => world.Rm?.Enabled == true,
            requestLocate: reason => world.Rm?.TryRequestResync(reason) == true,
            askUpdate: (title, body) =>
            {
                world.Asked.Add(body);
                return Task.FromResult(world.Update);
            },
            notice: world.Notices.Add,
            reloadRooms: () => graph.OnActiveSetChanged("w"),
            askDirection: (title, body) =>
            {
                world.DirectionAsked.Add(body);
                return Task.FromResult(world.Draw);
            },
            log: log);
        world.Outbound.CommandSent += discoverer.NoteCommandSent;
        world.Outbound.DirectionalMoveSent += discoverer.NoteDirectionSent;
        RoomDisplayParser display = new(feed.Lines, tracker);
        display.RoomParsed += discoverer.NoteDisplay;
        tracker.RoomDisplayRead += discoverer.AfterDisplayRead;
        if (world.Rm is { } rm)
        {
            rm.TakesMissingRoom = discoverer.TakeMissingRoom;
            rm.PositionResolved += discoverer.NoteLocated;
        }
        return world;
    }

    private JsonArray FileRows() =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(_root, "w", "discovered_rooms.json")))!.AsArray();

    private JsonObject FileRow(RoomKey key) =>
        FileRows().Select(r => r!.AsObject()).Single(r => DiscoveredRecordStore.TryRoomKeyOf(r, out RoomKey k) && k == key);

    private static RoomKey Client(int n) => new(1, DiscoveredRecordStore.FirstNumber + n);

    // From Town Square, east into the garden the data leaves out.
    private static void WalkIntoTheGarden(World w, params Direction[] exits)
    {
        w.Tracker.SetLocated(new RoomKey(1, 1));
        w.Walk(Direction.E);
        w.Show("Hidden Garden", exits.Length == 0 ? [Direction.W] : exits);
    }

    [Fact]
    public void WithNoWayToAskTheGame_ARoomWalkedIntoIsNumberedInItsMap_ItsExitsLeadToUnvisitedRooms()
    {
        using World w = Open(paradigm: false);

        WalkIntoTheGarden(w);

        RoomKey garden = Client(0), west = Client(1);
        Assert.Equal(garden, w.Tracker.State.CurrentRoom?.Key);
        Assert.Equal(garden, w.Graph.GetRoom(new RoomKey(1, 1))!.Exits[Direction.E].Target);
        Assert.Contains(w.Notices, n => n.Contains("NEW ROOM DISCOVERED: Hidden Garden (1/900001, numbered by the client)"));
        JsonObject row = FileRow(garden);
        Assert.Equal("1/1 e", (string?)row["EnteredBy"]);
        Assert.Equal("client", (string?)row["Numbered"]);
        Assert.Equal("1/900002", (string?)row["W"]);
        Assert.True(w.Graph.IsUnvisited(west));
        Assert.Equal("?", w.Graph.GetRoom(west)!.Name);
        Assert.True(w.Logged("exits not walked yet lead to unvisited rooms 1/900002 (W)"));

        // Walked back, the unvisited room is the square, and goes.
        w.Walk(Direction.W);
        w.Show("Town Square", Direction.N, Direction.E, Direction.D);

        Assert.Equal(new RoomKey(1, 1), w.Tracker.State.CurrentRoom?.Key);
        Assert.Equal("1/1", (string?)FileRow(garden)["W"]);
        Assert.Null(w.Graph.GetRoom(west));
        Assert.True(w.Logged("unvisited room 1/900002 (W of 1/900001) is now known: 1/1 'Town Square'"));

        // Read again from the files, the walked exits are there both ways.
        using World again = Open(paradigm: false);
        Assert.Equal(garden, again.Graph.GetRoom(new RoomKey(1, 1))!.Exits[Direction.E].Target);
        Assert.Equal(new RoomKey(1, 1), again.Graph.GetRoom(garden)!.Exits[Direction.W].Target);
        Assert.Equal("Hidden Garden", again.Graph.GetRoom(garden)!.Name);
        Assert.Null(again.Graph.GetRoom(west));
    }

    [Fact]
    public void WalkingAnExitToAnUnvisitedRoom_IntoAnotherNewOne_MakesTheUnvisitedRoomThatRoom()
    {
        using World w = Open(paradigm: false);
        WalkIntoTheGarden(w, Direction.N, Direction.W);
        RoomKey north = Client(1);
        Assert.True(w.Graph.IsUnvisited(north));

        w.Walk(Direction.N);
        w.Show("Rose Bower", Direction.S);

        Assert.Equal(north, w.Tracker.State.CurrentRoom?.Key);
        Assert.False(w.Graph.IsUnvisited(north));
        Assert.Equal("Rose Bower", w.Graph.GetRoom(north)!.Name);
        Assert.Equal(DiscoveredRecordStore.NewRoom, (string?)FileRow(north)["Discovered"]);
        Assert.True(w.Graph.IsUnvisited(w.Graph.GetRoom(north)!.Exits[Direction.S].Target));
        Assert.True(w.Logged("unvisited room 1/900002 (N of 1/900001) is now known: 1/900002 'Rose Bower'"));
    }

    [Fact]
    public void ADisplayFromAnUnsureSpot_IsNotNumberedByTheClient()
    {
        using World w = Open(paradigm: false);

        w.Show("Hidden Garden", Direction.W);

        Assert.False(File.Exists(Path.Combine(_root, "w", "discovered_rooms.json")));
        Assert.Empty(w.Notices);
    }

    [Fact]
    public void OnParadigm_TheGameIsAskedAtOnce_AndTheRoomTakesTheNumberItGives()
    {
        using World w = Open(paradigm: true);

        WalkIntoTheGarden(w);
        Assert.Contains("rm", w.Sent);
        w.Feed.Line("Location:      1,7");

        RoomKey garden = new(1, 7);
        Assert.Equal(garden, w.Tracker.State.CurrentRoom?.Key);
        Assert.Equal("Hidden Garden", w.Graph.GetRoom(garden)!.Name);
        Assert.Equal(garden, w.Graph.GetRoom(new RoomKey(1, 1))!.Exits[Direction.E].Target);
        Assert.True(w.Graph.IsUnvisited(w.Graph.GetRoom(garden)!.Exits[Direction.W].Target));
        Assert.Null(FileRow(garden)["Numbered"]);
        Assert.Contains(w.Notices, n => n.Contains("NEW ROOM DISCOVERED: Hidden Garden (1/7)"));
        Assert.Empty(w.Asked);
    }

    [Fact]
    public void AClientNumberedRoom_TakesTheGamesNumber_OnceTheGameCanBeAsked()
    {
        using (World w = Open(paradigm: false)) WalkIntoTheGarden(w);

        using World later = Open(paradigm: true);
        later.Tracker.SetLocated(Client(0));
        later.Show("Hidden Garden", Direction.W);
        Assert.Contains("rm", later.Sent);
        later.Feed.Line("Location:      1,9");

        RoomKey garden = new(1, 9);
        Assert.Equal(garden, later.Tracker.State.CurrentRoom?.Key);
        Assert.Null(later.Graph.GetRoom(Client(0)));
        Assert.Equal("Hidden Garden", later.Graph.GetRoom(garden)!.Name);
        Assert.Equal(garden, later.Graph.GetRoom(new RoomKey(1, 1))!.Exits[Direction.E].Target);
        Assert.Equal("1/9 w", (string?)FileRow(Client(1))["EnteredBy"]);
        Assert.True(later.Logged("room 1/900001, numbered by the client, is the game's 1/9."));
    }

    [Fact]
    public void ARoomTheGameNamesThatTheDataHasAndFits_WasNeverMissing()
    {
        using World w = Open(paradigm: true);

        w.Show("Dusty Cellar", Direction.U);
        w.Feed.Line("Location:      1,3");

        Assert.Equal(new RoomKey(1, 3), w.Tracker.State.CurrentRoom?.Key);
        Assert.False(File.Exists(Path.Combine(_root, "w", "discovered_rooms.json")));
        Assert.Empty(w.Asked);
        Assert.Empty(w.Notices);
    }

    [Fact]
    public void ARoomTheGameNamesThatDiffersFromTheData_IsPutToTheUser_AskedAgainWhenIgnored()
    {
        using World w = Open(paradigm: true);

        w.Show("Old North Road", Direction.N, Direction.S);
        w.Feed.Line("Location:      1,2");

        string asked = Assert.Single(w.Asked);
        Assert.Contains("'North Road'", asked);
        Assert.Contains("'Old North Road'", asked);
        Assert.False(File.Exists(Path.Combine(_root, "w", "discovered_rooms.json")));
        Assert.Equal("North Road", w.Graph.GetRoom(new RoomKey(1, 2))!.Name);

        w.Update = true;
        w.Rm!.TryRequestResync("again", force: true);
        w.Show("Old North Road", Direction.N, Direction.S);
        w.Feed.Line("Location:      1,2");

        Assert.Equal(2, w.Asked.Count);
        Room road = w.Graph.GetRoom(new RoomKey(1, 2))!;
        Assert.Equal("Old North Road", road.Name);
        Assert.Equal(new RoomKey(1, 1), road.Exits[Direction.S].Target);
        Assert.True(w.Graph.IsUnvisited(road.Exits[Direction.N].Target));
        JsonObject row = FileRow(new RoomKey(1, 2));
        Assert.Equal(DiscoveredRecordStore.CorrectedRoom, (string?)row["Discovered"]);
        Assert.Equal("1/1", (string?)row["S"]);
    }

    [Fact]
    public void AnImportThatHasAClientNumberedRoom_FoldsItIn_ByTheExitItWasEnteredBy()
    {
        using (World w = Open(paradigm: false)) WalkIntoTheGarden(w, Direction.W, Direction.N);

        string other = Path.Combine(_root, "other");
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(other, "Rooms.json"), Rooms);
        Assert.Equal((3, 0), DiscoveredRecordStore.Merge(Path.Combine(_root, "w"), other));
        Assert.Equal((0, 3), DiscoveredRecordStore.Merge(Path.Combine(_root, "w"), other));

        // The import now has the garden as 1/4, east of the square, with a west exit.
        string imported = Rooms.TrimEnd().TrimEnd(']').Replace(
            "\"E\": \"0\", \"W\": \"0\", \"NE\": \"0\", \"NW\": \"0\", \"SE\": \"0\", \"SW\": \"0\", \"U\": \"0\", \"D\": \"1/3\"",
            "\"E\": \"1/4\", \"W\": \"0\", \"NE\": \"0\", \"NW\": \"0\", \"SE\": \"0\", \"SW\": \"0\", \"U\": \"0\", \"D\": \"1/3\"")
            + """
            , { "Map Number": 1, "Room Number": 4, "Name": "Hidden Garden",
                "N": "0", "S": "0", "E": "0", "W": "1/1", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" } ]
            """;
        File.WriteAllText(Path.Combine(_root, "w", "Rooms.json"), imported);
        using World after = Open(paradigm: false);

        // The west placeholder goes (the import has that exit); the north one, which
        // the import lacks, now hangs off the real room.
        JsonObject north = Assert.Single(after.Store.Rows(DiscoveredRecordStore.RoomsTable));
        Assert.Equal(DiscoveredRecordStore.UnvisitedRoom, (string?)north["Discovered"]);
        Assert.Contains("1/4 n", (string?)north["EnteredBy"]);
        Assert.True(after.Graph.IsUnvisited(after.Graph.GetRoom(new RoomKey(1, 4))!.Exits[Direction.N].Target));
        Assert.Null(after.Graph.GetRoom(Client(0)));
        Assert.True(after.Logged("room 1/900001, numbered by the client, is 1/4 of the game data; folded into it."));
    }

    [Fact]
    public void ARoomReachedByATypedCommand_IsAdded_AndDrawnTheWayTheUserPicks_AsACommandExit()
    {
        using World w = Open(paradigm: false);
        w.Tracker.SetLocated(new RoomKey(1, 2));
        w.Draw = Direction.N;

        w.Type("borrow skiff");
        w.Feed.Line("You climb into one of the skiffs, and row to Silvermere.");
        w.Show("Small Pier", Direction.N, Direction.S);

        RoomKey pier = Client(0);
        Assert.Equal(pier, w.Tracker.State.CurrentRoom?.Key);
        Assert.Contains("'borrow skiff' took you from North Road to Small Pier.", Assert.Single(w.DirectionAsked));
        // North Road is the import's, so the exit rides on the new room's row.
        Assert.Contains("1/2 n borrow skiff", (string?)FileRow(pier)["EnteredBy"]);
        RoomExit exit = w.Graph.GetRoom(new RoomKey(1, 2))!.Exits[Direction.N];
        Assert.Equal(pier, exit.Target);
        Assert.Equal(RoomExitHint.Text, exit.Hint);
        Assert.Equal(["borrow skiff"], exit.TextCommands);
        Assert.Contains(w.Notices, n => n.Contains("EXIT DRAWN: 'borrow skiff' leads N of North Road"));

        // Read again from the files, the command exit is there.
        using World again = Open(paradigm: false);
        Assert.Equal(["borrow skiff"], again.Graph.GetRoom(new RoomKey(1, 2))!.Exits[Direction.N].TextCommands);
    }

    [Fact]
    public void ARoomReachedByATypedCommand_ThatIsNotAnExit_IsAddedUndrawn()
    {
        using World w = Open(paradigm: false);
        w.Tracker.SetLocated(new RoomKey(1, 2));

        w.Type("cast teleport");
        w.Show("Small Pier", Direction.N);

        Assert.Single(w.DirectionAsked);
        Assert.False(w.Graph.GetRoom(new RoomKey(1, 2))!.Exits.ContainsKey(Direction.N));
        Assert.True(w.Logged("'cast teleport' from 1/2: the user drew no exit"));
    }
}
