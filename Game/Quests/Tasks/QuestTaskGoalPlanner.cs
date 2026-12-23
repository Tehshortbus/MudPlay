using System.Globalization;
using System.Text.RegularExpressions;
using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.Game.Quests.Tasks;

// Reads a task goal's directions, as its note writes them, into what a run does
// (GAME_MECHANICS "Anomaly daily and weekly tasks"):
//   kill:     "Kill giant rats anywhere in the sewers under Silvermere; every Sewer Tunnel room counts."
//             "Kill dark apprentices, dark monks or dark mystics anywhere; they gather in the Shadow Fist Temple …"
//             "Kill any monsters on the main road …; every Darkwood Forest, Main Road room counts."
//   boss:     "<boss> defeated" — "Go to Sewer Tunnel, Dead End (1/756); if it is not there, type CALL RAT. …"
//             or "Find it at Elemental Plane Of Earth (12/2251); it cannot be called."
//   interact: "Type SEARCH CRATES in any of Small Warehouse (9/209), …" or "Type FREE SCOUT in Jungle Cave (16/1512)."
//             or "Type SCRAPE FUNGUS in different rooms of …; every Fungus Tunnel room counts."
//   gather:   "apples carried" — "Buy a wooden ladder at the General Store (1/334), carry it to
//             Woodard's Orchards and type CLIMB APPLE TREE to pick apples; …"
// Anything else is the player's.
public static partial class QuestTaskGoalPlanner
{
    // rooms: the rooms whose name begins with an area's words (QuestRunPorts.RoomsNamed).
    // monsterRooms: the rooms a monster record's lairs and placements put it in; with
    // none, a name several records share keeps them all.
    public static QuestTaskGoalPlan Plan(QuestTaskGoalNote goal, GameDataCache gameData, Func<string, IReadOnlyList<RoomKey>> rooms,
        Func<int, IEnumerable<RoomKey>>? monsterRooms = null)
    {
        ArgumentNullException.ThrowIfNull(goal);
        ArgumentNullException.ThrowIfNull(gameData);
        ArgumentNullException.ThrowIfNull(rooms);
        string how = goal.How;
        List<RoomKey> listed = RoomRef().Matches(how)
            .Select(m => new RoomKey(int.Parse(m.Groups["map"].Value, CultureInfo.InvariantCulture),
                int.Parse(m.Groups["room"].Value, CultureInfo.InvariantCulture)))
            .Distinct().ToList();
        IReadOnlyList<RoomKey> area = AreaOf().Match(how) is { Success: true } a ? rooms(a.Groups["area"].Value.Trim()) : Array.Empty<RoomKey>();
        QuestTaskGoalPlan Unsupported() => new(goal, QuestTaskGoalKind.Unsupported, Array.Empty<int>(), Array.Empty<RoomKey>(), null, null);

        if (goal.Label.EndsWith(" defeated", StringComparison.OrdinalIgnoreCase))
        {
            List<int> boss = MonstersNamed(gameData, goal.Label[..^" defeated".Length]);
            // A note may name no room ("It sleeps in the Sandy Mountain Cave"): the run finds
            // the boss where the data places it.
            if (boss.Count == 0) return Unsupported();
            string? call = CallOf().Match(how) is { Success: true } c ? "call " + c.Groups["call"].Value.ToLowerInvariant() : null;
            return new QuestTaskGoalPlan(goal, QuestTaskGoalKind.Boss, boss, listed, call, null);
        }
        if (KillOf().Match(how) is { Success: true } kill)
        {
            string names = kill.Groups["names"].Value;
            bool any = names.StartsWith("any ", StringComparison.OrdinalIgnoreCase);
            List<int> monsters = any ? new List<int>()
                : NamesIn(names).SelectMany(n => Gathered(MonstersNamed(gameData, n), how, rooms, monsterRooms)).Distinct().ToList();
            if (!any && monsters.Count == 0) return Unsupported();
            if (any && area.Count == 0) return Unsupported();
            return new QuestTaskGoalPlan(goal, QuestTaskGoalKind.Kill, monsters, area, null, null);
        }
        // A count of what is carried: the command is typed where the data says it hands
        // things over, and anything the note says to buy is carried there.
        if (goal.Label.EndsWith(" carried", StringComparison.OrdinalIgnoreCase)
            && TypeAnywhere().Match(how) is { Success: true } gather)
        {
            string command = gather.Groups["verb"].Value.ToLowerInvariant();
            IReadOnlyList<RoomKey> where = CommandRooms(gameData, command);
            if (where.Count == 0) return Unsupported();
            IReadOnlyList<int> carry = BuyOf().Match(how) is { Success: true } buy
                ? ItemsNamed(gameData, buy.Groups["item"].Value) : Array.Empty<int>();
            return new QuestTaskGoalPlan(goal, QuestTaskGoalKind.Gather, Array.Empty<int>(), where, null, command) { Carry = carry };
        }
        if (TypeOf().Match(how) is { Success: true } type)
        {
            IReadOnlyList<RoomKey> where = listed.Count > 0 ? listed : area;
            if (where.Count == 0) return Unsupported();
            return new QuestTaskGoalPlan(goal, QuestTaskGoalKind.Interact, Array.Empty<int>(), where, null,
                type.Groups["verb"].Value.ToLowerInvariant());
        }
        return Unsupported();
    }

