using MudPlay.Services;

namespace MudPlay.Models.Profile;

// Every healing setting the character has, for itself and its party: the self-heal
// spells and the HP they're cast under, the mana they leave, the party heals, the
// spells a click on a party frame casts, @heal requests, and the cures. Stored as
// the "Healing" entry in CharacterProfile.Settings and edited live in the Party &
// Healing window only; the Settings window never writes it, so the two can't
// overwrite each other's edits.
//
// A combat profile carries the self, party and click fields (CombatProfileHealing);
// the cures and the @heal request fields stay one per character.
public sealed class HealingSettings
{
    // ----- Healing yourself ------------------------------------------

    // How the four HP triggers below are read: percent of max HP or raw HP.
    public ThresholdMode HpThresholdMode { get; set; } = ThresholdMode.Percentage;

    // The rest-time heal: MinorHealSpell, cast while resting when HP is below this.
    [SettingRange(0, 100_000)]
    public int HealRestTrigger { get; set; } = 80;

    // MinorHealSpell in combat when HP is below this.
    [SettingRange(0, 100_000)]
    public int MinorHealCombatTrigger { get; set; } = 70;

    // MajorHealSpell in combat when HP is below this.
    [SettingRange(0, 100_000)]
    public int MajorHealCombatTrigger { get; set; } = 40;

    // EmergencyHealSpell (falling back to Major then Minor when unset) the moment HP
    // is at or below this, in any state, ignoring the mana floors below: an
    // emergency spends whatever mana is left (CastingDirector.PickEmergencySelfHeal).
    [SettingRange(0, 100_000)]
    public int EmergencyHealTrigger { get; set; } = 20;

    // How the two mana floors below are read.
    public ThresholdMode MaThresholdMode { get; set; } = ThresholdMode.Percentage;

    // A heal goes out while resting / idle only with mana at or above this, so a low
    // pool regenerates instead of draining on heals. 0 turns the floor off.
    [SettingRange(0, 100_000)]
    public int HealIfAboveMaResting { get; set; } = 50;

    // The same floor in combat, where staying alive usually outweighs saving mana.
    [SettingRange(0, 100_000)]
    public int HealIfAboveMaCombat { get; set; }

    public string? MinorHealSpell { get; set; }
    public string? MajorHealSpell { get; set; }
    public string? EmergencyHealSpell { get; set; }

    // A heal over time on ourselves, cast ahead of the minor heal when the minor
    // threshold trips, unless HP is already in life-threat range or it's still ticking.
    public string? HpRegenSpell { get; set; }

    // ----- Healing the party -----------------------------------------

    // Single-target heal on a member below MinorHealMemberThresholdPercent.
    public string? MinorPartyHealSpell { get; set; }

    // Group heal when AoeMinMembers or more members are below MinorHealMemberThresholdPercent.
    public string? MinorPartyHealAoeSpell { get; set; }

    public string? MajorPartyHealSpell { get; set; }
    public string? MajorPartyHealAoeSpell { get; set; }

    // Heal over time cast on a member under MinorHealMemberThresholdPercent ahead of
    // the single-target heal, while it isn't already running on them.
    public string? PartyHealOverTimeSpell { get; set; }

    [SettingRange(0, 100)]
    public int MinorHealMemberThresholdPercent { get; set; } = 70;

    [SettingRange(0, 100)]
    public int MajorHealMemberThresholdPercent { get; set; } = 40;

    // How many members must be below a threshold before the group heal replaces the
    // single-target one.
    [SettingRange(2, 6)]
    public int AoeMinMembers { get; set; } = 2;

    // The channel a following member asks for a heal on (`@heal`) when its HP reaches
    // Settings → Health's Run if below, in place of running.
    public HealRequestChannel RequestHealChannel { get; set; } = HealRequestChannel.Say;

    // Answer an @heal heard on gangpath or the broadcast channel from a player outside
    // the party, once no one in the party needs a heal.
    public bool AnswerOutsideHealRequests { get; set; } = true;

    // ----- Frame click healing ---------------------------------------

    // The spell a left / right click on a party frame casts on that player, as the
    // next between-round cast. Blank: that click does nothing.
    public string? LeftClickSpell { get; set; }
    public string? RightClickSpell { get; set; }

    // ----- Cures -----------------------------------------------------

    public string? CureHoldsSpell { get; set; }
    public string? CurePoisonSpell { get; set; }
    public string? CureDiseaseSpell { get; set; }

    // A second disease cure, for a realm with two: each removes its own diseases, so
    // the one cast is picked from the disease's line (DiseaseCureChoice).
    public string? CureMajorDiseaseSpell { get; set; }

    public string? CureBlindnessSpell { get; set; }

    // Hold this cure until no monster is left to fight, so the round's one
    // between-round cast stays free for healing. Cure disease's covers both disease cures.
    public bool CureHoldsAfterCombat { get; set; }
    public bool CurePoisonAfterCombat { get; set; }
    public bool CureDiseaseAfterCombat { get; set; }
    public bool CureBlindnessAfterCombat { get; set; }

    // Every field is a value type or a string, so a member-wise copy is a full clone.
    public HealingSettings Clone() => (HealingSettings)MemberwiseClone();
}
