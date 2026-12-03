using System.IO;
using System.Linq;
using MudPlay.Game.Map;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// Decoding a placed monster's greet chain into the `ask <noun> <keyword>`
// command that TRANSPORTS the player out of the room. Fixture mirrors the
// Floating Citadel's Grey Lord: greet 366 exposes an UNGATED `teleport` topic
// (→ block 370, a bare `teleport 224 1`) and a quest-GATED `code`/`word` topic
// (→ block 371, alignment + checkability + giveability gates before the same
// teleport). Only the ungated topic is synthesised into a routable edge.
public sealed class GreetTeleportResolverTests : IDisposable
{
    private readonly string _root;

    public GreetTeleportResolverTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "mudplay-greetteleport-tests-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* best-effort */ }
    }

    private TBInfoStore NewStore(string json)
    {
        Directory.CreateDirectory(Path.Combine(_root, "alpha"));
        File.WriteAllText(Path.Combine(_root, "alpha", "TBInfo.json"), json);
        GameDataCache cache = new(_root);
        cache.SwitchSet("alpha");
        TBInfoStore store = new(cache);
        store.OnActiveSetChanged("alpha");
        return store;
    }

    // The Grey Lord's greet: an ungated `teleport` topic and a quest-gated
    // `code`/`word` topic (both land in 1/224), plus a `return` topic that only
    // prints a message (no teleport directive at all).
    private const string GreyLordTbInfo = """
        [
          { "Number": 366, "LinkTo": 0,
            "Action": "teleport:369\ncode:368\nword:368\nreturn:382\n",
            "Called From": "Monster #251" },
          { "Number": 369, "LinkTo": 370, "Action": null, "Called From": "" },
          { "Number": 370, "LinkTo": 0, "Action": "teleport 224 1:message 837\n", "Called From": "" },
          { "Number": 368, "LinkTo": 371, "Action": null, "Called From": "" },
          { "Number": 371, "LinkTo": 0,
            "Action": "evilaligned -50 839:goodaligned 29 839:checkability 127 2:giveability 127 3:teleport 224 1:message 837\n",
            "Called From": "" },
          { "Number": 382, "LinkTo": 0, "Action": "message 900\n", "Called From": "" }
        ]
        """;

    [Fact]
    public void Resolve_GreyLord_YieldsOnlyTheUngatedTeleport()
    {
        TBInfoStore store = NewStore(GreyLordTbInfo);

        var teleports = GreetTeleportResolver
            .Resolve(store, greetNumber: 366, monsterName: "The Grey Lord")
            .ToList();

        // The gated code/word topics are skipped; the return topic has no teleport
        // directive — so only the ungated `teleport` keyword survives.
        Assert.Single(teleports);
        Assert.Equal("ask Grey Lord teleport", teleports[0].Command);   // full name, leading article dropped
        Assert.Equal(new RoomKey(1, 224), teleports[0].Destination); // teleport <room> <map> → (map, room)
        Assert.Equal(0, teleports[0].MinLevel);
        Assert.Equal(0, teleports[0].RequiredClass);   // ungated by class
    }

    [Fact]
    public void Resolve_ClassGatedTeleport_IsKeptWithRequiredClass()
    {
        // The barmaid's bard-only "adventure" teleport (issue #455): a `class N`
        // gate restricts the transport to one class. It is NOT skipped like an
        // alignment/ability gate — it's surfaced with RequiredClass so the edge's
        // ClassGate keeps it for that class and drops it for every other. The
        // `testskill` attribute-roll token in the same block must NOT abort it
        // (it's not one of the untrackable gates).
        const string tbinfo = """
            [
              { "Number": 40, "LinkTo": 0, "Action": "adventure:41\n", "Called From": "" },
              { "Number": 41, "LinkTo": 0,
                "Action": "class 12:testskill 5 50 999:teleport 391 1:message 1\n", "Called From": "" }
            ]
            """;
        TBInfoStore store = NewStore(tbinfo);

        var teleports = GreetTeleportResolver.Resolve(store, 40, "the barmaid").ToList();
        Assert.Single(teleports);
        Assert.Equal("ask barmaid adventure", teleports[0].Command);
        Assert.Equal(new RoomKey(1, 391), teleports[0].Destination);
        Assert.Equal(12, teleports[0].RequiredClass);   // class 12 → surfaced, not skipped
        Assert.Equal(0, teleports[0].MinLevel);
    }

    [Fact]
    public void Resolve_ClassBranchTable_BindsGateToTheTeleportsOwnBranch()
    {
        // The real barmaid `adventure` block (v1.11p TBInfo #4364, report
        // stock-20260907-175035): a class-branch TABLE — one `class N:<effects>`
        // line per class, and only the class-9 (Bard) line teleports; every other
        // class just prints text. The pointer hops through an empty block (MDB
        // encodes empty as a lone NUL, normalised to null → LinkTo is followed).
        // The gate must bind to class 9 (the teleport's own branch), NOT class 15
        // (the last `class N` in the block) — the earlier accumulate-last-class bug
        // mis-gated it to class 15, so a class-15 Mystic saw a bard-only transport.
        const string tbinfo = """
            [
              { "Number": 344, "LinkTo": 0, "Action": "adventure:4363\n", "Called From": "Monster #248" },
              { "Number": 4363, "LinkTo": 4364, "Action": "\u0000", "Called From": "" },
              { "Number": 4364, "LinkTo": 0,
                "Action": "class 1:text 4361\nclass 2:text 4361\nclass 3:text 4361\nclass 4:text 4361\nclass 5:text 4361\nclass 6:text 4361\nclass 7:text 4361\nclass 8:text 4361\nclass 9:testskill charm 40 4385:message 3376:teleport 847 1:text 4386\nclass 10:text 4361\nclass 11:text 4361\nclass 12:text 4361\nclass 13:text 4361\nclass 14:text 4361\nclass 15:text 4361\n",
                "Called From": "" }
            ]
            """;
        TBInfoStore store = NewStore(tbinfo);

        var teleports = GreetTeleportResolver.Resolve(store, 344, "barmaid").ToList();
        Assert.Single(teleports);
        Assert.Equal("ask barmaid adventure", teleports[0].Command);
        Assert.Equal(new RoomKey(1, 847), teleports[0].Destination);
        Assert.Equal(9, teleports[0].RequiredClass);   // bound to class 9, not the trailing class 15
        Assert.Equal(0, teleports[0].MinLevel);
    }

    [Fact]
    public void Resolve_GatedTeleport_IsSkipped()
    {
        // A greet whose ONLY teleport topic is alignment/ability gated yields
        // nothing — the client can't verify the gate, so it must not be routed.
        const string tbinfo = """
            [
              { "Number": 10, "LinkTo": 0, "Action": "warp:11\n", "Called From": "" },
              { "Number": 11, "LinkTo": 0,
                "Action": "checkability 200 3:teleport 50 2:message 1\n", "Called From": "" }
            ]
            """;
        TBInfoStore store = NewStore(tbinfo);
        Assert.Empty(GreetTeleportResolver.Resolve(store, 10, "portal warden"));
    }

    [Fact]
    public void Resolve_MinLevelGatedTeleport_IsKeptWithLevelFloor()
    {
        // A `minlevel` gate is NOT an untrackable gate — BFS honours a level floor
        // on the edge — so it's surfaced, not skipped.
        const string tbinfo = """
            [
              { "Number": 20, "LinkTo": 0, "Action": "chime:21\n", "Called From": "" },
              { "Number": 21, "LinkTo": 0,
                "Action": "minlevel 20 999:teleport 500 2:message 1\n", "Called From": "" }
            ]
            """;
        TBInfoStore store = NewStore(tbinfo);

        var teleports = GreetTeleportResolver.Resolve(store, 20, "old sage").ToList();
        Assert.Single(teleports);
        Assert.Equal("ask old sage chime", teleports[0].Command);
        Assert.Equal(new RoomKey(2, 500), teleports[0].Destination);
        Assert.Equal(20, teleports[0].MinLevel);
    }

    [Fact]
    public void Resolve_TopicWithoutTeleport_YieldsNothing()
    {
        const string tbinfo = """
            [
              { "Number": 30, "LinkTo": 0, "Action": "rumor:31\n", "Called From": "" },
              { "Number": 31, "LinkTo": 0, "Action": "message 42\n", "Called From": "" }
            ]
            """;
        TBInfoStore store = NewStore(tbinfo);
        Assert.Empty(GreetTeleportResolver.Resolve(store, 30, "gossip"));
    }

    [Fact]
    public void Resolve_MissingGreetOrName_ReturnsEmpty()
    {
        TBInfoStore store = NewStore(GreyLordTbInfo);
        Assert.Empty(GreetTeleportResolver.Resolve(store, 0, "The Grey Lord"));
        Assert.Empty(GreetTeleportResolver.Resolve(store, 9999, "The Grey Lord"));
        Assert.Empty(GreetTeleportResolver.Resolve(store, 366, null));
        Assert.Empty(GreetTeleportResolver.Resolve(store, 366, "  "));
    }

    // Seher'Sahham (monster 715, both shipped sets): "activate" charges 100,000 copper
    // ten times on the line — a 1 runic fare — then teleports to 16/637; "home" is a
    // free teleport to 1/140. Both surface, the paid one with its summed cost.
    [Fact]
    public void Resolve_SeherSahham_BothTeleportsWithTheActivateCost()
    {
        string price = string.Join(":", Enumerable.Repeat("price 100000 2446", 10));
        string json = $$"""
            [
              { "Number": 2766, "LinkTo": 0,
                "Action": "fee:2769\nactivate:2777\nhome:2779\n", "Called From": "Monster #715" },
              { "Number": 2769, "LinkTo": 0, "Action": "message 2440\n", "Called From": "" },
              { "Number": 2777, "LinkTo": 2778, "Action": null, "Called From": "" },
              { "Number": 2778, "LinkTo": 0, "Action": "{{price}}:message 2447:teleport 637 16\n", "Called From": "" },
              { "Number": 2779, "LinkTo": 2780, "Action": null, "Called From": "" },
              { "Number": 2780, "LinkTo": 0, "Action": "message 2451:teleport 140 1\n", "Called From": "" }
            ]
            """;
        TBInfoStore store = NewStore(json);

        var teleports = GreetTeleportResolver.Resolve(store, 2766, "Seher'Sahham").ToList();

        Assert.Equal(2, teleports.Count);
        Assert.Equal("ask Seher'Sahham activate", teleports[0].Command);
        Assert.Equal(new RoomKey(16, 637), teleports[0].Destination);
        Assert.Equal(1_000_000, teleports[0].FareCopper);
        Assert.Equal("1 runic", teleports[0].CostText);
        Assert.Equal(new RoomKey(1, 140), teleports[1].Destination);
        Assert.Equal(string.Empty, teleports[1].CostText);
    }

    // Anomaly's griffon flights (user, 2026-12-03): while any of the named dragons is
    // alive anywhere in the game, the `monsteralive` line ahead of the flight runs
    // instead, charging the fare and dropping the rider at random. The flight is no sure
    // hop, so it isn't offered to the route planner. With no such line ahead the same
    // flight routes, and a gate further down doesn't touch a teleport above it.
    [Fact]
    public void Resolve_AFlightBehindMonsterAliveLines_IsNotASureHop()
    {
        TBInfoStore store = NewStore("""
            [
              { "Number": 12077, "LinkTo": 0,
                "Action": "fly fellgate:12294\nfly plain:12295\nfly guarded:12296\nchallenge:12297\n", "Called From": "Monster #3429" },
              { "Number": 12294, "LinkTo": 0,
                "Action": "monsteralive 185:price 5000000:text 12236:delay 1:random 12069\nmonsteralive 394:price 5000000:random 12069\nprice 5000000 12862:text 12293:delay 3:teleport 2 138\n",
                "Called From": "Textblock #12077" },
              { "Number": 12295, "LinkTo": 0,
                "Action": "price 5000000 12862:text 12293:teleport 2 138\nmonsterdead 3424 12863:teleport 9 9\n",
                "Called From": "Textblock #12077" },
              { "Number": 12296, "LinkTo": 0,
                "Action": "goodability -51 3154:teleport 3 3\n", "Called From": "Textblock #12077" },
              { "Number": 12297, "LinkTo": 0,
                "Action": "monsterdead 3424 12863:teleport 4 4\n", "Called From": "Textblock #12077" }
            ]
            """);

        GreetTeleportResolver.GreetTeleport only = Assert.Single(
            GreetTeleportResolver.Resolve(store, greetNumber: 12077, monsterName: "Eyrie-master Bryn"));
        Assert.Equal("ask Eyrie-master Bryn fly plain", only.Command);
        Assert.Equal(new RoomKey(138, 2), only.Destination);
        Assert.Equal(5_000_000, only.FareCopper);
    }
}
