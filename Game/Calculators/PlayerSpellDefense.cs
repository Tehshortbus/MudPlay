using System.Text.Json;
using MudPlay.Game.Inventory;
using MudPlay.Services;

namespace MudPlay.Game.Calculators;

// The player's side of a monster's spell landing on them: the magic resist the
// full-resist roll reads, whether the class is AntiMagic (which opens a
// TypeOfResists 1 spell to that roll), and the spells worn gear negates
// (GAME_MECHANICS "Magic Resist (M.R.) and `TypeOfResists`"). Kept apart from
// PlayerDefenseProfile, which the loop simulator plays and stamps its rankings
// with; the simulator doesn't read these.
public readonly record struct PlayerSpellDefense(int MagicRes, bool AntiMagic, IReadOnlySet<int> NegatedSpells)
{
    private const int NegateSlots = 10;     // Items: NegateSpell-0..9

    public static PlayerSpellDefense From(PlayerStats stats, IReadOnlyList<EquippedItem> worn, GameDataCache gameData)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(worn);
        ArgumentNullException.ThrowIfNull(gameData);
        HashSet<int> negated = [];
        foreach (EquippedItem item in worn)
        {
            if (gameData.FindRowByName("Items", item.Name) is not GameRow row) continue;
            for (int i = 0; i < NegateSlots; i++)
                if (row.TryGetProperty($"NegateSpell-{i}", out GameValue v)
                    && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int spell) && spell > 0)
                    negated.Add(spell);
        }
        return new PlayerSpellDefense(
            stats.MagicRes, ItemEquipFilter.ResolveClassProfile(gameData, stats.Class).AntiMagic, negated);
    }
}
