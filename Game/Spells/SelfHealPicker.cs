using MudPlay.Game.Health;
using MudPlay.Models.Profile;

namespace MudPlay.Game.Spells;

// The pools and lookups one self-heal decision reads. HealHpTrigger resolves a
// heal trigger (per HpThresholdMode) to an absolute HP; Affordable says
// whether the pool covers a spell (an unknown cost never blocks); HotDue says whether
// a heal over time slot of ours is due for a cast (past its cooldown, or not running on
// us when it has none, and castable on us);
// MajorHotRunning whether a Major heal over time (ours or the party's) is ticking on
// us; PartyHotFirst whether the party's AoE heal over time of that band (true: Major)
// is due this pass and lands on us, so ours waits for it.
public readonly record struct SelfHealInputs(
    int Hp, int MaxHp, int Ma, int MaxMa, bool InCombat, bool Resting,
    Func<ThresholdMode, int, int> HealHpTrigger,
    Func<string, bool> Affordable,
    Func<HealOverTimeSlot, string, bool> HotDue,
    bool MajorHotRunning = false,
    Func<bool, bool>? PartyHotFirst = null);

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
        int directLine = s.HealHpTrigger(healing.HpThresholdMode, healing.MajorHealCombatTrigger);
        int hotLine = MajorHotLine(healing, s);
        if (s.Hp > directLine && s.Hp > hotLine) return null;
        // The party's Major AoE heal over time goes first; ours is cast next pass.
        if (s.PartyHotFirst?.Invoke(true) == true) return null;
        // The Major heal over time goes ahead of the direct heal under its own line, once
        // per cooldown (user, 2026-12-26); one we can't pay for leaves the round to the
        // direct heal.
        if (s.Hp <= hotLine
            && !string.IsNullOrWhiteSpace(healing.MajorHealOverTimeSpell)
            && s.HotDue(HealOverTimeSlot.MajorSelf, healing.MajorHealOverTimeSpell)
            && s.Affordable(healing.MajorHealOverTimeSpell))
            return healing.MajorHealOverTimeSpell;
        if (s.Hp > directLine) return null;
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
        int directLine = s.HealHpTrigger(healing.HpThresholdMode, triggerValue);
        int hotLine = s.HealHpTrigger(healing.HpThresholdMode, healing.MinorHealOverTimeTrigger ?? triggerValue);
        if (s.Hp > directLine && s.Hp > hotLine) return null;

        // Out of combat only while Resting says so — don't cast mid-walk between
        // rooms. The caller folds in the cases that count as resting (meditating,
        // standing idle, a rest owed in a room that hurts, following a party leader).
        if (!s.InCombat && !s.Resting) return null;

        // The Minor heal over time (regeneration / rejuvinating field) goes FIRST under its
        // own line: once it's ticking it restores far more per mana than repeated instant
        // heals. It's cast only while HP sits above the major-heal trigger (that band is
        // the Major heals'), only once per cooldown (HotDue),
        // and never over a running Major heal over time, which covers the minor band
        // (user, 2026-12-26): a running one falls through to the direct minor heal.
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

        // The party's Minor AoE heal over time goes first; ours is cast next pass.
        if (s.Hp > majorTrigger && s.PartyHotFirst?.Invoke(false) == true) return null;

        if (s.Hp > majorTrigger
            && s.Hp <= hotLine
            && !s.MajorHotRunning
            && !string.IsNullOrWhiteSpace(healing.HpRegenSpell)
            && s.HotDue(HealOverTimeSlot.MinorSelf, healing.HpRegenSpell))
            return healing.HpRegenSpell;
        if (s.Hp > directLine) return null;

        if (!string.IsNullOrWhiteSpace(healing.MinorHealSpell)) return healing.MinorHealSpell;
        // Heal while resting if below still heals with only a Major heal set; in a fight
        // the minor band stays the Minor heal's alone.
        return !s.InCombat && !string.IsNullOrWhiteSpace(healing.MajorHealSpell) ? healing.MajorHealSpell : null;
    }

    // The Major heal over time's own line, which follows the major heal's until it's set.
    private static int MajorHotLine(HealingSettings healing, in SelfHealInputs s) =>
        s.HealHpTrigger(healing.HpThresholdMode, healing.MajorHealOverTimeTrigger ?? healing.MajorHealCombatTrigger);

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
