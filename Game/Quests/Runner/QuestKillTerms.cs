namespace MudPlay.Game.Quests.Runner;

// What a kill source hands over and when, read from the line a monster's death runs
// (QuestItemSourceKind.Kill). The line runs left to right and stops at the first step
// that fails (GAME_MECHANICS "Quest-flag values"): its checkability / testability on the
// quest's flag say at which flag values it runs at all, and a `failitem` stops it for a
// character carrying that item, so an item given after a `failitem` the character trips
// is never handed over. Anomaly v1.0.4's Markus (textblock 2100) reads
// `testability 128 2:checkability 128 2:failitem 621:giveitem 621:failitem 622:giveitem 622`:
// at flag value 2 a kill hands over the head and the box, but a character still carrying
// the head gets neither. The line's level, class and alignment terms are the quest's own,
// which the run's eligibility check already holds the character to.
public sealed class QuestKillTerms
{
    // In line order: a giveitem (Stops false) or a failitem (Stops true).
    private readonly IReadOnlyList<(int Item, bool Stops)> _itemSteps;

    public IReadOnlyList<int> Monsters { get; }
    // The quest's flag the line checks.
    public int Flag { get; }
    // The flag values the line runs at, inclusive.
    public int FromStage { get; }
    public int ToStage { get; }

    private QuestKillTerms(IReadOnlyList<int> monsters, int flag, int fromStage, int toStage,
        IReadOnlyList<(int Item, bool Stops)> itemSteps)
    {
        Monsters = monsters;
        Flag = flag;
        FromStage = fromStage;
        ToStage = toStage;
        _itemSteps = itemSteps;
    }

    // `checkability <flag> N` passes at N or more and `testability <flag> N` at N or less
    // (QuestCrawler.ParseChain); a line with neither runs at any value.
    public static QuestKillTerms Read(IReadOnlyList<int> monsters, int flag, QuestScriptLine line)
    {
        ArgumentNullException.ThrowIfNull(monsters);
        ArgumentNullException.ThrowIfNull(line);
        int from = 0, to = int.MaxValue;
        List<(int, bool)> items = new();
        foreach (QuestScriptStep step in line.Steps)
        {
            if (step.Int(0) is not int n) continue;
            switch (step.Verb)
            {
                case "checkability" when n == flag && step.Int(1) is int least: from = Math.Max(from, least); break;
                case "testability" when n == flag && step.Int(1) is int most: to = Math.Min(to, most); break;
                case "giveitem": items.Add((n, false)); break;
                case "failitem": items.Add((n, true)); break;
            }
        }
        return new QuestKillTerms(monsters, flag, from, to, items);
    }

    // The terms of a monster that carries the item and drops it as it dies: no line of
    // the quest stands between the kill and the item, so it is open at every value of
    // the flag and nothing carried stops it.
    public static QuestKillTerms Drop(IReadOnlyList<int> monsters, int flag, int item)
    {
        ArgumentNullException.ThrowIfNull(monsters);
        return new QuestKillTerms(monsters, flag, 0, int.MaxValue, new[] { (item, false) });
    }

    public bool OpenAt(int stage) => stage >= FromStage && stage <= ToStage;

    // What one kill hands to a character carrying what carried counts.
    public IReadOnlyList<int> Hands(Func<int, int> carried)
    {
        ArgumentNullException.ThrowIfNull(carried);
        List<int> given = new();
        foreach ((int item, bool stops) in _itemSteps)
        {
            if (stops && carried(item) + given.Count(g => g == item) > 0) break;
            if (!stops) given.Add(item);
        }
        return given;
    }

    // The carried item whose `failitem` stops the line before it hands over item, or null.
    public int? StoppedBy(int item, Func<int, int> carried)
    {
        ArgumentNullException.ThrowIfNull(carried);
        HashSet<int> given = new();
        foreach ((int step, bool stops) in _itemSteps)
        {
            if (!stops && step == item) return null;
            if (stops && (carried(step) > 0 || given.Contains(step))) return step;
            if (!stops) given.Add(step);
        }
        return null;
    }
}
