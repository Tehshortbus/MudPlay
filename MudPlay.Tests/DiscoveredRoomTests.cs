using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using MudPlay.Game.Cash;
using MudPlay.Game.GameData;
using MudPlay.Game.Inventory;
using MudPlay.Game.Map;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using MudPlay.ViewModels.GameData.Tables;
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
        public RoomDiscoverer Discoverer { get; set; } = null!;
        public AutoBuyManager Buy { get; set; } = null!;
        public ShopDiscoverer Shops { get; set; } = null!;

        // A shop's `list` readout, as the game prints it, closed by the prompt.
        public void List(params (string Item, int Quantity, string Price)[] rows)
        {
            Feed.Line("The following items are for sale here:");
            Feed.Line("");
            Feed.Line("Item" + new string(' ', 26) + "Quantity" + new string(' ', 4) + "Price");
            Feed.Line(new string('-', 54));
            foreach ((string item, int quantity, string price) in rows)
                Feed.Line(item.PadRight(30) + quantity.ToString(System.Globalization.CultureInfo.InvariantCulture).PadRight(12) + price);
            Buy.NotePromptSeen();
        }

        // A command typed at the terminal, as the wire sends it.
        public void Type(string command) => Outbound.ObserveOutbound(Encoding.Latin1.GetBytes(command + "\r\n"));

        public void Walk(Direction dir) => Tracker.NoteMoveSentByObserver(dir);

        // The game echoing a command on its prompt, as it does just before it answers.
        public void Echo(string command) => Feed.Line("[HP=41/MA=39]:" + command);

        public InboundMoveEchoScanner Echoes { get; set; } = null!;

        public void Show(string name, params Direction[] exits)
        {
            Feed.Line($"\u001b[1;36m{name}\u001b[0m");
            Feed.Line($"Obvious exits: {string.Join(", ", exits.Select(d => d.ToLongName()))}.");
        }

        public void Dispose()
        {
            Rm?.Dispose();
            Echoes?.Dispose();
        }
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
        ItemNameStore itemNames = new(cache);
        itemNames.OnActiveSetChanged("w");
        store.Changed += table => { if (table == DiscoveredRecordStore.ItemsTable) itemNames.OnActiveSetChanged("w"); };
        DiscoveryWatcher items = new(store, cache, itemNames.FindByName, _ => false, _ => false,
            () => true, () => true, world.Notices.Add, markHostile: _ => { }, defer: action => action());
        world.Echoes = new InboundMoveEchoScanner(feed.Lines, tracker);
        world.Discoverer = discoverer;
        world.Buy = new AutoBuyManager(router, resolve: _ => null, countCarried: _ => 0, isEnabled: () => false, log: log);
        world.Buy.AttachLineExtractor(feed.Lines);
        world.Shops = new ShopDiscoverer(store, cache, tracker, graph, items, new CurrencyNaming().Canonicalize,
            markRoomShop: discoverer.MarkShop, enabled: () => true, ensureSet: () => true, notice: world.Notices.Add, log: log);
        world.Buy.StockListed += world.Shops.NoteStock;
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

    private static RoomKey Client(int n) => new(DiscoveredRecordStore.ClientRoomMap, 1 + n);

    // From Town Square, east into the garden the data leaves out.
    private static void WalkIntoTheGarden(World w, params Direction[] exits)
    {
        w.Tracker.SetLocated(new RoomKey(1, 1));
        w.Walk(Direction.E);
        w.Show("Hidden Garden", exits.Length == 0 ? [Direction.W] : exits);
    }

    [Fact]
    public void WithNoWayToAskTheGame_ARoomWalkedIntoIsNumberedInTheClientsMap_ItsWayBackAssumed_ItsOtherExitsUnvisited()
    {
        using World w = Open(paradigm: false);

        WalkIntoTheGarden(w, Direction.N, Direction.W);

        RoomKey garden = Client(0), north = Client(1), square = new(1, 1);
        Assert.Equal(garden, w.Tracker.State.CurrentRoom?.Key);
        Assert.Equal(garden, w.Graph.GetRoom(square)!.Exits[Direction.E].Target);
        Assert.Contains(w.Notices, n => n.Contains("NEW ROOM DISCOVERED: Hidden Garden (500/1, numbered by the client)"));
        JsonObject row = FileRow(garden);
        Assert.Equal("1/1 e", (string?)row["EnteredBy"]);
        Assert.Equal("client", (string?)row["Numbered"]);
        // Walked in going east: west is taken to lead back, until walked.
        Assert.Equal("1/1", (string?)row["W"]);
        Assert.Equal("w", (string?)row[DiscoveredRecordStore.AssumedColumn]);
        Assert.True(w.Graph.GetRoom(garden)!.Exits[Direction.W].Assumed);
        Assert.True(w.Logged("500/1 W is taken to lead back to 1/1, until walked"));
        Assert.Equal("500/2", (string?)row["N"]);
        Assert.True(w.Graph.IsUnvisited(north));
        Assert.Equal("?", w.Graph.GetRoom(north)!.Name);
        Assert.True(w.Logged("exits not walked yet lead to unvisited rooms 500/2 (N)"));

        // Walked back, it led back as assumed, and is walked now.
        w.Walk(Direction.W);
        w.Show("Town Square", Direction.N, Direction.E, Direction.D);

        Assert.Equal(square, w.Tracker.State.CurrentRoom?.Key);
        Assert.Equal("1/1", (string?)FileRow(garden)["W"]);
        Assert.Null(FileRow(garden)[DiscoveredRecordStore.AssumedColumn]);
        Assert.False(w.Graph.GetRoom(garden)!.Exits[Direction.W].Assumed);
        Assert.True(w.Logged("500/1 W walked: it leads back to 1/1, as assumed"));

        // Read again from the files, the walked exits are there both ways.
        using World again = Open(paradigm: false);
        Assert.Equal(garden, again.Graph.GetRoom(square)!.Exits[Direction.E].Target);
        Assert.Equal(square, again.Graph.GetRoom(garden)!.Exits[Direction.W].Target);
        Assert.False(again.Graph.GetRoom(garden)!.Exits[Direction.W].Assumed);
        Assert.Equal("Hidden Garden", again.Graph.GetRoom(garden)!.Name);
        Assert.True(again.Graph.IsDiscoveredRoom(garden));
        Assert.False(again.Graph.IsDiscoveredRoom(square));
        Assert.True(again.Graph.IsUnvisited(north));
    }

    [Fact]
    public void AnAssumedWayBack_ThatLeadsSomewhereElse_IsSetToWhereItLed()
    {
        using World w = Open(paradigm: false);
        WalkIntoTheGarden(w, Direction.W);
        RoomKey garden = Client(0);
        Assert.True(w.Graph.GetRoom(garden)!.Exits[Direction.W].Assumed);

        w.Walk(Direction.W);
        w.Show("Thorny Maze", Direction.E);

        RoomKey maze = Client(1);
        Assert.Equal(maze, w.Tracker.State.CurrentRoom?.Key);
        Exit(w, garden, Direction.W, maze, assumed: false);
        Assert.Equal("500/2", (string?)FileRow(garden)["W"]);
        Assert.True(w.Logged("500/1 W walked: it leads to 500/2, not back to 1/1 as assumed"));
        // The maze, walked into going west, takes its east to lead back to the garden.
        Exit(w, maze, Direction.E, garden, assumed: true);
    }

    [Fact]
    public void RoomsSavedBeforeWaysBackWereAssumed_TakeThemAtLoad_FromTheExitWalkedIn()
    {
        // As an earlier client saved them: the garden walked into east from the square
        // and the bower north from the garden, each way back an unvisited room.
        Directory.CreateDirectory(Path.Combine(_root, "w"));
        File.WriteAllText(Path.Combine(_root, "w", "discovered_rooms.json"), """
            [
              { "Map Number": 500, "Room Number": 1, "Name": "Hidden Garden", "Discovered": "new", "Numbered": "client",
                "EnteredBy": "1/1 e", "W": "500/2", "N": "500/3" },
              { "Map Number": 500, "Room Number": 2, "Name": "?", "Discovered": "unvisited", "Numbered": "client", "EnteredBy": "500/1 w" },
              { "Map Number": 500, "Room Number": 3, "Name": "Rose Bower", "Discovered": "new", "Numbered": "client", "S": "500/4" },
              { "Map Number": 500, "Room Number": 4, "Name": "?", "Discovered": "unvisited", "Numbered": "client", "EnteredBy": "500/3 s" }
            ]
            """);

        using World w = Open(paradigm: false);

        Exit(w, Client(0), Direction.W, new RoomKey(1, 1), assumed: true);
        Exit(w, Client(2), Direction.S, Client(0), assumed: true);
        Exit(w, Client(0), Direction.N, Client(2), assumed: false);
        Assert.Null(w.Graph.GetRoom(Client(1)));
        Assert.Null(w.Graph.GetRoom(Client(3)));
        Assert.Equal(2, FileRows().Count);
        Assert.True(w.Logged("2 exit(s) of rooms discovered in 'w' taken to lead back the way they were walked into, until walked."));
    }

    private static void Exit(World w, RoomKey from, Direction dir, RoomKey to, bool assumed)
    {
        RoomExit exit = w.Graph.GetRoom(from)!.Exits[dir];
        Assert.Equal(to, exit.Target);
        Assert.Equal(assumed, exit.Assumed);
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
        // Walked into going north: its south is taken to lead back to the garden.
        Exit(w, north, Direction.S, Client(0), assumed: true);
        Assert.True(w.Logged("unvisited room 500/2 (N of 500/1) is now known: 500/2 'Rose Bower'"));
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
        Exit(w, garden, Direction.W, new RoomKey(1, 1), assumed: true);
        Assert.Null(FileRow(garden)["Numbered"]);
        Assert.Contains(w.Notices, n => n.Contains("NEW ROOM DISCOVERED: Hidden Garden (1/7)"));
        Assert.Empty(w.Asked);
    }

    [Fact]
    public void AClientNumberedRoom_TakesTheGamesNumber_OnceTheGameCanBeAsked()
    {
        using (World w = Open(paradigm: false)) WalkIntoTheGarden(w, Direction.N, Direction.W);

        using World later = Open(paradigm: true);
        later.Tracker.SetLocated(Client(0));
        later.Show("Hidden Garden", Direction.N, Direction.W);
        Assert.Contains("rm", later.Sent);
        later.Feed.Line("Location:      1,9");

        RoomKey garden = new(1, 9);
        Assert.Equal(garden, later.Tracker.State.CurrentRoom?.Key);
        Assert.Null(later.Graph.GetRoom(Client(0)));
        Assert.Equal("Hidden Garden", later.Graph.GetRoom(garden)!.Name);
        Assert.Equal(garden, later.Graph.GetRoom(new RoomKey(1, 1))!.Exits[Direction.E].Target);
        Assert.Equal("1/9 n", (string?)FileRow(Client(1))["EnteredBy"]);
        Exit(later, garden, Direction.W, new RoomKey(1, 1), assumed: true);
        Assert.True(later.Logged("room 500/1, numbered by the client, is the game's 1/9."));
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
    public void ARoomTheGameNamesThatDiffersFromTheData_IsPutToTheUser_ShowingBoth_AndTheirPickIsKept()
    {
        using (World w = Open(paradigm: true))
        {
            w.Show("Old North Road", Direction.N, Direction.S);
            w.Feed.Line("Location:      1,2");

            string asked = Assert.Single(w.Asked);
            Assert.False(File.Exists(Path.Combine(_root, "w", "discovered_rooms.json")));
            Assert.Equal("North Road", w.Graph.GetRoom(new RoomKey(1, 2))!.Name);
            Assert.Contains("The terminal shows:  1/2 'Old North Road'", asked);
            Assert.Contains("The game data has:  1/2 'North Road'", asked);

            // The game data's picked: not asked again while the client runs.
            w.Rm!.TryRequestResync("again", force: true);
            w.Show("Old North Road", Direction.N, Direction.S);
            w.Feed.Line("Location:      1,2");
            Assert.Single(w.Asked);
            Assert.True(w.Logged("1/2: the user chose the game data's 'North Road' over what the game shows"));
        }

        // Another run asks again; what the game shows picked is kept as a corrected room.
        using World again = Open(paradigm: true);
        again.Update = true;
        again.Show("Old North Road", Direction.N, Direction.S);
        again.Feed.Line("Location:      1,2");

        Assert.Single(again.Asked);
        Room road = again.Graph.GetRoom(new RoomKey(1, 2))!;
        Assert.Equal("Old North Road", road.Name);
        Assert.Equal(new RoomKey(1, 1), road.Exits[Direction.S].Target);
        Assert.True(again.Graph.IsUnvisited(road.Exits[Direction.N].Target));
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
        Assert.Equal((2, 0), DiscoveredRecordStore.Merge(Path.Combine(_root, "w"), other, (_, _) => true));
        Assert.Equal((0, 2), DiscoveredRecordStore.Merge(Path.Combine(_root, "w"), other, (_, _) => true));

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

        // The garden goes (the import has it, with the west exit assumed); the north
        // placeholder, which the import lacks, now hangs off the real room.
        JsonObject north = Assert.Single(after.Store.Rows(DiscoveredRecordStore.RoomsTable));
        Assert.Equal(DiscoveredRecordStore.UnvisitedRoom, (string?)north["Discovered"]);
        Assert.Contains("1/4 n", (string?)north["EnteredBy"]);
        Assert.True(after.Graph.IsUnvisited(after.Graph.GetRoom(new RoomKey(1, 4))!.Exits[Direction.N].Target));
        Assert.Null(after.Graph.GetRoom(Client(0)));
        Assert.True(after.Logged("room 500/1, numbered by the client, is 1/4 of the game data; folded into it."));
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
    public void ARoomReachedByATypedCommand_DrawnAsATeleport_IsReachedByTheCommand_WithNoLineOnTheMap()
    {
        using World w = Open(paradigm: false);
        RoomKey road = new(1, 2);
        w.Tracker.SetLocated(road);
        w.Draw = Direction.Teleport;

        w.Type("go vortex");
        w.Show("Black Wastes", Direction.N, Direction.S);

        RoomKey wastes = Client(0);
        Assert.Equal(wastes, w.Tracker.State.CurrentRoom?.Key);
        Assert.Contains("1/2 teleport go vortex", (string?)FileRow(wastes)["EnteredBy"]);
        Room from = w.Graph.GetRoom(road)!;
        RoomExit exit = from.Exits[Direction.Teleport];
        Assert.Equal((wastes, RoomExitHint.Teleport), (exit.Target, exit.Hint));
        Assert.Equal(["go vortex"], exit.TextCommands);
        Assert.Equal(0u, from.ExitMask & 1u << (int)Direction.Teleport);
        Assert.Contains(w.Notices, n => n.Contains("TELEPORT DRAWN: 'go vortex' leads from North Road to a new area"));

        // Read again from the files, the teleport is there.
        using World again = Open(paradigm: false);
        Assert.Equal(["go vortex"], again.Graph.GetRoom(road)!.Exits[Direction.Teleport].TextCommands);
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

    private JsonObject ShopRow(int number) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(_root, "w", "discovered_shops.json")))!.AsArray()
            .Select(r => r!.AsObject()).Single(r => (int?)r["Number"] == number);

    [Fact]
    public void AShopsList_InARoomWithNoShop_MakesTheRoomAShop_AndFilesWhatItSells()
    {
        using World w = Open(paradigm: false);
        RoomKey road = new(1, 2);
        w.Tracker.SetLocated(road);

        w.List(("quarterstaff", 31, "Free"), ("club", 26, "5 silver nobles"));

        int shop = w.Graph.GetRoom(road)!.Shop;
        Assert.True(shop >= DiscoveredRecordStore.FirstNumber);
        JsonObject row = ShopRow(shop);
        Assert.Equal("Room 1/2", (string?)row["Assigned To"]);
        Assert.Equal(DiscoveredRecordStore.MerchantShopType, (int?)row["ShopType"]);
        // North Road is the game data's: the shop corrects it.
        Assert.Equal(DiscoveredRecordStore.CorrectedRoom, (string?)row["Discovered"]);
        JsonObject club = w.Store.Find(DiscoveredRecordStore.ItemsTable, "club")!;
        Assert.Equal(5, (int?)club["Price"]);
        Assert.Equal(1, (int?)club["Currency"]);
        Assert.Equal(0, (int?)w.Store.Find(DiscoveredRecordStore.ItemsTable, "quarterstaff")!["Price"]);
        Assert.Equal(DiscoveredRecordStore.NumberOf(club), (int?)row["Item-1"]);
        Assert.Equal(26, (int?)row["Max-1"]);
        Assert.Equal(shop, (int?)FileRow(road)["Shop"]);
        Assert.Contains(w.Notices, n => n.Contains("NEW SHOP DISCOVERED: North Road"));

        // A later list with more stock and a new ware: the shop takes them in.
        w.List(("quarterstaff", 40, "Free"), ("club", 26, "5 silver nobles"), ("dagger", 3, "2 gold crowns"));

        row = ShopRow(shop);
        Assert.Equal(40, (int?)row["Max-0"]);
        Assert.Equal(DiscoveredRecordStore.NumberOf(w.Store.Find(DiscoveredRecordStore.ItemsTable, "dagger")!), (int?)row["Item-2"]);
        Assert.Contains(w.Notices, n => n.Contains("NOW SELLS: dagger"));

        // Read again from the files, the room is still the shop's.
        using World again = Open(paradigm: false);
        Assert.Equal(shop, again.Graph.GetRoom(road)!.Shop);
    }

    [Fact]
    public void ANameListedAtTheFullWidth_ThatNoItemStartsAs_IsNotFiled()
    {
        using World w = Open(paradigm: false);
        w.Tracker.SetLocated(new RoomKey(1, 2));

        w.List(("scroll of resist lightning ar", 2, "40 gold crowns"));

        Assert.Empty(w.Store.Rows(DiscoveredRecordStore.ItemsTable));
        Assert.Empty(w.Store.Rows(DiscoveredRecordStore.ShopsTable));
    }

    [Fact]
    public void ARoomMarkedAsATrainer_IsATrainerOfItsLevels_UntilTheMarkIsTakenOff()
    {
        using World w = Open(paradigm: false);
        // A room of the game data isn't marked.
        Assert.False(w.Shops.MarkTrainer(new RoomKey(1, 1), 1, 10).Done);
        Assert.Empty(w.Store.Rows(DiscoveredRecordStore.ShopsTable));
        WalkIntoTheGarden(w);
        RoomKey square = Client(0);

        (bool done, _) = w.Shops.MarkTrainer(square, 1, 10);

        Assert.True(done);
        TrainerShop trainer = Assert.Single(TrainerCatalog.Enumerate(w.Cache));
        Assert.Equal((square.Map, square.Room, 1, 10), (trainer.Map, trainer.Room, trainer.MinLevel, trainer.MaxLevel));
        Assert.Equal(trainer.Number, w.Graph.GetRoom(square)!.Shop);
        Assert.Equal((1, 10), w.Shops.TrainerLevels(square));

        w.Shops.MarkTrainer(square, 5, 15);
        Assert.Equal(15, Assert.Single(TrainerCatalog.Enumerate(w.Cache)).MaxLevel);

        Assert.True(w.Shops.UnmarkTrainer(square).Done);
        Assert.Empty(TrainerCatalog.Enumerate(w.Cache));
        Assert.Equal(0, w.Graph.GetRoom(square)!.Shop);
        Assert.Empty(w.Store.Rows(DiscoveredRecordStore.ShopsTable));
    }

    [Fact]
    public void AnImportThatGivesAShopsRoomAShop_TakesADiscoveredShopsPlace_ButNotACorrections()
    {
        using (World w = Open(paradigm: true))
        {
            // A shop in North Road, of the game data, corrects it; one in the garden, a room
            // discovered in play (the game numbers it 1/7), is discovered with it.
            w.Tracker.SetLocated(new RoomKey(1, 2));
            w.List(("club", 26, "5 silver nobles"));
            WalkIntoTheGarden(w);
            w.Feed.Line("Location:      1,7");
            w.List(("rope", 3, "1 gold crowns"));
        }
        Assert.Equal(2, JsonNode.Parse(File.ReadAllText(Path.Combine(_root, "w", "discovered_shops.json")))!.AsArray().Count);

        JsonArray rooms = JsonNode.Parse(Rooms)!.AsArray();
        rooms.Single(r => (int?)r!["Room Number"] == 2)!["Shop"] = 7;
        rooms.Add(JsonNode.Parse("""
            { "Map Number": 1, "Room Number": 7, "Name": "Hidden Garden", "Light": 0, "Shop": 8, "Lair": "", "Delay": 0,
              "N": "0", "S": "0", "E": "0", "W": "1/1", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" }
            """));
        File.WriteAllText(Path.Combine(_root, "w", "Rooms.json"), rooms.ToJsonString());
        using World after = Open(paradigm: true);

        JsonObject kept = Assert.Single(after.Store.Rows(DiscoveredRecordStore.ShopsTable));
        Assert.Equal("Room 1/2", (string?)kept["Assigned To"]);
        Assert.Equal(DiscoveredRecordStore.NumberOf(kept), after.Graph.GetRoom(new RoomKey(1, 2))!.Shop);
        Assert.Equal(8, after.Graph.GetRoom(new RoomKey(1, 7))!.Shop);
        Assert.True(after.Logged("imports a shop for the rooms of 1 discovered shop(s)"));
    }

    [Fact]
    public void AShopCarriedToAnotherSet_GoesWithItsRoom_OnceAndRenumberedWhereItsNumberIsTaken()
    {
        int shop;
        using (World w = Open(paradigm: false))
        {
            w.Tracker.SetLocated(new RoomKey(1, 2));
            w.List(("club", 26, "5 silver nobles"));
            shop = w.Graph.GetRoom(new RoomKey(1, 2))!.Shop;
        }
        string other = Path.Combine(_root, "other");
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(other, "Shops.json"), $$"""[{"Number":{{shop}},"Name":"Some Shop"}]""");

        // The club, the room and its shop.
        Assert.Equal((3, 0), DiscoveredRecordStore.Merge(Path.Combine(_root, "w"), other, (_, _) => true));
        Assert.Equal((0, 3), DiscoveredRecordStore.Merge(Path.Combine(_root, "w"), other, (_, _) => true));

        JsonObject carried = JsonNode.Parse(File.ReadAllText(Path.Combine(other, "discovered_shops.json")))!.AsArray().Single()!.AsObject();
        int renumbered = (int)carried["Number"]!;
        Assert.NotEqual(shop, renumbered);
        JsonObject room = JsonNode.Parse(File.ReadAllText(Path.Combine(other, "discovered_rooms.json")))!.AsArray().Single()!.AsObject();
        Assert.Equal(renumbered, (int?)room["Shop"]);
    }

    [Fact]
    public void ARowOfRoomsThatLookAlike_IsWalkedRoomByRoom_AndAStepTheGameDidntAnswerDrawsNoExit()
    {
        using World w = Open(paradigm: false);
        w.Tracker.SetLocated(new RoomKey(1, 1));
        w.Walk(Direction.E);
        w.Echo("e");
        w.Show("Docks", Direction.W, Direction.E);
        RoomKey first = w.Tracker.State.CurrentRoom!.Key;

        // East again, into a room that looks just like it: the game echoed the move,
        // so it is the next room, not the first shown again.
        w.Walk(Direction.E);
        w.Echo("e");
        w.Show("Docks", Direction.W, Direction.E);
        RoomKey second = w.Tracker.State.CurrentRoom!.Key;
        Assert.NotEqual(first, second);
        Assert.Equal(RoomConfidence.Confirmed, w.Tracker.State.Confidence);
        Assert.Equal(second, w.Graph.GetRoom(first)!.Exits[Direction.E].Target);

        // Back west: of the two, it can only be the first.
        w.Walk(Direction.W);
        w.Echo("w");
        w.Show("Docks", Direction.W, Direction.E);
        Assert.Equal(first, w.Tracker.State.CurrentRoom!.Key);
        Assert.Equal(first, w.Graph.GetRoom(second)!.Exits[Direction.W].Target);

        // East to the second, then a step east the game never echoes, and the display
        // that comes answers another command: we are found in North Road, but the
        // east exit isn't drawn to it.
        w.Walk(Direction.E);
        w.Echo("e");
        w.Show("Docks", Direction.W, Direction.E);
        Assert.Equal(second, w.Tracker.State.CurrentRoom!.Key);
        RoomKey ahead = w.Graph.GetRoom(second)!.Exits[Direction.E].Target;
        Assert.True(w.Graph.IsUnvisited(ahead));
        w.Walk(Direction.E);
        w.Echo("w");
        w.Show("North Road", Direction.S);

        Assert.Equal(new RoomKey(1, 2), w.Tracker.State.CurrentRoom!.Key);
        Assert.Equal(ahead, w.Graph.GetRoom(second)!.Exits[Direction.E].Target);
        Assert.True(w.Graph.IsUnvisited(ahead));
    }

    [Fact]
    public void AStepIntoAnUnvisitedRoom_ShowingFewerExitsThanALookAlike_IsANewRoom_NotTheLookAlike()
    {
        // Report stock-20261220-134052: west of a crossroads of docks, a docks with
        // south, east and west; west of that, one with only south and east, which was
        // taken for the second crossroads (its exits cover the ones shown).
        using World w = Open(paradigm: false);
        w.Tracker.SetLocated(new RoomKey(1, 1));
        RoomKey crossroads = Walked(w, Direction.E, Direction.N, Direction.S, Direction.E, Direction.W);
        RoomKey other = Walked(w, Direction.E, Direction.N, Direction.S, Direction.E, Direction.W);
        Assert.Equal(crossroads, Walked(w, Direction.W, Direction.N, Direction.S, Direction.E, Direction.W));
        RoomKey west = Walked(w, Direction.W, Direction.S, Direction.E, Direction.W);
        Assert.NotEqual(crossroads, west);

        RoomKey end = Walked(w, Direction.W, Direction.S, Direction.E);

        Assert.NotEqual(other, end);
        Assert.NotEqual(west, end);
        Assert.Equal(RoomConfidence.Confirmed, w.Tracker.State.Confidence);
        Exit(w, west, Direction.W, end, assumed: false);
        Exit(w, end, Direction.E, west, assumed: true);
        Assert.Equal(crossroads, w.Graph.GetRoom(other)!.Exits[Direction.W].Target);
    }

    [Fact]
    public void AStepIntoAnUnvisitedRoom_IsNotALookAlikeWhoseWalkedWayBackLeadsElsewhere()
    {
        // Report stock-20261220-135000: south of a docks, a River Street just like the
        // one south of the docks beside it, whose north was walked to that other docks.
        using World w = Open(paradigm: false);
        w.Tracker.SetLocated(new RoomKey(1, 1));
        RoomKey docks = Walked(w, Direction.E, Direction.S, Direction.E, Direction.W);
        RoomKey street = Went(w, Direction.S, "River Street", Direction.N, Direction.E, Direction.W);
        Assert.Equal(docks, Walked(w, Direction.N, Direction.S, Direction.E, Direction.W));
        Exit(w, street, Direction.N, docks, assumed: false);
        RoomKey next = Walked(w, Direction.E, Direction.S, Direction.E, Direction.W);

        RoomKey south = Went(w, Direction.S, "River Street", Direction.N, Direction.E, Direction.W);

        Assert.NotEqual(street, south);
        Assert.Equal(RoomConfidence.Confirmed, w.Tracker.State.Confidence);
        Exit(w, next, Direction.S, south, assumed: false);
        Exit(w, south, Direction.N, next, assumed: true);
    }

    [Fact]
    public void AStepIntoAnUnvisitedRoom_ThatFitsMoreThanOneKnownRoom_IsANewRoomThatWay()
    {
        // A step that way moved us there (user, 2026-12-20): two River Streets, neither
        // ruled out, the one the step returns to, nor placed where it leads, leave a new
        // room, not a map unsure where we are.
        using World w = Open(paradigm: false);
        w.Tracker.SetLocated(new RoomKey(1, 1));
        RoomKey docks = Walked(w, Direction.E, Direction.S, Direction.E, Direction.W);
        RoomKey first = Went(w, Direction.S, "River Street", Direction.N, Direction.E, Direction.W);
        RoomKey second = Went(w, Direction.W, "River Street", Direction.N, Direction.E, Direction.W);
        Assert.NotEqual(first, second);
        // Back at the docks (found there again), with neither street's north walked.
        w.Tracker.SetLocated(docks);
        RoomKey east = Walked(w, Direction.E, Direction.S, Direction.E, Direction.W);
        Assert.NotEqual(docks, east);

        RoomKey south = Went(w, Direction.S, "River Street", Direction.N, Direction.E, Direction.W);

        Assert.NotEqual(first, south);
        Assert.NotEqual(second, south);
        Assert.Equal(RoomConfidence.Confirmed, w.Tracker.State.Confidence);
        Exit(w, east, Direction.S, south, assumed: false);
        Exit(w, south, Direction.N, east, assumed: true);
    }

    [Fact]
    public void AStepIntoAnUnvisitedRoom_IsNotALookAlikeTheMapPlacesElsewhere()
    {
        // Report stock-20261220-164840: a row of docks, a River Street south of the
        // second, another south of the fourth. West of the second street is the cell
        // south of the third docks, not the first street two cells over, though only
        // that street shows the same exits.
        using World w = Open(paradigm: false);
        w.Tracker.SetLocated(new RoomKey(1, 1));
        Walked(w, Direction.E, Direction.E, Direction.W);
        RoomKey second = Walked(w, Direction.E, Direction.S, Direction.E, Direction.W);
        RoomKey first = Went(w, Direction.S, "River Street", Direction.N, Direction.E, Direction.W);
        Assert.Equal(second, Walked(w, Direction.N, Direction.S, Direction.E, Direction.W));
        Walked(w, Direction.E, Direction.S, Direction.E, Direction.W);
        Walked(w, Direction.E, Direction.S, Direction.E, Direction.W);
        RoomKey street = Went(w, Direction.S, "River Street", Direction.N, Direction.S, Direction.E, Direction.W);

        RoomKey west = Went(w, Direction.W, "River Street", Direction.N, Direction.E, Direction.W);

        Assert.NotEqual(first, west);
        Assert.NotEqual(street, west);
        Assert.Equal(RoomConfidence.Confirmed, w.Tracker.State.Confidence);
        Exit(w, street, Direction.W, west, assumed: false);
    }

    [Fact]
    public void AStepByAnExitNotWalkedYet_IntoTheRoomTheMapPlacesThere_ClosesTheLoop()
    {
        // Around a block: the fourth step's exit hasn't been walked, but the room it
        // shows is the one the map draws that way, so it is that room, not a copy.
        using World w = Open(paradigm: false);
        w.Tracker.SetLocated(new RoomKey(1, 1));
        RoomKey square = Went(w, Direction.E, "Square", Direction.N, Direction.E, Direction.W);
        Went(w, Direction.N, "Lane", Direction.S, Direction.E);
        Went(w, Direction.E, "Lane", Direction.W, Direction.S);
        RoomKey corner = Went(w, Direction.S, "Lane", Direction.N, Direction.W);

        Assert.Equal(square, Went(w, Direction.W, "Square", Direction.N, Direction.E, Direction.W));
        Assert.Equal(RoomConfidence.Confirmed, w.Tracker.State.Confidence);
        Exit(w, corner, Direction.W, square, assumed: false);
    }

    [Fact]
    public void ARoomFound_FacingAKnownRoomAcrossOneUnvisitedCell_IsLinkedToIt_UntilWalked()
    {
        // The user's case (2026-12-20): a room north of a ? and one west of it. Walked
        // east into it, its north and the room north's south are taken to lead to each
        // other, drawn not walked yet; a walk north settles that way only.
        using World w = Open(paradigm: false);
        w.Tracker.SetLocated(new RoomKey(1, 1));
        RoomKey west = Went(w, Direction.E, "Lane", Direction.N, Direction.E, Direction.W);
        Went(w, Direction.N, "Corner", Direction.S, Direction.E);
        RoomKey north = Went(w, Direction.E, "Yard", Direction.W, Direction.S);
        RoomKey northsUnvisited = w.Graph.GetRoom(north)!.Exits[Direction.S].Target;
        Assert.True(w.Graph.IsUnvisited(northsUnvisited));
        Went(w, Direction.W, "Corner", Direction.S, Direction.E);
        Assert.Equal(west, Went(w, Direction.S, "Lane", Direction.N, Direction.E, Direction.W));

        RoomKey court = Went(w, Direction.E, "Court", Direction.N, Direction.W);

        Exit(w, court, Direction.N, north, assumed: true);
        Exit(w, north, Direction.S, court, assumed: true);
        Assert.Null(w.Graph.GetRoom(northsUnvisited));
        Assert.StartsWith("not walked yet", RoomTooltipBuilder.FormatExitHint(w.Graph.GetRoom(north)!.Exits[Direction.S], null));

        Assert.Equal(north, Went(w, Direction.N, "Yard", Direction.W, Direction.S));
        Assert.Equal(RoomConfidence.Confirmed, w.Tracker.State.Confidence);
        Exit(w, court, Direction.N, north, assumed: false);
        Exit(w, north, Direction.S, court, assumed: true);
    }

    [Fact]
    public void AnUnvisitedRoom_IsDrawnFromTheRoomLeadingIntoIt()
    {
        // Opened from the Rooms table, a ? was drawn alone: it has no exits of its own,
        // so the map is laid out from the room whose exit leads into it.
        using World w = Open(paradigm: false);
        w.Tracker.SetLocated(new RoomKey(1, 1));
        RoomKey lane = Went(w, Direction.E, "Lane", Direction.N, Direction.W);
        RoomKey ahead = w.Graph.GetRoom(lane)!.Exits[Direction.N].Target;
        Assert.True(w.Graph.IsUnvisited(ahead));

        Assert.Equal(lane, w.Graph.RoomLeadingInto(ahead));
    }

    private static RoomKey Walked(World w, Direction dir, params Direction[] exits) => Went(w, dir, "Docks", exits);

    private static RoomKey Went(World w, Direction dir, string name, params Direction[] exits)
    {
        w.Walk(dir);
        w.Echo(dir.ToToken());
        w.Show(name, exits);
        return w.Tracker.State.CurrentRoom!.Key;
    }

    // Steps the row of Docks: each move echoed, then its room shown.
    private static RoomKey Step(World w, Direction dir)
    {
        w.Walk(dir);
        w.Echo(dir.ToToken());
        w.Show("Docks", Direction.W, Direction.E);
        return w.Tracker.State.CurrentRoom!.Key;
    }

    [Fact]
    public void AForgottenRoom_TakesTheRoomsOnlyItJoinedToTheMap_AndIsFoundAgainWhenWalked()
    {
        RoomKey first, second, third;
        using (World w = Open(paradigm: false))
        {
            w.Tracker.SetLocated(new RoomKey(1, 1));
            first = Step(w, Direction.E);
            second = Step(w, Direction.E);
            third = Step(w, Direction.E);
            Step(w, Direction.W);
            Assert.Equal(first, Step(w, Direction.W));

            // The game data's rooms, and the room we stand in, aren't forgotten.
            Assert.False(w.Discoverer.IsForgettable(new RoomKey(1, 1)));
            Assert.NotNull(w.Discoverer.PlanForget(new RoomKey(1, 1)).Refused);
            Assert.NotNull(w.Discoverer.PlanForget(first).Refused);

            // The second Docks joins the third to the map: forgetting it cuts the third
            // off, and its exit east not walked yet with it.
            (IReadOnlyList<RoomKey> orphans, string? refused) = w.Discoverer.PlanForget(second);
            Assert.Null(refused);
            RoomKey thirdsEast = w.Graph.GetRoom(third)!.Exits[Direction.E].Target;
            Assert.Equal(new HashSet<RoomKey> { third, thirdsEast }, orphans.ToHashSet());

            Assert.Equal(3, w.Discoverer.ForgetRoom(second));

            Assert.Null(w.Graph.GetRoom(second));
            Assert.Null(w.Graph.GetRoom(third));
            Assert.True(w.Graph.IsUnvisited(w.Graph.GetRoom(first)!.Exits[Direction.E].Target));
            Assert.Contains(w.Notices, n => n.Contains("ROOM FORGOTTEN: Docks, and 2 room(s) only it led to"));
        }

        // Read again from the files, it stays forgotten; walked again, it is found.
        using World again = Open(paradigm: false);
        Assert.Null(again.Graph.GetRoom(second));
        Assert.True(again.Graph.IsUnvisited(again.Graph.GetRoom(first)!.Exits[Direction.E].Target));
        again.Tracker.SetLocated(first);
        RoomKey found = Step(again, Direction.E);
        Assert.NotEqual(first, found);
        Assert.Equal(found, again.Graph.GetRoom(first)!.Exits[Direction.E].Target);
        Assert.False(again.Graph.IsUnvisited(found));
    }

    [Fact]
    public void AClientNumberedRoom_WhoseNumberAnImportComesToUse_TakesAFreeOne()
    {
        using (World w = Open(paradigm: false)) WalkIntoTheGarden(w);
        Assert.Equal(new RoomKey(DiscoveredRecordStore.ClientRoomMap, 1), Client(0));

        JsonArray rooms = JsonNode.Parse(Rooms)!.AsArray();
        rooms.Add(JsonNode.Parse("""
            { "Map Number": 500, "Room Number": 1, "Name": "Far Shore", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0,
              "N": "0", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" }
            """));
        File.WriteAllText(Path.Combine(_root, "w", "Rooms.json"), rooms.ToJsonString());
        using World after = Open(paradigm: false);

        Assert.Equal("Far Shore", after.Graph.GetRoom(Client(0))!.Name);
        JsonObject garden = after.Store.Rows(DiscoveredRecordStore.RoomsTable)
            .Single(r => DiscoveredRecordStore.NameOf(r) == "Hidden Garden");
        Assert.True(DiscoveredRecordStore.TryRoomKeyOf(garden, out RoomKey moved));
        Assert.NotEqual(Client(0), moved);
        Assert.Equal("Hidden Garden", after.Graph.GetRoom(moved)!.Name);
        Assert.True(after.Logged($"room 500/1, numbered by the client, is {moved} now"));
    }

    // ----- Corrections made and undone by hand ---------------------------

    [Fact]
    public void ARoomCorrectedByHand_IsUsedAtOnce_AndUndoingItPutsTheGameDatasRoomBack()
    {
        using World w = Open(paradigm: false);
        RoomKey road = new(1, 2);
        Assert.Equal("North Road", DiscoveredRecordStore.NameOf(w.Discoverer.CorrectionOf(road)!));
        Assert.Null(w.Discoverer.CorrectionOf(new RoomKey(9, 9)));

        Assert.True(w.Discoverer.SaveCorrection(road,
            new Dictionary<string, JsonNode?> { ["Name"] = "Old North Road", ["E"] = "1/1" }));

        Room corrected = w.Graph.GetRoom(road)!;
        Assert.Equal("Old North Road", corrected.Name);
        Assert.Equal(new RoomKey(1, 1), corrected.Exits[Direction.E].Target);
        JsonObject row = FileRow(road);
        Assert.Equal(DiscoveredRecordStore.CorrectedRoom, (string?)row["Discovered"]);
        Assert.Equal(["Name", "E"], RoomDiscoverer.DiffersFrom(row, w.Store.ImportedRoomRow(road)));

        Assert.True(w.Discoverer.UndoRoomCorrection(road));

        Assert.Equal("North Road", w.Graph.GetRoom(road)!.Name);
        Assert.False(w.Graph.GetRoom(road)!.Exits.ContainsKey(Direction.E));
        Assert.Null(w.Store.FindRoom(road));
    }

    [Fact]
    public async Task TheBrowsersRoomsTab_ListsACorrectedRoomOnce_AsTheClientReadsIt()
    {
        using World w = Open(paradigm: false);
        w.Discoverer.SaveCorrection(new RoomKey(1, 2), new Dictionary<string, JsonNode?> { ["Name"] = "Old North Road" });
        using RoomsSectionViewModel rooms = new(w.Cache);

        await rooms.LoadAsync();

        GameDataRow road = Assert.Single(rooms.AllRows, r => r.Get("Map Number") == "1" && r.Get("Room Number") == "2");
        Assert.Equal("Old North Road", road.Get("Name"));
        Assert.Equal(DiscoveredRecordStore.CorrectedRoom, road.Get("Discovered"));
        Assert.Equal(3, rooms.AllRows.Count);
    }

    [Fact]
    public async Task ATrainerMarkedByTheUser_HasAnUnknownFee()
    {
        using World w = Open(paradigm: false);
        WalkIntoTheGarden(w);
        Assert.True(w.Shops.MarkTrainer(Client(0), 1, 10).Done);
        int shop = w.Graph.GetRoom(Client(0))!.Shop;

        Assert.True(ShopInventoryReader.Read(w.Cache, shop)!.FeeUnknown);
        using ShopsSectionViewModel shops = new(w.Cache);
        await shops.LoadAsync();
        Assert.Equal("unknown", Assert.Single(shops.AllRows, r => r.Get("Number") == shop.ToString()).Get("Markup%"));
    }

    [Fact]
    public void ACorrectionChangedBackToTheGameData_IsNoLongerKept()
    {
        using World w = Open(paradigm: false);
        RoomKey road = new(1, 2);
        w.Discoverer.SaveCorrection(road, new Dictionary<string, JsonNode?> { ["Name"] = "Old North Road" });

        w.Discoverer.SaveCorrection(road, new Dictionary<string, JsonNode?> { ["Name"] = "North Road" });

        Assert.Null(w.Store.FindRoom(road));
        Assert.Equal("North Road", w.Graph.GetRoom(road)!.Name);
    }

    [Fact]
    public void UndoingAShopFoundInARoomOfTheGameData_LeavesTheRoomAsTheDataHasIt()
    {
        using World w = Open(paradigm: false);
        RoomKey road = new(1, 2);
        w.Tracker.SetLocated(road);
        w.List(("quarterstaff", 31, "Free"));
        int shop = w.Graph.GetRoom(road)!.Shop;

        Assert.True(w.Discoverer.UndoShopCorrection(shop));

        Assert.Empty(w.Store.Rows(DiscoveredRecordStore.ShopsTable));
        Assert.Null(w.Store.FindRoom(road));
        Assert.Equal(0, w.Graph.GetRoom(road)!.Shop);
    }

    [Fact]
    public void UndoingARoomUpdatedToWhatTheGameShows_TakesItsShopAndTheUnwalkedRoomsOnlyItLedTo()
    {
        using World w = Open(paradigm: true);
        w.Update = true;
        RoomKey road = new(1, 2);
        w.Show("Old North Road", Direction.N, Direction.S);
        w.Feed.Line("Location:      1,2");
        RoomKey ahead = w.Graph.GetRoom(road)!.Exits[Direction.N].Target;
        Assert.True(w.Graph.IsUnvisited(ahead));
        w.Tracker.SetLocated(road);
        w.List(("quarterstaff", 31, "Free"));
        Assert.Single(w.Store.Rows(DiscoveredRecordStore.ShopsTable));

        Assert.True(w.Discoverer.UndoRoomCorrection(road));

        Room room = w.Graph.GetRoom(road)!;
        Assert.Equal("North Road", room.Name);
        Assert.Equal(0, room.Shop);
        Assert.Empty(w.Store.Rows(DiscoveredRecordStore.ShopsTable));
        Assert.Empty(w.Store.Rows(DiscoveredRecordStore.RoomsTable));
        Assert.Null(w.Graph.GetRoom(ahead));
    }
}
