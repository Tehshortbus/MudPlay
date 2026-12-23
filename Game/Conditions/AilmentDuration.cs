using MudPlay.Game.Spells;
using MudPlay.Models.GameData;

namespace MudPlay.Game.Conditions;

// How long an ailment on us can last at most, from the game data, for ending one
// whose wear-off line never came (ConditionTracker.AilmentSeconds). Clearing late is
// safe and early is not, so it is the longest any caster could make it: each of the
// record's spells at the level its duration stops growing (its Cap), or, for a spell
// with no cap, at the highest level any monster in the data casts it at, and never
// less than its base. A spell's duration grows with the caster's level (DurInc every
// DurIncLVLs levels), and a monster in the room is no bound: the caster may have left.
public static class AilmentDuration
{
    // formulaOf: a spell's formula by number, null when the set has none.
    // highestCastLevel: the highest level a monster of the set casts it at, 0 for none.
    // Null when no spell of the record has a duration.
    public static double? LongestSeconds(
        MessageRecord record, Func<int, SpellFormulaInput?> formulaOf, Func<int, int> highestCastLevel)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(formulaOf);
        ArgumentNullException.ThrowIfNull(highestCastLevel);
        if (record.Links is not { } links) return null;
        long longest = 0;
        foreach (GameDataLink link in links)
        {
            if (!string.Equals(link.Table, "Spells", StringComparison.OrdinalIgnoreCase)) continue;
            if (formulaOf(link.Number) is not { } spell) continue;
            int topLevel = spell.Cap > 0 ? spell.Cap : highestCastLevel(link.Number);
            long rounds = Math.Max(spell.Dur, SpellCalculator.Duration(spell, topLevel));
            if (rounds > longest) longest = rounds;
        }
        return longest > 0 ? longest * SpellCalculator.SpellRoundSecondsWallClock : null;
    }

    // How long the ailment lasts when the cast line named the monster that cast it:
    // the record's spell that monster casts, at the level it casts it (user,
    // 2026-12-23). castLevelOf: the level the monster the line shows casts a spell
    // at, 0 when no monster of the set by that name casts it. Null when it casts
    // none of the record's spells, and the longest any caster makes it stands.
    public static double? SecondsCastBy(
        MessageRecord record, string caster, Func<int, SpellFormulaInput?> formulaOf, Func<int, string, int> castLevelOf)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(formulaOf);
        ArgumentNullException.ThrowIfNull(castLevelOf);
        if (record.Links is not { } links || string.IsNullOrWhiteSpace(caster)) return null;
        long longest = 0;
        foreach (GameDataLink link in links)
        {
            if (!string.Equals(link.Table, "Spells", StringComparison.OrdinalIgnoreCase)) continue;
            int level = castLevelOf(link.Number, caster);
            if (level <= 0 || formulaOf(link.Number) is not { } spell) continue;
            long rounds = Math.Max(spell.Dur, SpellCalculator.Duration(spell, level));
            if (rounds > longest) longest = rounds;
        }
        return longest > 0 ? longest * SpellCalculator.SpellRoundSecondsWallClock : null;
    }
}
