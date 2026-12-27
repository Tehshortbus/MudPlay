using System.Collections.Generic;
using MudPlay.Models.Profile;

namespace MudPlay.Services;

// The one-time move of every healing setting off the Health, Spells and Party
// sections (and each combat profile's copies of them) into HealingSettings. The
// values come across exactly as they were, so nothing heals differently after the
// update. The old fields stay where they are, unread.
public static class HealingMigration
{
    // The live section, from the character's stored Health / Spells / Party sections.
    public static HealingSettings FromSections(HealthSettings health, SpellsSettings spells, PartySettings party)
    {
        ArgumentNullException.ThrowIfNull(health);
        ArgumentNullException.ThrowIfNull(spells);
        ArgumentNullException.ThrowIfNull(party);
        HealingSettings h = Thresholds(health);
        h.MinorHealSpell = spells.MinorHealSpell;
        h.MajorHealSpell = spells.MajorHealSpell;
        h.EmergencyHealSpell = spells.EmergencyHealSpell;
        h.HpRegenSpell = spells.HpRegenSpell;
        h.MinorPartyHealSpell = party.MinorPartyHealSpell;
        h.MinorPartyHealAoeSpell = party.MinorPartyHealAoeSpell;
        h.MajorPartyHealSpell = party.MajorPartyHealSpell;
        h.MajorPartyHealAoeSpell = party.MajorPartyHealAoeSpell;
        h.PartyHealOverTimeSpell = party.PartyHealOverTimeSpell;
        h.MinorHealMemberThresholdPercent = party.MinorHealMemberThresholdPercent;
        h.MajorHealMemberThresholdPercent = party.MajorHealMemberThresholdPercent;
        h.AoeMinMembers = party.AoeMinMembers;
        h.RequestHealChannel = party.RequestHealChannel;
        h.AnswerOutsideHealRequests = party.AnswerOutsideHealRequests;
        h.CureHoldsSpell = spells.CureHoldsSpell;
        h.CurePoisonSpell = spells.CurePoisonSpell;
        h.CureDiseaseSpell = spells.CureDiseaseSpell;
        h.CureMajorDiseaseSpell = spells.CureMajorDiseaseSpell;
        h.CureBlindnessSpell = spells.CureBlindnessSpell;
        h.CureHoldsAfterCombat = spells.CureHoldsAfterCombat;
        h.CurePoisonAfterCombat = spells.CurePoisonAfterCombat;
        h.CureDiseaseAfterCombat = spells.CureDiseaseAfterCombat;
        h.CureMajorDiseaseAfterCombat = spells.CureDiseaseAfterCombat;
        h.CureBlindnessAfterCombat = spells.CureBlindnessAfterCombat;
        return h;
    }

    // A combat profile's healing, from its own copies of the old fields.
    public static CombatProfileHealing FromProfile(CombatSpellProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        HealingSettings h = Thresholds(profile.Health);
        h.MinorHealSpell = profile.Spells.MinorHealSpell;
        h.MajorHealSpell = profile.Spells.MajorHealSpell;
        h.EmergencyHealSpell = profile.Spells.EmergencyHealSpell;
        h.HpRegenSpell = profile.Spells.HpRegenSpell;
        CombatProfileParty party = profile.Party;
        h.MinorPartyHealSpell = party.MinorPartyHealSpell;
        h.MinorPartyHealAoeSpell = party.MinorPartyHealAoeSpell;
        h.MajorPartyHealSpell = party.MajorPartyHealSpell;
        h.MajorPartyHealAoeSpell = party.MajorPartyHealAoeSpell;
        h.PartyHealOverTimeSpell = party.PartyHealOverTimeSpell;
        h.MinorHealMemberThresholdPercent = party.MinorHealMemberThresholdPercent;
        h.MajorHealMemberThresholdPercent = party.MajorHealMemberThresholdPercent;
        h.AoeMinMembers = party.AoeMinMembers;
        CombatProfileHealing result = new();
        result.CaptureFrom(h);
        return result;
    }

    // Healing yourself is shared by every profile only when everything it came from
    // was: the Health HP and mana groups and the old Spells-tab healing group. Any one
    // of them per profile means the profiles may hold different values, which must
    // stay theirs. The old Spells-tab group is dropped from the set.
    public static List<CombatProfileGroup>? SharedGroups(IReadOnlyCollection<CombatProfileGroup>? shared)
    {
        if (shared is null || shared.Count == 0) return null;
        List<CombatProfileGroup> result = new(shared);
        bool selfShared = result.Contains(CombatProfileGroup.HealthHp)
            && result.Contains(CombatProfileGroup.HealthMana)
            && result.Contains(CombatProfileGroup.HealingRegen);
        result.Remove(CombatProfileGroup.HealingRegen);
        if (selfShared && !result.Contains(CombatProfileGroup.SelfHealing))
            result.Add(CombatProfileGroup.SelfHealing);
        result.Sort();
        return result.Count > 0 ? result : null;
    }

    private static HealingSettings Thresholds(HealthSettings health) => new()
    {
        HpThresholdMode = health.HpThresholdMode,
        HealRestTrigger = health.HealRestTrigger,
        MinorHealCombatTrigger = health.MinorHealCombatTrigger,
        MajorHealCombatTrigger = health.MajorHealCombatTrigger,
        EmergencyHealTrigger = health.EmergencyHealTrigger,
        MaThresholdMode = health.MaThresholdMode,
        HealIfAboveMaResting = health.HealIfAboveMaResting,
    };
}
