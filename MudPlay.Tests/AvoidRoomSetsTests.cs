using System;
using System.IO;
using System.Linq;
using System.Text;
using MudPlay.Game.Map;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// The Navigation window's avoided-room set chips: the built-in sets and the player's own,
// put on and taken off against the loaded character's avoided rooms (MovementFilter), an
// area set's rooms worked out from the game data, and the warning asked before a room a
// chip put there is removed.
public sealed class AvoidRoomSetsTests : IDisposable
{
    private static readonly RoomKey Street = new(1, 1);
    private static readonly RoomKey WastelandEdge = new(1, 2);
    private static readonly RoomKey AshField = new(1, 3);
    private static readonly RoomKey Swamp = new(1, 4);
    private static readonly RoomKey WastelandHeart = new(1, 5);
    private static readonly RoomKey TollGate = new(1, 1381);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "mudplay-avoidsets-" + Path.GetRandomFileName());
    private readonly RoomGraphManager _graph;
    private readonly MovementFilter _filter;
    private readonly AvoidRoomSets _sets;

    // The street walks east into the Black Wasteland's edge and down to the toll gate; the
    // swamp walks south into its ash field; the heart lies past the edge, inside it.
    public AvoidRoomSetsTests()
    {
        string set = Path.Combine(_root, "alpha");
        Directory.CreateDirectory(set);
        File.WriteAllText(Path.Combine(set, "Rooms.json"), "[" + string.Join(",\n",
            Room(Street, "Silver Street", ("E", WastelandEdge), ("D", TollGate)),
            Room(WastelandEdge, "Black Wasteland", ("W", Street), ("N", WastelandHeart)),
            Room(WastelandHeart, "Black Wasteland, Heart", ("S", WastelandEdge)),
            Room(AshField, "Black Wasteland, Ash Field", ("W", Swamp)),
            Room(Swamp, "Hazy Swamp", ("S", AshField)),
            Room(TollGate, "Town Gates, Inner Bailey", ("U", Street))) + "]");
        GameDataCache cache = new(_root);
        cache.SwitchSet("alpha");
        _graph = new RoomGraphManager(cache);
        _graph.OnActiveSetChanged("alpha");
        ProfileService profile = TestProfiles.Service();
        profile.LoadDefaultProfile();
        _filter = new MovementFilter(profile);
        _sets = new AvoidRoomSets(_filter, _graph, new AvoidRoomSetStore(Path.Combine(_root, "Global", "avoid-room-sets.json")));
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { /* best-effort cleanup of a scratch folder */ }
    }

    private static string Room(RoomKey key, string name, params (string Dir, RoomKey To)[] exits)
    {
        StringBuilder sb = new();
        sb.Append($$"""{ "Map Number": {{key.Map}}, "Room Number": {{key.Room}}, "Name": "{{name}}", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0""");
        foreach (string dir in new[] { "N", "S", "E", "W", "NE", "NW", "SE", "SW", "U", "D" })
            sb.Append($", \"{dir}\": \"{(exits.FirstOrDefault(e => e.Dir == dir) is { Dir: not null } e ? e.To.ToString() : "0")}\"");
        return sb.Append(" }").ToString();
    }

    private AvoidRoomSet BuiltIn(string name) => AvoidRoomSet.BuiltIns.Single(s => s.Name == name);

    // An area set avoids the rooms of the area that a way from outside leads into, on the
    // inside (user, 2026-12-04), and none deeper in.
    [Fact]
    public void AnAreaSet_AvoidsTheWaysIntoTheArea_FromInsideIt()
    {
        Assert.Equal(new[] { WastelandEdge, AshField }, BuiltIn("Black Wasteland").RoomsIn(_graph));
        Assert.Empty(BuiltIn("Negative Power Plane").RoomsIn(_graph));
        Assert.Equal(new[] { TollGate }, BuiltIn("Silvermere toll gate").RoomsIn(_graph));
    }

    // A chip puts its rooms on in one go and takes them off again.
    [Fact]
    public void AChip_PutsItsRoomsOn_AndTakesThemOff()
    {
        AvoidRoomSet wasteland = BuiltIn("Black Wasteland");

        Assert.True(_sets.Toggle(wasteland));
        Assert.True(_sets.IsOn(wasteland));
        Assert.Equal(new[] { WastelandEdge, AshField }, _filter.Avoided.OrderBy(r => r.Room));

        Assert.True(_sets.Toggle(wasteland));
        Assert.False(_sets.IsOn(wasteland));
        Assert.Empty(_filter.Avoided);

        Assert.False(_sets.Toggle(BuiltIn("Negative Power Plane")));   // none of its rooms here
    }

    // Taking one chip off keeps the rooms another chip that is on still wants.
    [Fact]
    public void TakingAChipOff_KeepsTheRoomsAnotherChipThatIsOnWants()
    {
        Assert.Null(_sets.Store.Save(new AvoidRoomSet("Gate and edge", new[] { TollGate, WastelandEdge })));
        AvoidRoomSet mine = _sets.All.Single(s => s.Name == "Gate and edge");
        _sets.Toggle(BuiltIn("Silvermere toll gate"));
        _sets.Toggle(mine);

        _sets.Toggle(mine);

        Assert.Equal(new[] { TollGate }, _filter.Avoided);
        Assert.True(_sets.IsOn(BuiltIn("Silvermere toll gate")));
    }

    // A room a chip that is on put there is named with the chip before it's removed; a
    // room no chip put there, or a chip that is off, asks nothing.
    [Fact]
    public void RemovingARoomAChipPutThere_IsWarnedOf_NamingTheChip()
    {
        _sets.Toggle(BuiltIn("Black Wasteland"));
        _filter.MarkAvoided(Swamp);

        Assert.Equal("1/3 (Black Wasteland, Ash Field): put there by the \"Black Wasteland\" chip\n\n"
            + "Removing it takes the \"Black Wasteland\" chip off. Remove it anyway?", _sets.TakingOffWarning(new[] { AshField }));
        Assert.Null(_sets.TakingOffWarning(new[] { Swamp }));

        Assert.Equal(new[] { "Black Wasteland" }, _sets.ChipsHolding()[AshField]);
        Assert.False(_sets.ChipsHolding().ContainsKey(Swamp));             // the editor's Manual

        _filter.UnmarkAvoided(AshField);
        Assert.False(_sets.IsOn(BuiltIn("Black Wasteland")));
        Assert.Null(_sets.TakingOffWarning(new[] { WastelandEdge }));
    }

    // A client starts with the built-in sets; every set, built-in or the player's, is
    // saved for every character, read back by another store on the same file, edited,
    // renamed and deleted (user, 2026-12-04: the default chips can be deleted or changed
    // too), and the built-in ones put back. A taken name, an empty name or no rooms is
    // refused.
    [Fact]
    public void Sets_StartBuiltIn_AndAreSavedEditedRenamedDeletedAndRestored()
    {
        string path = Path.Combine(_root, "Global", "avoid-room-sets.json");
        Assert.Equal(AvoidRoomSet.BuiltIns.Select(s => s.Name), _sets.All.Select(s => s.Name));

        Assert.Null(_sets.Store.Save(new AvoidRoomSet("Swamp run", new[] { Swamp, AshField })));
        Assert.Equal("a set named \"Black Wasteland\" already exists", _sets.Store.Save(new AvoidRoomSet("black wasteland", new[] { Swamp })));
        Assert.Equal("a set needs a name", _sets.Store.Save(new AvoidRoomSet("  ", new[] { Swamp })));
        Assert.Equal("a set needs at least one room", _sets.Store.Save(new AvoidRoomSet("Nothing", Array.Empty<RoomKey>())));

        // The toll gate set changed and renamed in place; the wasteland one deleted.
        Assert.Null(_sets.Store.Save(new AvoidRoomSet("Toll gate and swamp", new[] { TollGate, Swamp }), "Silvermere toll gate"));
        _sets.Store.Delete("Black Wasteland");

        AvoidRoomSetStore read = new(path);
        Assert.Equal(new[] { "Toll gate and swamp", "Negative Power Plane", "Old Mines spiders", "Darkwood green dragons", "Swamp run" },
            read.Sets.Select(s => s.Name));
        Assert.Equal(new[] { TollGate, Swamp }, read.Sets[0].Rooms);
        Assert.Equal("Negative Power Plane", read.Sets[1].Area);

        Assert.Equal(2, read.RestoreBuiltIns());                         // the toll gate's name and the wasteland
        Assert.Equal(0, read.RestoreBuiltIns());
        Assert.Contains(new AvoidRoomSetStore(path).Sets, s => s.Name == "Black Wasteland" && s.Area == "Black Wasteland");
    }
}
