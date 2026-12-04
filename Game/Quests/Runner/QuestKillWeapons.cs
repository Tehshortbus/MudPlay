using System.Text.Json;
using MudPlay.Services;

namespace MudPlay.Game.Quests.Runner;

// What it takes to hit a monster that carries ReqToHit (ability 158): a weapon carrying
// the same value of it or of MeetsReqToHit (1101), or an attack spell the monster's
// spell immunity lets through (GAME_MECHANICS "Attack announce lines and round
// commits"). A quest run fights with what the character wields and never changes it, so
// its plan and its pause name what would hit.
public static class QuestKillWeapons
{
    private const int ReqToHit = 158;
    private const int MeetsReqToHit = 1101;
    private const int SpellImmunity = 139;
    private const int MonsterAbilitySlots = 10;
    private const int ItemAbilitySlots = 20;
    private const int WeaponItemType = 1;

    // Null for a monster any weapon hits.
    public static QuestKillWeaponNeed? Need(GameDataCache cache, int monster)
    {
        ArgumentNullException.ThrowIfNull(cache);
        if (cache.FindRowByNumber("Monsters", monster) is not { } row
            || Ability(row, ReqToHit, MonsterAbilitySlots) is not int value) return null;
        return new QuestKillWeaponNeed(
            WeaponsByValue(cache).TryGetValue(value, out string[]? weapons) ? weapons : Array.Empty<string>(),
            Ability(row, SpellImmunity, MonsterAbilitySlots) ?? 0);
    }

    private static Dictionary<int, string[]> WeaponsByValue(GameDataCache cache) =>
        cache.Derived("quest kill weapons", () =>
        {
            Dictionary<int, List<string>> byValue = new();
            if (cache.GetTable("Items") is { } items)
                foreach (GameRow row in items.Rows)
                {
                    if (QuestDeathSpells.Int(row, "ItemType") != WeaponItemType) continue;
                    int? value = Ability(row, ReqToHit, ItemAbilitySlots) ?? Ability(row, MeetsReqToHit, ItemAbilitySlots);
                    if (value is not int meets || !row.TryGetProperty("Name", out GameValue name)
                        || name.ValueKind != JsonValueKind.String || name.GetString() is not { Length: > 0 } text) continue;
                    if (!byValue.TryGetValue(meets, out List<string>? list)) byValue[meets] = list = new List<string>();
                    if (!list.Contains(text, StringComparer.OrdinalIgnoreCase)) list.Add(text);
                }
            return byValue.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray());
        });

    private static int? Ability(GameRow row, int code, int slots)
    {
        for (int i = 0; i < slots; i++)
            if (QuestDeathSpells.Int(row, $"Abil-{i}") == code)
                return QuestDeathSpells.Int(row, $"AbilVal-{i}") ?? 0;
        return null;
    }
}