    // Of the records a name stands for, those found where the note says they are: three
    // records are named dark monk, and the giver of Temple Intelligence stands in
    // Rhudaur, where one of them walks the streets, while the note's are "in the Shadow
    // Fist Temple" (user, 2026-12-23). The place is the first one the note names after
    // its directions' ';', the rooms of that name and those it heads; a record kept is
    // one with a lair or a placement in them. When none is, or the note names no place,
    // every record of the name is kept.
    private static IReadOnlyList<int> Gathered(List<int> records, string how,
        Func<string, IReadOnlyList<RoomKey>> rooms, Func<int, IEnumerable<RoomKey>>? monsterRooms)
    {
        if (records.Count < 2 || monsterRooms is null) return records;
        int semi = how.IndexOf(';', StringComparison.Ordinal);
        if (semi < 0 || PlaceOf().Match(how, semi) is not { Success: true } place) return records;
        HashSet<RoomKey> there = rooms(place.Groups["place"].Value).ToHashSet();
        if (there.Count == 0) return records;
        List<int> found = records.Where(r => monsterRooms(r).Any(there.Contains)).ToList();
        return found.Count > 0 ? found : records;
    }

    // "giant rats", "brigands, bandits, warlock bandits or bandit leaders" → each name.
    private static IEnumerable<string> NamesIn(string names) =>
        names.Replace(" or ", ", ", StringComparison.Ordinal).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    // The monsters a name in a note stands for: its own name, or the plural's singular
    // (rats → rat, thieves → thief, wolfmen → wolfman, mystics → mystic, efreeti as it is).
    private static List<int> MonstersNamed(GameDataCache gameData, string name)
    {
        Dictionary<string, List<int>> byName = gameData.Derived("quest task monster names", () =>
        {
            Dictionary<string, List<int>> map = new(StringComparer.OrdinalIgnoreCase);
            foreach (GameRow row in gameData.GetTable("Monsters")?.Rows ?? Enumerable.Empty<GameRow>())
                if (row.TryGetProperty("Name", out GameValue n) && n.ValueKind == System.Text.Json.JsonValueKind.String
                    && n.GetString() is { Length: > 0 } monster
                    && row.TryGetProperty("Number", out GameValue num) && num.ValueKind == System.Text.Json.JsonValueKind.Number
                    && num.TryGetInt32(out int id))
                {
                    if (!map.TryGetValue(monster.Trim(), out List<int>? ids)) map[monster.Trim()] = ids = new List<int>();
                    ids.Add(id);
                }
            return map;
        });
        string trimmed = name.Trim();
        if (trimmed.StartsWith("the ", StringComparison.OrdinalIgnoreCase)) trimmed = trimmed[4..];
        foreach (string form in Singulars(trimmed))
            if (byName.TryGetValue(form, out List<int>? ids)) return ids;
        return new List<int>();
    }

