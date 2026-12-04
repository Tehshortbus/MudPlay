using System.Globalization;
using System.Text.RegularExpressions;
using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.Game.Quests.Tasks;

// The task givers and their tasks, read from the game data's notes (GAME_MECHANICS
// "Anomaly daily and weekly tasks"). A giver's dialogue block keys `daily`, `weekly` and
// each task's name to an empty block; the note with the text is the block just before
// it. Only Anomaly's data has them: elsewhere the list is empty, and the client shows no
// tasks.
public static partial class QuestTaskCatalog
{
    public static IReadOnlyList<QuestTaskGiver> Read(GameDataCache cache)
    {
        ArgumentNullException.ThrowIfNull(cache);
        return cache.Derived("quest task givers", () => Build(cache));
    }

    private static List<QuestTaskGiver> Build(GameDataCache cache)
    {
        List<QuestTaskGiver> givers = new();
        if (cache.GetTable("TBInfo") is not { } tbinfo) return givers;
        string? Text(int block) =>
            tbinfo.FindByNumber(block) is { } row && row.TryGetProperty("Action", out GameValue action)
            && action.ValueKind == System.Text.Json.JsonValueKind.String ? action.GetString() : null;

        foreach (GameRow row in tbinfo.Rows)
        {
            if (!row.TryGetProperty("Action", out GameValue actionEl) || actionEl.ValueKind != System.Text.Json.JsonValueKind.String
                || actionEl.GetString() is not { } action
                || !row.TryGetProperty("Called From", out GameValue cf) || cf.ValueKind != System.Text.Json.JsonValueKind.String
                || !MonsterOf().IsMatch(cf.GetString() ?? string.Empty)) continue;
            Dictionary<string, int> keys = new(StringComparer.OrdinalIgnoreCase);
            foreach (string line in action.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (KeyLine().Match(line) is { Success: true } key)
                    keys[key.Groups["key"].Value.Trim()] = int.Parse(key.Groups["block"].Value, CultureInfo.InvariantCulture);
            if (!keys.TryGetValue("daily", out int dailyBlock) || !keys.TryGetValue("weekly", out int weeklyBlock)) continue;

            QuestTask? Task(string name, int number) =>
                keys.TryGetValue(name, out int block) && Text(block - 1) is { } note ? Note(note, number) : null;
            List<QuestTask> dailies = ListedNames(Text(dailyBlock - 1))
                .Select((name, i) => Task(name, i + 1)).OfType<QuestTask>().ToList();
            QuestTask? weekly = ListedNames(Text(weeklyBlock - 1)).Select(name => Task(name, 1)).OfType<QuestTask>().FirstOrDefault();
            QuestTask? any = dailies.FirstOrDefault() ?? weekly;
            if (any is null) continue;
            givers.Add(new QuestTaskGiver(any.Giver, any.TurnIn, any.LevelFrom, any.LevelTo, dailies, weekly));
        }
        return givers.OrderBy(g => g.LevelFrom).ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    // The task names a giver's daily or weekly list note gives, in its order ("- Vermin Control").
    private static IEnumerable<string> ListedNames(string? note) =>
        (note ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => l.StartsWith("- ", StringComparison.Ordinal))
            .Select(l => l[2..].Trim());

    // A task's own note: "<name> (daily, levels 1 to 14) from <giver>", "- <goal> (<n>). <how>"
    // lines, "Then go back to <giver> at <room> (<map>/<room>) and type TURN IN.", "Reward …."
    private static QuestTask? Note(string note, int number)
    {
        string[] lines = note.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length == 0 || Heading().Match(lines[0]) is not { Success: true } head) return null;
        List<QuestTaskGoalNote> goals = new();
        RoomKey? turnIn = null;
        string reward = string.Empty;
        foreach (string line in lines.Skip(1))
        {
            if (Goal().Match(line) is { Success: true } goal)
                goals.Add(new QuestTaskGoalNote(goal.Groups["label"].Value.Trim(),
                    goal.Groups["count"].Success ? int.Parse(goal.Groups["count"].Value, CultureInfo.InvariantCulture) : 1,
                    goal.Groups["how"].Value.Trim()));
            else if (TurnInLine().Match(line) is { Success: true } back)
                turnIn = new RoomKey(int.Parse(back.Groups["map"].Value, CultureInfo.InvariantCulture),
                    int.Parse(back.Groups["room"].Value, CultureInfo.InvariantCulture));
            else if (line.StartsWith("Reward ", StringComparison.Ordinal))
                reward = line["Reward ".Length..].TrimEnd('.');
        }
        return new QuestTask(head.Groups["name"].Value.Trim(),
            head.Groups["kind"].Value.Equals("weekly", StringComparison.OrdinalIgnoreCase) ? QuestTaskKind.Weekly : QuestTaskKind.Daily,
            head.Groups["giver"].Value.Trim(),
            int.Parse(head.Groups["from"].Value, CultureInfo.InvariantCulture),
            int.Parse(head.Groups["to"].Value, CultureInfo.InvariantCulture),
            number, goals, turnIn, reward);
    }

    [GeneratedRegex(@"^Monster #(\d+)")]
    private static partial Regex MonsterOf();

    [GeneratedRegex(@"^(?<key>[^:]+):(?<block>\d{1,9})$")]
    private static partial Regex KeyLine();

    [GeneratedRegex(@"^(?<name>.+) \((?<kind>daily|weekly), levels (?<from>\d{1,9}) to (?<to>\d{1,9})\) from (?<giver>.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex Heading();

    [GeneratedRegex(@"^- (?<label>.+?)(?: \((?<count>\d{1,9})\))?\.(?: (?<how>.*))?$")]
    private static partial Regex Goal();

    [GeneratedRegex(@"^Then go back to .+ \((?<map>\d{1,9})/(?<room>\d{1,9})\) and type TURN IN\.$")]
    private static partial Regex TurnInLine();
}
