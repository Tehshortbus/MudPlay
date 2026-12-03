using System.Text.Json;
using System.Text.RegularExpressions;
using MudPlay.Services;

namespace MudPlay.Game.Quests;

// The room command that brings a summoned kill target out, for a kill line to say what
// to type where the monster turns up. A monster's Summoned By names the textblock whose
// `summon <monster>` line conjures it; that block hangs off the room the command is typed
// in, or off another monster whose own script summons this one, which is followed back
// to its room command in turn (Anomaly's Corwick's Job: `lift latch` at 108/11 calls the
// hooded go-between, whose script calls Margrave Ostric). A random table's band line is
// no command, and a chain that never reaches a typed room line gives none. Built once
// per game-data set.
internal static partial class QuestSummons
{
    private const int MaxDepth = 6;

    public static string? CommandFor(GameDataCache cache, int monster)
    {
        ArgumentNullException.ThrowIfNull(cache);
        return cache.Derived("quest summon commands", () => Build(cache))
            .TryGetValue(monster, out string? command) ? command : null;
    }

    private static Dictionary<int, string> Build(GameDataCache cache)
    {
        var commands = new Dictionary<int, string>();
        GameTable? tbinfo = cache.GetTable("TBInfo");
        GameTable? monsters = cache.GetTable("Monsters");
        if (tbinfo is null || monsters is null) return commands;

        var summonedBy = new Dictionary<int, string>();
        foreach (GameRow row in monsters.Rows)
            if (row.TryGetProperty("Number", out GameValue n) && n.ValueKind == JsonValueKind.Number && n.TryGetInt32(out int id)
                && row.TryGetProperty("Summoned By", out GameValue sb) && sb.ValueKind == JsonValueKind.String
                && sb.GetString() is { Length: > 0 } text && text.Contains("Textblock", StringComparison.OrdinalIgnoreCase))
                summonedBy[id] = text;

        foreach (int id in summonedBy.Keys)
            if (Resolve(id, summonedBy, tbinfo, new HashSet<int>(), 0) is { } command)
                commands[id] = command;
        return commands;
    }

    private static string? Resolve(int monster, Dictionary<int, string> summonedBy, GameTable tbinfo,
        HashSet<int> visited, int depth)
    {
        if (depth > MaxDepth || !visited.Add(monster) || !summonedBy.TryGetValue(monster, out string? text)) return null;
        foreach (Match m in PlainTextblockRef().Matches(text))
        {
            if (!int.TryParse(m.Groups[1].Value, out int number) || tbinfo.FindByNumber(number) is not { } block) continue;
            string? action = Read(block, "Action");
            string? calledFrom = Read(block, "Called From");
            if (string.IsNullOrEmpty(action) || string.IsNullOrEmpty(calledFrom)) continue;
            foreach (string line in action.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] segments = line.Split(':');
                if (!Summons(segments, monster)) continue;
                if (calledFrom.Contains("Room", StringComparison.OrdinalIgnoreCase)
                    && QuestStepGraph.ReadCommand(segments) is { } command)
                    return command;
                foreach (Match caller in MonsterRef().Matches(calledFrom))
                    if (int.TryParse(caller.Groups[1].Value, out int summoner)
                        && Resolve(summoner, summonedBy, tbinfo, visited, depth + 1) is { } upstream)
                        return upstream;
            }
        }
        return null;
    }

    private static bool Summons(string[] segments, int monster)
    {
        foreach (string segment in segments)
        {
            string[] p = segment.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length >= 2 && p[0].Equals("summon", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(p[1], out int id) && id == monster)
                return true;
        }
        return false;
    }

    private static string? Read(GameRow row, string field) =>
        row.TryGetProperty(field, out GameValue v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    // "Textblock #11994", not a random table's "Textblock(rndm) #…".
    [GeneratedRegex(@"Textblock\s*#(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex PlainTextblockRef();

    [GeneratedRegex(@"Monster\s*#(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex MonsterRef();
}