    // The rooms where typing the command can hand over an item, from the items' "Obtained
    // From" entries ("Room(climb apple tree|climb tree) 1/2448-2451|…(50%)").
    private static IReadOnlyList<RoomKey> CommandRooms(GameDataCache gameData, string command)
    {
        Dictionary<string, List<RoomKey>> byCommand = gameData.Derived("quest task command rooms", () =>
        {
            Dictionary<string, List<RoomKey>> map = new(StringComparer.OrdinalIgnoreCase);
            foreach (GameRow row in gameData.GetTable("Items")?.Rows ?? Enumerable.Empty<GameRow>())
            {
                if (!row.TryGetProperty("Obtained From", out GameValue from) || from.ValueKind != System.Text.Json.JsonValueKind.String) continue;
                foreach (Game.GameData.RoomCommandSource source in Game.GameData.RoomCommandSourceParser.ParseCell(from.GetString()))
                    foreach (string cmd in source.Commands)
                    {
                        if (!map.TryGetValue(cmd.Trim(), out List<RoomKey>? rooms)) map[cmd.Trim()] = rooms = new List<RoomKey>();
                        rooms.AddRange(source.Rooms.Select(r => new RoomKey(r.Map, r.Room)));
                    }
            }
            foreach (string cmd in map.Keys.ToList()) map[cmd] = map[cmd].Distinct().ToList();
            return map;
        });
        return byCommand.TryGetValue(command, out List<RoomKey>? found) ? found : Array.Empty<RoomKey>();
    }

    private static List<int> ItemsNamed(GameDataCache gameData, string name)
    {
        List<int> ids = new();
        foreach (GameRow row in gameData.GetTable("Items")?.Rows ?? Enumerable.Empty<GameRow>())
            if (row.TryGetProperty("Name", out GameValue n) && n.ValueKind == System.Text.Json.JsonValueKind.String
                && string.Equals(n.GetString()?.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)
                && row.TryGetProperty("Number", out GameValue num) && num.ValueKind == System.Text.Json.JsonValueKind.Number
                && num.TryGetInt32(out int id))
                ids.Add(id);
        return ids;
    }

    private static IEnumerable<string> Singulars(string name)
    {
        yield return name;
        if (name.EndsWith("men", StringComparison.OrdinalIgnoreCase)) yield return name[..^3] + "man";
        if (name.EndsWith("ves", StringComparison.OrdinalIgnoreCase)) yield return name[..^3] + "f";
        if (name.EndsWith("ies", StringComparison.OrdinalIgnoreCase)) yield return name[..^3] + "y";
        if (name.EndsWith("es", StringComparison.OrdinalIgnoreCase)) yield return name[..^2];
        if (name.EndsWith("s", StringComparison.OrdinalIgnoreCase)) yield return name[..^1];
    }

    [GeneratedRegex(@"\((?<map>\d{1,9})/(?<room>\d{1,9})\)")]
    private static partial Regex RoomRef();

    [GeneratedRegex(@"every (?<area>.+?) room counts")]
    private static partial Regex AreaOf();

    // "they gather in the Shadow Fist Temple under Rhudaur" → Shadow Fist Temple.
    [GeneratedRegex(@"\bthe (?<place>[A-Z][\w'-]*(?: [A-Z][\w'-]*)*)")]
    private static partial Regex PlaceOf();

    [GeneratedRegex(@"type CALL (?<call>[A-Z][A-Z' -]*[A-Z])")]
    private static partial Regex CallOf();

    // "Kill giant rats anywhere …", "Kill any monsters on the main road …".
    [GeneratedRegex(@"^Kill (?<names>[^;.]+?) (?:anywhere|on|in)\b")]
    private static partial Regex KillOf();

    [GeneratedRegex(@"^Type (?<verb>[A-Z][A-Z']*(?: [A-Z][A-Z']*)*)\b")]
    private static partial Regex TypeOf();

    [GeneratedRegex(@"\b[Tt]ype (?<verb>[A-Z][A-Z']*(?: [A-Z][A-Z']*)*)\b")]
    private static partial Regex TypeAnywhere();

    // "Buy a wooden ladder at the General Store (1/334)".
    [GeneratedRegex(@"\bBuy an? (?<item>[a-z][a-z' -]*?) at\b")]
    private static partial Regex BuyOf();
}
