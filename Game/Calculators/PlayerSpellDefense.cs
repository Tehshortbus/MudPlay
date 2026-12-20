using System.Text.Json;
using MudPlay.Game.Combat;
using MudPlay.Game.Inventory;
using MudPlay.Game.Spells;
using MudPlay.Services;

namespace MudPlay.Game.Calculators;

// The player's side of a monster's spell landing on them: the magic resist the
// full-resist roll reads, whether the class is AntiMagic (which opens a
// TypeOfResists 1 spell to that roll), and the spells worn gear negates
// (GAME_MECHANICS "Magic Resist (M.R.) and `TypeOfResists`"). Kept apart from
// PlayerDefenseProfile, the swing side, whose fields the Simulator's and Monster
// Intel's defence what-ifs edit; these come from the character as they are.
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

    // A monster spell's damage once it has landed: the partial magic-resist cut on a
    // Damage(-MR) spell and the resist to its element, in the realm's order. An
    // unresolved spell (no record) is taken whole.
    public long DamageTaken(long damage, MonsterSpellMagicRes? spell, ElementalResists resists, RealmType realm) =>
        spell is not { } s
            ? damage
            : SpellDamageCalculator.AfterTargetResists(damage, s.CutsDamage, MagicRes, AntiMagic,
                SpellDamageCalculator.PlayerElementalResist(resists, s.Element, realm), realm);
}
