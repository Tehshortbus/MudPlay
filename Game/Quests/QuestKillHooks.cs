using System.Collections.Generic;
using MudPlay.Services;
using static MudPlay.Game.Quests.QuestCalledFrom;

namespace MudPlay.Game.Quests;

// TBInfo textblock number → the monsters whose death the engine runs it for. Anomaly's engine
// keeps a table of quest kill steps (QuestKillSteps) and writes the monster into the block's
// Called-From (`Monster #N`) with no death spell in between, so the data's only trace of a
// kill is that shape: a block that names a monster directly although the monster neither
// greets with it (its GreetTXT) nor reaches it through a textblock of its dialogue. Such a
// block is the monster's kill hook, not its dialogue (GAME_MECHANICS "Quest kill steps &
// monster placement"). Stock and Paradigm have none. Built once per game-data set.
internal static class QuestKillHooks
{
    public static IReadOnlyDictionary<int, IReadOnlyList<int>> For(GameDataCache cache)
    {
        ArgumentNullException.ThrowIfNull(cache);
        return cache.Derived("quest kill hooks", () => Build(cache));
    }

    private static IReadOnlyDictionary<int, IReadOnlyList<int>> Build(GameDataCache cache)
    {
        Dictionary<int, IReadOnlyList<int>> hooks = new();
        GameTable? tbinfo = cache.GetTable("TBInfo");
        GameTable? monsters = cache.GetTable("Monsters");
        if (tbinfo is null || monsters is null) return hooks;

        Dictionary<int, int> greetings = new();
        foreach (GameRow row in monsters.Rows)
            if (QuestDeathSpells.Int(row, "Number") is int monster and > 0
                && QuestDeathSpells.Int(row, "GreetTXT") is int greeting and > 0)
                greetings.TryAdd(monster, greeting);

        Dictionary<int, TbRow> tb = Rows(tbinfo);
        foreach ((int block, TbRow row) in tb.OrderBy(static kv => kv.Key))
        {
            List<CalledFromRef> refs = ParseCalledFrom(Intact(row.CalledFrom)).ToList();
            if (!refs.Exists(static r => r.Kind == CfKind.Monster)) continue;

            // The monsters whose dialogue reaches the block through a textblock that calls it.
            HashSet<int> talkers = new();
            foreach (CalledFromRef r in refs)
                if (r.Kind == CfKind.Textblock)
                    foreach (SourceRoot root in ResolveRoots(r.Number, tb))
                        if (root.Kind == QuestFlagSourceKind.Monster) talkers.Add(root.Number);

            List<int> killed = new();
            foreach (CalledFromRef r in refs)
            {
                if (r.Kind != CfKind.Monster || killed.Contains(r.Number) || talkers.Contains(r.Number)) continue;
                if (greetings.TryGetValue(r.Number, out int greeting) && greeting == block) continue;
                killed.Add(r.Number);
            }
            if (killed.Count > 0) hooks[block] = killed;
        }
        return hooks;
    }

    // The block's Called-From without its last token when the data cut the list short: a
    // list longer than 250 characters is truncated mid-token and ends in a `+`, so the token it
    // stops on (`Monster #221+` for `Monster #2210`) names nothing reliably.
    private static string Intact(string? calledFrom)
    {
        string text = (calledFrom ?? string.Empty).Replace("\0", string.Empty).Trim();
        if (!text.EndsWith('+')) return text;
        int comma = text.LastIndexOf(',');
        return comma < 0 ? string.Empty : text[..comma];
    }
}
