using System.IO;
using MudPlay.Game.Map;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// Where a quest guide's kill step walks to (RoomSearchService.QuestKillRooms) for a
// monster no room places: the textblock or spell that summons it is followed to the
// room the command is typed in, or to the monster that casts the spell.
public sealed class QuestKillRoomsTests : System.IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mudplay-questkillrooms-" + Path.GetRandomFileName());

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { /* best-effort */ }
    }

    private RoomSearchService Search()
    {
        string dir = Path.Combine(_root, "alpha");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "Rooms.json"), """
            [ { "Map Number": 1, "Room Number": 1, "Name": "Lair", "NPC": 10, "Light": 0, "Shop": 0, "Lair": "", "Delay": 0,
                "N": "1/2", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
              { "Map Number": 1, "Room Number": 2, "Name": "Altar", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0,
                "N": "0", "S": "1/1", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" } ]
            """);
        File.WriteAllText(Path.Combine(dir, "Monsters.json"), """
            [ { "Number": 10, "Name": "caster" },
              { "Number": 20, "Name": "spell summoned", "Summoned By": "Textblock(rndm) #100" },
              { "Number": 30, "Name": "altar summoned", "Summoned By": "Textblock #200" },
              { "Number": 40, "Name": "nowhere", "Summoned By": "Textblock #300" } ]
            """);
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), """
            [ { "Number": 100, "Called From": "Spell #50", "Action": "summon 20" },
              { "Number": 200, "Called From": "Room 1/2", "Action": "summon 30" },
              { "Number": 300, "Called From": "", "Action": "summon 40" } ]
            """);
        File.WriteAllText(Path.Combine(dir, "Spells.json"), """
            [ { "Number": 50, "Name": "summon", "Casted By": "Monster #10" } ]
            """);
        GameDataCache cache = new(_root);
        cache.SwitchSet("alpha");
        RoomGraphManager graph = new(cache);
        graph.OnActiveSetChanged("alpha");
        return new RoomSearchService(graph, cache, new BfsMapper(graph), new RoomBlacklistStore());
    }

    [Fact]
    public void ASummonedMonster_IsPlacedWhereItsSummonIsCalledFrom()
    {
        var rooms = Search().QuestKillRooms();

        Assert.Equal([new RoomKey(1, 1)], rooms[10]);
        Assert.Equal([new RoomKey(1, 1)], rooms[20]);
        Assert.Equal([new RoomKey(1, 2)], rooms[30]);
        Assert.False(rooms.ContainsKey(40));
    }
}
