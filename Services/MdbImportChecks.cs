using MudPlay.Game.Map;

namespace MudPlay.Services;

// What an MDB import is checked against before it replaces a set. The reader can
// hand back a table that parses but is short of rows or columns, and the client reads
// every column by name and quietly passes over a row missing one — so a renamed
// column or a dropped table would otherwise land as an empty map or item list with
// "Import complete" over it.
public static class MdbImportChecks
{
    private static readonly string[] ExitColumns = ["N", "S", "E", "W", "NE", "NW", "SE", "SW", "U", "D"];

    // The tables the client cannot work without, and the columns of each it keys on.
    // Any other table an export carries is imported as it is.
    internal static readonly IReadOnlyDictionary<string, string[]> Required =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Rooms"]    = ["Map Number", "Room Number", "Name", .. ExitColumns],
            ["Items"]    = ["Number", "Name"],
            ["Monsters"] = ["Number", "Name"],
            ["Spells"]   = ["Number", "Name"],
            ["Classes"]  = ["Number", "Name"],
            ["Races"]    = ["Number", "Name"],
            ["Shops"]    = ["Number", "Name"],
        };

    // Every required table the import didn't bring in.
    public static IReadOnlyList<string> MissingTables(IEnumerable<string> imported)
    {
        HashSet<string> have = new(imported, StringComparer.OrdinalIgnoreCase);
        return Required.Keys.Where(t => !have.Contains(t)).Order(StringComparer.OrdinalIgnoreCase).ToList();
    }

    // The columns a required table is read by that this export doesn't have.
    public static IReadOnlyList<string> MissingColumns(string table, IReadOnlyCollection<string> columns)
    {
        if (!Required.TryGetValue(table, out string[]? needed)) return [];
        HashSet<string> have = new(columns, StringComparer.OrdinalIgnoreCase);
        return needed.Where(c => !have.Contains(c)).ToList();
    }

    // Keys that more than one row carries: map/room for Rooms, Number for the rest.
    // The client keeps one row per key, so the others are lost on load.
    public static IReadOnlyList<string> DuplicateKeys(string table, IReadOnlyList<Dictionary<string, object?>> rows)
    {
        if (!Required.ContainsKey(table)) return [];
        bool rooms = table.Equals("Rooms", StringComparison.OrdinalIgnoreCase);
        return rows
            .Select(r => rooms ? $"{Cell(r, "Map Number")}/{Cell(r, "Room Number")}" : Cell(r, "Number"))
            .GroupBy(k => k)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
    }

    // Exits that lead to a room the table doesn't have, as "from dir -> to". The walk
    // can't plan through them, so a route that needs one is never found.
    public static IReadOnlyList<string> ExitsToMissingRooms(IReadOnlyList<Dictionary<string, object?>> rooms)
    {
        HashSet<RoomKey> known = new();
        foreach (Dictionary<string, object?> r in rooms)
            if (int.TryParse(Cell(r, "Map Number"), out int map) && int.TryParse(Cell(r, "Room Number"), out int room))
                known.Add(new RoomKey(map, room));

        List<string> missing = new();
        foreach (Dictionary<string, object?> r in rooms)
            foreach (string dir in ExitColumns)
                if (r.TryGetValue(dir, out object? cell) && cell is string wire
                    && RoomExit.TryParseWire(wire, out RoomExit exit) && !known.Contains(exit.Target))
                    missing.Add($"{Cell(r, "Map Number")}/{Cell(r, "Room Number")} {dir} -> {exit.Target.Map}/{exit.Target.Room}");
        return missing;
    }

    private static string Cell(Dictionary<string, object?> row, string column) =>
        row.TryGetValue(column, out object? v) ? Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) ?? "" : "";
}
