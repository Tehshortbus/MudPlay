using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.Game.Quests.Runner;

// An NPC's keyword that carries the asker to a room no exit leads to, behind checks of
// the character's alignment or of a quest flag: Jorah's `transport` (Anomaly v1.0.4, Blue
// Tower 1/2327) to the Floating Citadel, for a neutral character whose Neutral quest
// (flag 127) stands at 2 or more. The client's map leaves such a keyword out, since a
// walk can't tell whether the checks pass (GreetTeleportResolver). A quest run can, for
// the flag it has just read, so it asks for the transport itself when its walk has no
// other way.
//
// Command is what is typed where the NPC stands (Rooms), Label the NPC, Landing where it
// carries the character, and Line the script line with its checks.
public sealed record QuestTransport(
    string Command, string Label, IReadOnlyList<RoomKey> Rooms, RoomKey Landing, QuestScriptLine Line)
{
    // Whether the checks ahead of the line's teleport pass for a character whose quest
    // flag stands at stage and whose evil points lie in evil. A check a run can't answer
    // for shuts it: an alignment not known, another flag, an item, a level, a class.
    public bool OpenTo(int flag, int stage, (double Lo, double Hi)? evil)
    {
        foreach (QuestScriptStep step in Line.Steps)
        {
            switch (step.Verb)
            {
                case "teleport":
                    return true;
                case "message" or "text":
                    break;
                case "evilaligned":
                    if (evil is not { } e || step.Int(0) is not int atLeast || e.Lo < atLeast) return false;
                    break;
                case "goodaligned" or "goodability":
                    if (evil is not { } g || step.Int(0) is not int atMost || g.Hi > atMost) return false;
                    break;
                case "checkability":
                    if (step.Int(0) != flag || stage < (step.Int(1) ?? 1)) return false;
                    break;
                case "testability":
                    if (step.Int(0) != flag || stage > (step.Int(1) ?? 0)) return false;
                    break;
                default:
                    return false;
            }
        }
        return false;
    }

    // Every such keyword in the game data: an NPC's greeting keyword whose block has a
    // line that checks alignment or a quest flag and then teleports. monsterRooms says
    // where an NPC stands (RoomSearchService.QuestKillRooms); one that stands nowhere
    // is left out.
    public static IReadOnlyList<QuestTransport> Find(GameDataCache cache, Func<int, IReadOnlyList<RoomKey>> monsterRooms)
    {
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(monsterRooms);
        if (cache.GetTable("Monsters") is not { } monsters || cache.GetTable("TBInfo") is not { } tbinfo)
            return Array.Empty<QuestTransport>();

        Dictionary<int, (string Action, int LinkTo)> blocks = new();
        foreach (GameRow row in tbinfo.Rows)
            if (Number(row, "Number") is int number)
                blocks[number] = (Text(row, "Action"), Number(row, "LinkTo") ?? 0);

        // The block a number leads to, through blocks that only link on.
        (string Action, int LinkTo)? Block(int number)
        {
            for (int hops = 0; number > 0 && hops < 40 && blocks.TryGetValue(number, out (string Action, int LinkTo) block); hops++)
            {
                if (block.Action.Length > 0) return block;
                number = block.LinkTo;
            }
            return null;
        }

        List<QuestTransport> found = new();
        foreach (GameRow monster in monsters.Rows)
        {
            if (Number(monster, "Number") is not int id || Number(monster, "GreetTXT") is not int greet || greet <= 0) continue;
            string name = Text(monster, "Name");
            if (name.Length == 0 || Block(greet) is not { } keywords) continue;
            IReadOnlyList<RoomKey>? rooms = null;
            foreach (string entry in keywords.Action.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                int colon = entry.IndexOf(':', StringComparison.Ordinal);
                if (colon <= 0) continue;
                string keyword = GuardDoorCommandResolver.CleanKeyword(entry[..colon]);
                if (keyword.Length == 0 || QuestStepGraph.IsAutoShownKeyword(keyword)
                    || Block(GuardDoorCommandResolver.LeadingInt(entry[(colon + 1)..])) is not { } script) continue;
                foreach (string raw in script.Action.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    QuestScriptLine line = QuestScriptLine.Parse(raw);
                    if (line.Command is not null) continue;
                    QuestScriptStep jump = line.Steps.FirstOrDefault(s => s.Verb == "teleport");
                    if (jump.Verb != "teleport" || jump.Int(0) is not int room || jump.Int(1) is not int map || room <= 0 || map <= 0)
                        continue;
                    // Ungated, it is an exit of the map already.
                    if (!line.Steps.TakeWhile(s => s.Verb != "teleport")
                            .Any(s => s.Verb is "evilaligned" or "goodaligned" or "goodability" or "checkability" or "testability"))
                        continue;
                    RoomKey landing = new(map, room);
                    // One keyword for each landing: `transport`, `portal` and `teleport` are one script.
                    if (found.Exists(t => t.Landing == landing && t.Label == name)) continue;
                    rooms ??= monsterRooms(id);
                    if (rooms.Count == 0) break;
                    found.Add(new QuestTransport($"ask {name.ToLowerInvariant()} {keyword}", name, rooms, landing, line));
                }
            }
        }
        return found;
    }

    private static int? Number(GameRow row, string field) =>
        row.TryGetProperty(field, out GameValue value) && value.ValueKind == System.Text.Json.JsonValueKind.Number
        && value.TryGetInt32(out int number) ? number : null;

    private static string Text(GameRow row, string field) =>
        row.TryGetProperty(field, out GameValue value) && value.ValueKind == System.Text.Json.JsonValueKind.String
            ? (value.GetString() ?? string.Empty).Replace("\0", string.Empty, StringComparison.Ordinal).Trim() : string.Empty;
}
