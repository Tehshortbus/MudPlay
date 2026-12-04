using System.Globalization;
using System.Text.RegularExpressions;
using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.Game.Quests.Tasks;

// Reads a task goal's directions, as its note writes them, into what a run does
// (GAME_MECHANICS "Anomaly daily and weekly tasks"):
//   kill:     "Kill giant rats anywhere in the sewers under Silvermere; every Sewer Tunnel room counts."
//             "Kill any monsters on the main road …; every Darkwood Forest, Main Road room counts."
//   boss:     "<boss> defeated" — "Go to Sewer Tunnel, Dead End (1/756); if it is not there, type CALL RAT. …"
//             or "Find it at Elemental Plane Of Earth (12/2251); it cannot be called."
//   interact: "Type SEARCH CRATES in any of Small Warehouse (9/209), …" or "Type FREE SCOUT in Jungle Cave (16/1512)."
//             or "Type SCRAPE FUNGUS in different rooms of …; every Fungus Tunnel room counts."
// Anything else (buy a ladder and pick apples, a boss with no room to go to) is the
// player's.
public static partial class QuestTaskGoalPlanner
{
    // rooms: the rooms whose name begins with an area's words (QuestRunPorts.RoomsNamed).
    public static QuestTaskGoalPlan Plan(QuestTaskGoalNote goal, GameDataCache gameData, Func<string, IReadOnlyList<RoomKey>> rooms)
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
                : NamesIn(names).SelectMany(n => MonstersNamed(gameData, n)).Distinct().ToList();
            if (!any && monsters.Count == 0) return Unsupported();
            if (any && area.Count == 0) return Unsupported();
            return new QuestTaskGoalPlan(goal, QuestTaskGoalKind.Kill, monsters, area, null, null);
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

    [GeneratedRegex(@"type CALL (?<call>[A-Z][A-Z' -]*[A-Z])")]
    private static partial Regex CallOf();

    // "Kill giant rats anywhere …", "Kill any monsters on the main road …".
    [GeneratedRegex(@"^Kill (?<names>[^;.]+?) (?:anywhere|on|in)\b")]
    private static partial Regex KillOf();

    [GeneratedRegex(@"^Type (?<verb>[A-Z][A-Z']*(?: [A-Z][A-Z']*)*)\b")]
    private static partial Regex TypeOf();
}
