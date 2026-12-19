using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// The checks an MDB import must pass before it replaces a set. A table or column the
// client reads by name that's missing would land as an empty map or item list.
public sealed class MdbImportChecksTests
{
    [Fact]
    public void MissingTables_NamesTheRequiredOnesNotImported()
    {
        Assert.Equal(["Rooms", "Shops"],
            MdbImportChecks.MissingTables(["Items", "Monsters", "Spells", "Classes", "Races", "Lairs", "TBInfo"]));
        Assert.Empty(MdbImportChecks.MissingTables(["rooms", "ITEMS", "Monsters", "Spells", "Classes", "Races", "Shops"]));
    }

    // A renamed key column (a newer export calling it "MapNumber") fails the import
    // instead of every room being passed over on load. Extra tables aren't checked.
    [Fact]
    public void MissingColumns_NamesTheKeyColumnsARequiredTableLacks()
    {
        string[] rooms = ["MapNumber", "Room Number", "Name", "N", "S", "E", "W", "NE", "NW", "SE", "SW", "U", "D"];

        Assert.Equal(["Map Number"], MdbImportChecks.MissingColumns("Rooms", rooms));
        Assert.Equal(["Name"], MdbImportChecks.MissingColumns("Items", ["Number"]));
        Assert.Empty(MdbImportChecks.MissingColumns("Titles", ["Anything"]));
    }

    [Fact]
    public void DuplicateKeys_FindsRoomsAndNumbersOnMoreThanOneRow()
    {
        List<Dictionary<string, object?>> rooms =
        [
            Row(("Map Number", 1), ("Room Number", 5)),
            Row(("Map Number", 1), ("Room Number", 5)),
            Row(("Map Number", 2), ("Room Number", 5)),
        ];
        List<Dictionary<string, object?>> items = [Row(("Number", 7)), Row(("Number", 8)), Row(("Number", 7))];

        Assert.Equal(["1/5"], MdbImportChecks.DuplicateKeys("Rooms", rooms));
        Assert.Equal(["7"], MdbImportChecks.DuplicateKeys("Items", items));
    }

    // Anomaly's v1.13.1 export has two of these (1/1364 NW and 1/1365 NE to 1/1323):
    // a walk can't plan through them. Hidden and door exits count; "0" is no exit.
    [Fact]
    public void ExitsToMissingRooms_ListsExitsWhoseTargetTheTableDoesNotHave()
    {
        List<Dictionary<string, object?>> rooms =
        [
            Row(("Map Number", 1), ("Room Number", 1), ("N", "1/2"), ("S", "0"), ("E", "1/9 (Hidden/Searchable)")),
            Row(("Map Number", 1), ("Room Number", 2), ("S", "1/1")),
        ];

        Assert.Equal(["1/1 E -> 1/9"], MdbImportChecks.ExitsToMissingRooms(rooms));
    }

    private static Dictionary<string, object?> Row(params (string Column, object Value)[] cells) =>
        cells.ToDictionary(c => c.Column, c => (object?)c.Value, StringComparer.OrdinalIgnoreCase);
}
