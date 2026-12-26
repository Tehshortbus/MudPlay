using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MudPlay.Game.Map;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using Xunit;

namespace MudPlay.Tests;

// Gryphon roost flights: read off the keepers' greets into the boat index, gated on the
// roost mark the character holds, and flown by the walker with one ask. The fixture is two
// roosts shaped like the real ones: Roost A's keeper flies to Roost B for a mark and a
// fare; B's keeper flies back to A with no mark (the way back to the free roost). B is also
// a long walk from Home, so a flight that can't be taken leaves a way on foot.
public sealed class RoostFlightTests : IDisposable
{
    private readonly string _root;

    public RoostFlightTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "mudplay-roost-flight-tests-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* best-effort */ }
    }

    private static readonly RoomKey Home = new(1, 1);
    private static readonly RoomKey RoostA = new(1, 2);
    private static readonly RoomKey RoostB = new(1, 10);
    private static readonly RoomKey TownB = new(1, 11);
    private static readonly RoomKey OffNetwork = new(1, 30);
    private const int MarkB = 249;

    private static string Room(int number, string name, int npc = 0, string n = "0", string s = "0",
        string e = "0", string w = "0") =>
        $$"""
          { "Map Number": 1, "Room Number": {{number}}, "Name": "{{name}}", "CMD": 0,
            "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": {{npc}},
            "N": "{{n}}", "S": "{{s}}", "E": "{{e}}", "W": "{{w}}",
            "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" }
        """;

    // Home ─N─ Roost A (keeper 500).  Home ─E─ 1/20 … 1/27 ─E─ Roost B (keeper 501) ─N─
    // Town B (a guide, 502, whose plain port is no flight).  1/30 is off the network.
    private static string Rooms()
    {
        List<string> rows = new()
        {
            Room(1, "Home", n: "1/2", e: "1/20"),
            Room(2, "Roost A", npc: 500, s: "1/1"),
            Room(10, "Roost B", npc: 501, n: "1/11", w: "1/27"),
            Room(11, "Town B", npc: 502, s: "1/10"),
            Room(30, "Lonely Crag"),
        };
        for (int i = 20; i <= 27; i++)
            rows.Add(Room(i, $"Long Road {i}", e: i == 27 ? "1/10" : $"1/{i + 1}", w: i == 20 ? "1/1" : $"1/{i - 1}"));
        return "[" + string.Join(",", rows) + "]";
    }

    private const string Monsters = """
        [
          { "Number": 500, "Name": "roost keeper", "GreetTXT": 100 },
          { "Number": 501, "Name": "Old Sigrun", "GreetTXT": 110 },
          { "Number": 502, "Name": "the guide", "GreetTXT": 150 }
        ]
        """;

    // 100: A's keeper. Three aliases for the flight to B (block 120, mark 249, 20 platinum,
    // two seconds of delays), a dragon-gated random flight (130, not a flight), and a
    // marked flight to a room no keeper stands in (140). 110: B's keeper, the way back to A
    // with a fare and no mark (112) first, the marked line to the same roost after it (111),
    // and its own roost (120). 150: the guide's plain port.
    private const string TbInfo = """
        [
          { "Number": 100, "LinkTo": 0, "Action": "fly sigrun:120\nfly to sigrun:120\nsigrun:120\nfly bryn:130\nfly crag:140\n", "Called From": "Monster #500" },
          { "Number": 120, "LinkTo": 0, "Action": "checkability 249 1 22004:price 200000 22003:text 1:delay 1:text 2:delay 1:teleport 10 1\n", "Called From": "" },
          { "Number": 130, "LinkTo": 0, "Action": "monsteralive 9:price 5000000:text 1:delay 1:random 9\n", "Called From": "" },
          { "Number": 140, "LinkTo": 0, "Action": "checkability 250 1 22004:text 1:delay 1:teleport 30 1\n", "Called From": "" },
          { "Number": 110, "LinkTo": 0, "Action": "fly home:112\nfly back:111\nfly sigrun:120\n", "Called From": "Monster #501" },
          { "Number": 111, "LinkTo": 0, "Action": "checkability 248 1 22004:text 1:delay 1:teleport 2 1\n", "Called From": "" },
          { "Number": 112, "LinkTo": 0, "Action": "price 200000 22003:text 1:delay 1:teleport 2 1\n", "Called From": "" },
          { "Number": 150, "LinkTo": 0, "Action": "port:151\n", "Called From": "Monster #502" },
          { "Number": 151, "LinkTo": 0, "Action": "text 1:teleport 1 1\n", "Called From": "" }
        ]
        """;

    private RoomGraphManager Graph()
    {
        string set = Path.Combine(_root, "alpha");
        Directory.CreateDirectory(set);
        File.WriteAllText(Path.Combine(set, "Rooms.json"), Rooms());
        File.WriteAllText(Path.Combine(set, "Monsters.json"), Monsters);
        File.WriteAllText(Path.Combine(set, "TBInfo.json"), TbInfo);
        GameDataCache cache = new(_root);
        cache.SwitchSet("alpha");
        TBInfoStore store = new(cache);
        store.OnActiveSetChanged("alpha");
        RoomGraphManager graph = new(cache, log: null, tbinfo: store);
        graph.OnActiveSetChanged("alpha");
        return graph;
    }

    [Fact]
    public void AKeepersFlights_AreIndexedWithTheSailings_OnePerRoost_AndOnlyBetweenRoosts()
    {
        RoomGraphManager graph = Graph();

        BoatPassage toB = Assert.Single(graph.BoatPassagesAt(RoostA));
        Assert.True(toB.IsFlight);
        Assert.Equal("ask roost keeper fly sigrun", toB.Keyword);
        Assert.Equal(RoostB, toB.ArrivalRoom);
        Assert.Equal("Roost B", toB.Place);
        Assert.Equal(new AbilityGate(MarkB, 1), toB.Requires);
        Assert.Equal(200_000, toB.FareCopper);
        Assert.Equal(2, toB.TripSeconds);

        // The first line for a roost names it: the fare-only way back, not the marked one.
        BoatPassage back = Assert.Single(graph.BoatPassagesAt(RoostB));
        Assert.Equal("ask Old Sigrun fly home", back.Keyword);
        Assert.Null(back.Requires);
        Assert.Equal(200_000, back.FareCopper);

        Assert.Equal(MarkB, graph.RoostMarkAt(RoostB));
        Assert.Null(graph.RoostMarkAt(RoostA));
        Assert.Equal(new[] { MarkB }, graph.RoostMarks.Order());
        Assert.DoesNotContain(graph.AllBoatPassages, p => p.ArrivalRoom == OffNetwork);
    }

    // A keeper's flights are no teleport exit of its room; a greet that sends a character on
    // with no mark anywhere in it stays one.
    [Fact]
    public void AKeepersRoom_HasNoGreetTeleport_ButAPlainPortStaysOne()
    {
        RoomGraphManager graph = Graph();

        Assert.False(graph.GetRoom(RoostA)!.Exits.ContainsKey(Direction.Teleport));
        Assert.False(graph.GetRoom(RoostB)!.Exits.ContainsKey(Direction.Teleport));
        Assert.Equal(Home, graph.GetRoom(TownB)!.Exits[Direction.Teleport].Target);
        Assert.Empty(graph.BoatPassagesAt(TownB));
    }

    private sealed class Harness
    {
        public required RoomTracker Tracker { get; init; }
        public required AutoWalkManager Walker { get; init; }
        public required RoomGraphManager Graph { get; init; }
        public required ProfileService Profile { get; init; }
        public List<byte[]> Sent { get; } = new();
        public List<WalkEvent> Events { get; } = new();
        public Action? PendingDeadline;
        public TimeSpan LastDelay;
        public IReadOnlyList<string> Lines => Sent.Select(b => Encoding.Latin1.GetString(b)).ToList();
        public int Asks => Lines.Count(l => l == "ask roost keeper fly sigrun\r");

        public sealed class Handle(Action onDispose) : IDisposable
        {
            public void Dispose() => onDispose();
        }
    }

    private Harness NewHarness(int? markHeld)
    {
        RoomGraphManager graph = Graph();
        BfsMapper bfs = new(graph);
        RoomTracker tracker = new(graph);
        ProfileService profile = TestProfiles.Loaded();
        MovementFilter filter = new(profile) { AbilityValueProvider = a => a == MarkB ? markHeld : null };
        AutoWalkManager walker = new(graph, bfs, tracker, new MovementCoordinator(), filter: filter);
        walker.SetBoatPlanner(new BoatRoutePlanner(graph, bfs));

        Harness h = new() { Tracker = tracker, Walker = walker, Graph = graph, Profile = profile };
        walker.SetWireSender(b => h.Sent.Add(b));
        walker.Event += evt => h.Events.Add(evt);
        walker.SetVoyageScheduler((delay, cb) =>
        {
            h.LastDelay = delay;
            h.PendingDeadline = cb;
            return new Harness.Handle(() =>
            {
                if (ReferenceEquals(h.PendingDeadline, cb)) h.PendingDeadline = null;
            });
        });
        tracker.SetLocated(Home);
        return h;
    }

    private static RoomObservation Obs(string name, params Direction[] exits) => new(name, new HashSet<Direction>(exits));

    [Fact]
    public void WithTheMarkHeld_TheWalkFlies_AskingOnce_AndWalksOnFromTheLanding()
    {
        Harness h = NewHarness(markHeld: 1);

        Assert.True(h.Walker.WalkTo(TownB));
        Assert.Equal("n\r", h.Lines[0]);
        h.Tracker.NoteRoomObserved(Obs("Roost A", Direction.S));

        Assert.Equal("ask roost keeper fly sigrun\r", h.Lines[^1]);
        Assert.Equal(TimeSpan.FromSeconds(2 + 6), h.LastDelay);
        Assert.True(h.Walker.IsFlying);
        Assert.Equal("Roost B", h.Walker.SailingDestinationName);

        h.Tracker.NoteRoomObserved(Obs("Roost B", Direction.N, Direction.W));
        Assert.Equal("n\r", h.Lines[^1]);
        h.Tracker.NoteRoomObserved(Obs("Town B", Direction.S));

        Assert.Equal(1, h.Asks);
        Assert.Contains(h.Events, e => e.Kind == WalkEventKind.Finished);
        Assert.DoesNotContain(h.Events, e => e.Kind == WalkEventKind.Failed);
    }

    // A mark known missing, and one never read, both keep the walk on foot: the keeper
    // would turn the character away at the roost.
    [Theory]
    [InlineData(0)]
    [InlineData(null)]
    public void WithoutTheMark_TheWalkGoesOnFoot(int? markHeld)
    {
        Harness h = NewHarness(markHeld);

        Assert.True(h.Walker.WalkTo(TownB));

        Assert.Equal("e\r", h.Lines[0]);
        Assert.Equal(0, h.Asks);
    }

    // The flight never lands (the keeper refused it): the walk closes it and plans on from
    // the roost on foot, and the keeper is never asked twice, which would pay twice.
    [Fact]
    public void AFlightThatNeverLands_IsClosed_AndTheWalkGoesOnFoot_WithNoSecondAsk()
    {
        Harness h = NewHarness(markHeld: 1);
        h.Walker.WalkTo(TownB);
        h.Tracker.NoteRoomObserved(Obs("Roost A", Direction.S));
        Assert.Equal(1, h.Asks);

        h.PendingDeadline!();

        Assert.Equal(WalkState.Walking, h.Walker.State);
        Assert.Contains((RoostA, RoostB), h.Walker.ClosedFlights);
        Assert.Equal("s\r", h.Lines[^1]);
        h.Tracker.NoteRoomObserved(Obs("Home", Direction.N, Direction.E));
        Assert.Equal("e\r", h.Lines[^1]);
        Assert.Equal(1, h.Asks);
        Assert.DoesNotContain(h.Events, e => e.Kind == WalkEventKind.Failed);
    }

    // The keeper's refusal, as the game prints it, ends the wait at once: the walk goes on
    // on foot with no deadline left armed. "Never stood on that roost" also keeps the mark
    // as missing; the fare line leaves the marks alone.
    [Theory]
    [InlineData("\"You've never stood on that roost,\" the keeper says. \"A gryphon won't fly you somewhere you haven't been.\"", 0)]
    [InlineData("\"Twenty platinum,\" the keeper says, holding out a hand. \"The birds eat better than you do.\"", null)]
    public void AKeepersRefusal_EndsTheFlightAtOnce_AndWalksOnFoot(string refusal, int? markAfter)
    {
        Harness h = NewHarness(markHeld: 1);
        MessageRouter router = new();
        DefaultPatterns.Seed(router);
        RoostMarks marks = new(h.Profile, () => h.Graph.RoostMarks, h.Graph.RoostMarkAt, _ => null);
        _ = new RoostRefusals(router, h.Walker, marks);
        ServerFeed feed = new(router);

        h.Walker.WalkTo(TownB);
        h.Tracker.NoteRoomObserved(Obs("Roost A", Direction.S));
        Assert.True(h.Walker.IsFlying);
        Action flightDeadline = h.PendingDeadline!;

        feed.Line(refusal);

        Assert.False(h.Walker.IsFlying);
        Assert.NotSame(flightDeadline, h.PendingDeadline);
        Assert.Contains((RoostA, RoostB), h.Walker.ClosedFlights);
        Assert.Equal("s\r", h.Lines[^1]);
        Assert.Equal(1, h.Asks);
        Assert.Equal(markAfter, marks.ValueOf(MarkB));
        Assert.DoesNotContain(h.Events, e => e.Kind == WalkEventKind.Failed);
    }

    // A leader's party relay goes out alone; turned away for talking too fast it is
    // sent again after the back-off, and the keeper is asked once, only after a relay
    // the game let through.
    [Fact]
    public void ARelayTurnedAwayForTalkingTooFast_IsSentAgain_BeforeTheAsk()
    {
        Harness h = NewHarness(markHeld: 1);
        h.Walker.SetPartyLeaderCheck(() => true);
        MessageRouter router = new();
        DefaultPatterns.Seed(router);
        _ = new RoostRefusals(router, h.Walker, marks: null);
        ServerFeed feed = new(router);
        const string relay = ".@party ask roost keeper fly sigrun\r";

        h.Walker.WalkTo(TownB);
        h.Tracker.NoteRoomObserved(Obs("Roost A", Direction.S));
        Assert.Equal(relay, h.Lines[^1]);
        Assert.Equal(AutoWalkManager.RelayGap, h.LastDelay);

        feed.Line("You are talking too fast. Please wait a moment.");
        Assert.Equal(AutoWalkManager.TalkBackoff, h.LastDelay);
        Assert.Equal(0, h.Asks);

        h.PendingDeadline!();
        Assert.Equal(relay, h.Lines[^1]);
        Assert.Equal(2, h.Lines.Count(l => l == relay));
        h.PendingDeadline!();

        Assert.Equal("ask roost keeper fly sigrun\r", h.Lines[^1]);
        Assert.Equal(1, h.Asks);
        Assert.Equal(TimeSpan.FromSeconds(2 + 6), h.LastDelay);
        Assert.True(h.Walker.IsFlying);
    }

    // A keeper ask turned away for talking too fast was never heard, so no fare was paid:
    // it is asked again after the back-off. Turned away every time, the walk goes on foot.
    [Fact]
    public void AnAskTurnedAwayForTalkingTooFast_IsAskedAgain_ThenWalksOnFoot()
    {
        Harness h = NewHarness(markHeld: 1);
        MessageRouter router = new();
        DefaultPatterns.Seed(router);
        _ = new RoostRefusals(router, h.Walker, marks: null);
        ServerFeed feed = new(router);

        h.Walker.WalkTo(TownB);
        h.Tracker.NoteRoomObserved(Obs("Roost A", Direction.S));
        Assert.Equal(1, h.Asks);

        feed.Line("You are talking too fast. Please wait a moment.");
        Assert.Equal(AutoWalkManager.TalkBackoff, h.LastDelay);
        h.PendingDeadline!();
        Assert.Equal(2, h.Asks);
        Assert.True(h.Walker.IsFlying);

        feed.Line("You are talking too fast. Please wait a moment.");
        h.PendingDeadline!();
        Assert.Equal(AutoWalkManager.MaxTalkTries, h.Asks);
        feed.Line("You are talking too fast. Please wait a moment.");

        Assert.False(h.Walker.IsFlying);
        Assert.Contains((RoostA, RoostB), h.Walker.ClosedFlights);
        Assert.Equal("s\r", h.Lines[^1]);
        Assert.Equal(AutoWalkManager.MaxTalkTries, h.Asks);
    }

    // A player repeating the keeper's words is no refusal: speech opens on the speaker.
    [Fact]
    public void AQuotedRefusalInChat_LeavesTheFlightAlone()
    {
        Harness h = NewHarness(markHeld: 1);
        MessageRouter router = new();
        DefaultPatterns.Seed(router);
        _ = new RoostRefusals(router, h.Walker, marks: null);
        ServerFeed feed = new(router);
        h.Walker.WalkTo(TownB);
        h.Tracker.NoteRoomObserved(Obs("Roost A", Direction.S));

        feed.Line("Bob says \"\"Twenty platinum,\" the keeper says, holding out a hand.\"");

        Assert.True(h.Walker.IsFlying);
        Assert.NotNull(h.PendingDeadline);
    }

    // A walk the client starts on its own flies only where Settings → Teleports allows it.
    [Fact]
    public void AnAutomaticWalk_FliesOnlyWhenTheFlightIsTicked()
    {
        Harness refused = NewHarness(markHeld: 1);
        refused.Walker.SetAutomaticWalkTeleports(() => new HashSet<(RoomKey, RoomKey)>());
        Assert.True(refused.Walker.WalkTo(TownB));
        Assert.Equal("e\r", refused.Lines[0]);

        Harness allowed = NewHarness(markHeld: 1);
        allowed.Walker.SetAutomaticWalkTeleports(() => new HashSet<(RoomKey, RoomKey)> { (RoostA, RoostB) });
        Assert.True(allowed.Walker.WalkTo(TownB));
        Assert.Equal("n\r", allowed.Lines[0]);
        allowed.Tracker.NoteRoomObserved(Obs("Roost A", Direction.S));
        Assert.Equal(1, allowed.Asks);
    }

    // Settings → Teleports lists each flight on its own line, with its fare.
    [Fact]
    public void TheTeleportsList_HasALinePerFlight_WithItsFare()
    {
        RoomGraphManager graph = Graph();

        TeleportChoice flight = Assert.Single(TeleportCatalog.Build(graph, (_, _) => null),
            c => c.From == RoostA && c.To == RoostB);
        Assert.Equal("Gryphon flights", flight.Area);
        Assert.Equal("ask roost keeper fly sigrun (20 platinum)", flight.Commands);
        Assert.Equal(new[] { (RoostA, RoostB) }, flight.Exits);
    }
}
