namespace MudPlay.Game.Spells;

// Chooses between the two disease cures a character can have set: Paradigm and
// Anomaly give cure disease and cure major disease, and each removes its own list
// of disease spells, with only one plague on both (GAME_MECHANICS "Disease cures —
// which cure removes which disease"). Casting the wrong one lands and leaves the
// disease on.
//
// The order, user's ruling 2026-12-25: a cure that landed on the target and left the
// disease on gives way to the other; else the diseases that may be on the target
// (the spells of the line that told us, else what the monsters seen around it can
// give) pick the cure that removes more of them, cure disease on a tie; else cure
// disease.
public static class DiseaseCureChoice
{
    public readonly record struct Choice(string Spell, string Why);

    // regular / major: the cast codes set in the two slots, blank when unset.
    // removes: the disease spells a cast code's spell removes, empty when unknown.
    // candidates: the disease spells that may be on the target, empty when nothing tells.
    // stayed: a cure that landed on the target with the disease still on, else null.
    public static Choice? Pick(
        string? regular, string? major, Func<string, IReadOnlySet<int>> removes,
        IReadOnlySet<int> candidates, string? stayed)
    {
        ArgumentNullException.ThrowIfNull(removes);
        ArgumentNullException.ThrowIfNull(candidates);
        bool hasRegular = !string.IsNullOrWhiteSpace(regular);
        bool hasMajor = !string.IsNullOrWhiteSpace(major);
        if (!hasRegular && !hasMajor) return null;
        if (!hasMajor) return new Choice(regular!, "the only disease cure set");
        if (!hasRegular) return new Choice(major!, "the only disease cure set");

        if (Same(stayed, regular)) return new Choice(major!, $"{regular!.Trim()} landed and the disease stayed");
        if (Same(stayed, major)) return new Choice(regular!, $"{major!.Trim()} landed and the disease stayed");

        if (candidates.Count > 0)
        {
            int byRegular = Removed(removes(regular!), candidates);
            int byMajor = Removed(removes(major!), candidates);
            if (byMajor > byRegular)
                return new Choice(major!, $"it removes {byMajor} of the diseases that may be on (#{List(candidates)})");
            if (byRegular > 0)
                return new Choice(regular!, $"it removes {byRegular} of the diseases that may be on (#{List(candidates)})");
        }
        return new Choice(regular!, "nothing tells which disease it is");
    }

    private static bool Same(string? a, string? b) =>
        a is not null && b is not null && string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    private static int Removed(IReadOnlySet<int> removes, IReadOnlySet<int> candidates) =>
        candidates.Count(removes.Contains);

    private static string List(IReadOnlySet<int> spells) => string.Join(", #", spells.Order());
}
