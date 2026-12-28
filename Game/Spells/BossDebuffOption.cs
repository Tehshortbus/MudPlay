using MudPlay.Models.Profile;

namespace MudPlay.Game.Spells;

// One line of a boss's Debuff Watchdog list: a debuff in the character's spell book,
// whether it is used on this boss, and why it can't land on it (its spell immunity),
// null when it can. Every debuff the book holds is listed for every boss, and a boss's
// setup records only what the user ticked or unticked, so a debuff it doesn't mention
// (a boss never set up, or a debuff learned since) is used (user, 2026-12-27).
public readonly record struct BossDebuffOption(BossDebuffSpell Spell, bool Enabled, string? Blocked)
{
    public bool CanCast => Blocked is null;
    public bool Used => Enabled && CanCast;

    // The boss's list: those that land, longest-lasting first, then those that can't.
    public static IReadOnlyList<BossDebuffOption> For(BossDebuffSetup? setup, IEnumerable<BossDebuffSpell> known,
        int spellImmunity)
    {
        ArgumentNullException.ThrowIfNull(known);
        List<BossDebuffOption> list = new();
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        foreach (BossDebuffSpell spell in known)
        {
            if (!seen.Add(spell.Code)) continue;
            list.Add(new BossDebuffOption(spell, SlotFor(setup, spell.Code)?.Enabled ?? true, spell.WhyItCantLand(spellImmunity)));
        }
        return list.OrderBy(o => o.Blocked is not null).ThenByDescending(o => o.Spell.Lasts).ToList();
    }

    // The debuffs the cycle and the keep-up cast on the boss.
    public static IReadOnlyList<BossDebuffSpell> UsedOn(BossDebuffSetup? setup, IEnumerable<BossDebuffSpell> known,
        int spellImmunity) =>
        For(setup, known, spellImmunity).Where(o => o.Used).Select(o => o.Spell).ToList();

    public static BossDebuffSlot? SlotFor(BossDebuffSetup? setup, string code) =>
        setup?.Debuffs.FirstOrDefault(d => string.Equals(d.Spell.Trim(), code.Trim(), StringComparison.OrdinalIgnoreCase));
}
