using MudPlay.Game.Health;
using MudPlay.Models.Profile;

namespace MudPlay.Game.Spells;

// The pools and lookups one self-heal decision reads. HealHpTrigger resolves a
// heal trigger (per HpThresholdMode) to an absolute HP; Affordable says
// whether the pool covers a spell (an unknown cost never blocks); HpRegenRecastDue
// says whether the HP-regen HoT slot is due for a recast.
public readonly record struct SelfHealInputs(
    int Hp, int MaxHp, int Ma, int MaxMa, bool InCombat, bool Resting,
    Func<ThresholdMode, int, int> HealHpTrigger,
    Func<string, bool> Affordable,
    Func<string, bool> HpRegenRecastDue);

// Which self-heal tier is due, and with which spell — the Emergency / Major / Minor
// picks CastingDirector ranks against the rest of the between-round queue. Pure:
// the HP triggers come resolved through SelfHealInputs.HealHpTrigger, so a caller
// gets the live thresholds only by resolving them on the same Default-gear basis
// (RestThresholds.ResolveValue).
public static class SelfHealPicker
{
    // Last-resort self-save. Deliberately does NOT gate on ManaClearsHealFloor
    // (unlike Major/Minor below) — an emergency spends whatever mana is left
    // rather than conserving the pool for a "later" that might not come, and it
    // fires in ANY state (combat, resting, mid-walk), not just combat/rest like
    // Minor's own position gate. Falls back Emergency → Major → Minor so a
    // player who's only configured the older two tiers still gets a life-threat
    // save at the new, lower trigger once they set EmergencyHealTrigger.
    public static string? Emergency(HealingSettings healing, in SelfHealInputs s)
    {
        if (s.MaxHp <= 0) return null;
        if (s.Hp > s.HealHpTrigger(healing.HpThresholdMode, healing.EmergencyHealTrigger)) return null;
        if (!string.IsNullOrWhiteSpace(healing.EmergencyHealSpell)) return healing.EmergencyHealSpell;
        if (!string.IsNullOrWhiteSpace(healing.MajorHealSpell)) return healing.MajorHealSpell;
        return healing.MinorHealSpell;
    }

    public static string? Major(HealingSettings healing, in SelfHealInputs s)
    {
        if (s.MaxHp <= 0) return null;
        if (!ManaClearsHealFloor(healing, s)) return null;
        if (s.Hp > s.HealHpTrigger(healing.HpThresholdMode, healing.MajorHealCombatTrigger)) return null;
        // Fall back to minor when the user hasn't configured a major
        // — better to fire something than skip the life-threat path.
        return !string.IsNullOrWhiteSpace(healing.MajorHealSpell)
            ? healing.MajorHealSpell
            : healing.MinorHealSpell;
    }

    public static string? Minor(HealingSettings healing, in SelfHealInputs s)
    {
        if (s.MaxHp <= 0) return null;
        if (!ManaClearsHealFloor(healing, s)) return null;

        // Use the in-combat trigger while engaged, the rest-time
        // trigger otherwise (matches the user's two-threshold mental
        // model from the Party & Healing window).
        int triggerValue = s.InCombat ? healing.MinorHealCombatTrigger : healing.HealRestTrigger;
        if (s.Hp > s.HealHpTrigger(healing.HpThresholdMode, triggerValue)) return null;

        // Out of combat only while Resting says so — don't cast mid-walk between
        // rooms. The caller folds in the cases that count as resting (meditating,
        // standing idle, a rest owed in a room that hurts, following a party leader).
        if (!s.InCombat && !s.Resting) return null;

        // Prefer an HP-regen HoT (regeneration / rejuvinating field) over the
        // single-target heal: once it's ticking it restores far more per mana
        // than repeated instant heals, so cast it FIRST when the minor-heal
        // trigger trips. Two gates keep it safe:
        //  • It's only substituted while HP sits ABOVE the major-heal trigger —
        //    inside the life-threat band we want the instant top-up, never a
        //    slow HoT that heals a round later.
        //  • HpRegenRecastDue is false once the HoT is confirmed active with
        //    remaining duration, so a running HoT falls through to the instant
        //    single-target heal for the immediate top-up while it ticks.
        int majorTrigger = s.HealHpTrigger(healing.HpThresholdMode, healing.MajorHealCombatTrigger);

        // Two exclusive bands. Once HP falls into the major-heal band, yield to
        // Major instead of firing minor again. Minor is walked BEFORE major
        // (lower priority int by default), and without this lower bound minor
        // matched the whole Hp<=minorTrigger range and fired even at single-digit
        // HP — major was dead code in combat and the player died (report
        // paradigm-20260819-121247: minor cast at 13/142 HP with mana to spare).
        // Yield only when a major spell is configured AND affordable, so a
        // mana-starved caster still falls back to the cheaper minor heal rather
        // than healing nothing.
        if (s.Hp <= majorTrigger
            && !string.IsNullOrWhiteSpace(healing.MajorHealSpell)
            && s.Affordable(healing.MajorHealSpell))
            return null;

        if (s.Hp > majorTrigger
            && !string.IsNullOrWhiteSpace(healing.HpRegenSpell)
            && s.HpRegenRecastDue(healing.HpRegenSpell))
            return healing.HpRegenSpell;

        if (!string.IsNullOrWhiteSpace(healing.MinorHealSpell)) return healing.MinorHealSpell;
        // Heal while resting if below still heals with only a Major heal set; in a fight
        // the minor band stays the Minor heal's alone.
        return !s.InCombat && !string.IsNullOrWhiteSpace(healing.MajorHealSpell) ? healing.MajorHealSpell : null;
    }

    // Mana-floor gate for self heals out of combat: resting or idle, a heal goes out
    // only with the pool at or above HealIfAboveMaResting, so a low pool regenerates
    // instead of being drained on heals. In a fight there is no floor: a due heal
    // always goes out (user, 2026-12-26). A floor of 0 disables the gate. An unknown pool (MaxMa 0, percentage mode)
    // resolves to 0, so a heal is never blocked before prompt data loads.
    public static bool ManaClearsHealFloor(HealingSettings healing, in SelfHealInputs s)
    {
        if (s.InCombat) return true;
        int floorValue = healing.HealIfAboveMaResting;
        if (floorValue <= 0) return true;
        return s.Ma >= PoolThreshold.Resolve(healing.MaThresholdMode, floorValue, s.MaxMa);
    }
}
