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
// game can't be asked; the exits walked are linked both ways they were walked, and
// survive the set being read again. A number the game gives for a room the data has
// is checked against the display: one that fits was never missing, one that
// differs is put to the user to update or ignore, and asked again when it differs
// again.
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
        public bool Update { get; set; }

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
        DiscoveredRecordStore store = new(setDirFor: set => Path.Combine(_root, set));
        RoomGraphManager graph = new(cache);
        cache.ActiveSetChanged += store.OnActiveSetChanged;
        store.Changed += cache.DiscoveredRecordsChanged;
        cache.ActiveSetChanged += graph.OnActiveSetChanged;
        cache.SwitchSet("w");

        MessageRouter router = new();
        DefaultPatterns.Seed(router);
        RoomTracker tracker = new(graph);
        ServerFeed feed = new(router);
        World world = new() { Cache = cache, Store = store, Graph = graph, Tracker = tracker, Feed = feed };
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
            notice: world.Notices.Add);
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

    [Fact]
    public void WithNoWayToAskTheGame_ARoomWalkedIntoIsNumberedInItsMap_AndLinkedBothWaysItWasWalked()
    {
        using World w = Open(paradigm: false);
        w.Tracker.SetLocated(new RoomKey(1, 1));

        w.Walk(Direction.E);
        w.Show("Hidden Garden", Direction.W);

        RoomKey garden = new(1, DiscoveredRecordStore.FirstNumber);
        Assert.Equal(garden, w.Tracker.State.CurrentRoom?.Key);
        Assert.Equal(garden, w.Graph.GetRoom(new RoomKey(1, 1))!.Exits[Direction.E].Target);
        Assert.Contains(w.Notices, n => n.Contains("NEW ROOM DISCOVERED: Hidden Garden"));
        JsonObject row = Assert.Single(FileRows())!.AsObject();
        Assert.Equal("1/1 e", (string?)row["EnteredBy"]);
        Assert.Equal($"1/{DiscoveredRecordStore.UnknownRoom}", (string?)row["W"]);

        w.Walk(Direction.W);
        w.Show("Town Square", Direction.N, Direction.E, Direction.D);

        Assert.Equal(new RoomKey(1, 1), w.Tracker.State.CurrentRoom?.Key);
        Assert.Equal("1/1", (string?)FileRows()[0]!["W"]);

        // Read again from the files, the walked exits are there both ways.
        using World again = Open(paradigm: false);
        Assert.Equal(garden, again.Graph.GetRoom(new RoomKey(1, 1))!.Exits[Direction.E].Target);
        Assert.Equal(new RoomKey(1, 1), again.Graph.GetRoom(garden)!.Exits[Direction.W].Target);
        Assert.Equal("Hidden Garden", again.Graph.GetRoom(garden)!.Name);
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
        w.Tracker.SetLocated(new RoomKey(1, 1));

        w.Walk(Direction.E);
        w.Show("Hidden Garden", Direction.W);
        Assert.Contains("rm", w.Sent);

        w.Feed.Line("Location:      1,7");

        RoomKey garden = new(1, 7);
        Assert.Equal(garden, w.Tracker.State.CurrentRoom?.Key);
        Assert.Equal("Hidden Garden", w.Graph.GetRoom(garden)!.Name);
        Assert.Equal(garden, w.Graph.GetRoom(new RoomKey(1, 1))!.Exits[Direction.E].Target);
        Assert.Contains(w.Notices, n => n.Contains("NEW ROOM DISCOVERED: Hidden Garden (1/7)"));
        Assert.Empty(w.Asked);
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
        JsonObject row = Assert.Single(FileRows())!.AsObject();
        Assert.Equal(DiscoveredRecordStore.CorrectedRoom, (string?)row["Discovered"]);
        Assert.Equal($"1/{DiscoveredRecordStore.UnknownRoom}", (string?)row["N"]);
        Assert.Equal("1/1", (string?)row["S"]);
    }

    [Fact]
    public void AnImportThatNowHoldsARoom_DropsTheDiscoveredOne_AndMergeSkipsWhatTheDestinationHas()
    {
        using (World w = Open(paradigm: false))
        {
            w.Tracker.SetLocated(new RoomKey(1, 1));
            w.Walk(Direction.E);
            w.Show("Hidden Garden", Direction.W);
        }
        string other = Path.Combine(_root, "other");
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(other, "Rooms.json"), Rooms);
        (int added, int skipped) = DiscoveredRecordStore.Merge(Path.Combine(_root, "w"), other);
        Assert.Equal((1, 0), (added, skipped));
        Assert.Equal((0, 1), DiscoveredRecordStore.Merge(Path.Combine(_root, "w"), other));

        // The import now has the garden under the number the client gave it.
        string imported = Rooms.TrimEnd().TrimEnd(']') + $$"""
            , { "Map Number": 1, "Room Number": {{DiscoveredRecordStore.FirstNumber}}, "Name": "Hidden Garden",
                "N": "0", "S": "0", "E": "0", "W": "1/1", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" } ]
            """;
        File.WriteAllText(Path.Combine(_root, "w", "Rooms.json"), imported);
        using World after = Open(paradigm: false);
        Assert.Empty(after.Store.Rows(DiscoveredRecordStore.RoomsTable));
    }
}
