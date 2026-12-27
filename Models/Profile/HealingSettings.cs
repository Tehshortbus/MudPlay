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
    // is at or below this, in any state, ignoring the mana floor below: an
    // emergency spends whatever mana is left (CastingDirector.PickEmergencySelfHeal).
    [SettingRange(0, 100_000)]
    public int EmergencyHealTrigger { get; set; } = 20;

    // How the mana floor below is read.
    public ThresholdMode MaThresholdMode { get; set; } = ThresholdMode.Percentage;

    // A heal goes out while resting / idle only with mana at or above this, so a low
    // pool regenerates instead of draining on heals. 0 turns the floor off. Combat heals
    // have no floor: in a fight a due heal always goes out (user, 2026-12-26).
    [SettingRange(0, 100_000)]
    public int HealIfAboveMaResting { get; set; } = 50;

    public string? MinorHealSpell { get; set; }
    public string? MajorHealSpell { get; set; }
    public string? EmergencyHealSpell { get; set; }

    // Heals over time on ourselves, one per band: cast ahead of that band's direct heal
    // while it isn't running, then the direct heal tops up while it ticks. The Minor
    // one (the window's Minor heal over time) keeps its old field name, so saved
    // profiles read it unchanged.
    public string? HpRegenSpell { get; set; }
    public string? MajorHealOverTimeSpell { get; set; }

    // Each one's own line (HpThresholdMode, as the direct heals') and recast cooldown in
    // seconds, counted from when it's seen to land. A null line follows the band's direct
    // heal line; a null cooldown is the spell's duration: not cast again while it runs.
    public int? MinorHealOverTimeTrigger { get; set; }
    public int? MajorHealOverTimeTrigger { get; set; }
    public int? MinorHealOverTimeCooldownSec { get; set; }
    public int? MajorHealOverTimeCooldownSec { get; set; }

    // ----- Healing the party -----------------------------------------

    // Single-target heal on a member below MinorHealMemberThresholdPercent.
    public string? MinorPartyHealSpell { get; set; }

    // Group heal when AoeMinMembers or more members are below MinorHealMemberThresholdPercent.
    public string? MinorPartyHealAoeSpell { get; set; }

    public string? MajorPartyHealSpell { get; set; }
    public string? MajorPartyHealAoeSpell { get; set; }

    // Heals over time on members, cast ahead of the band's direct heal while they aren't
    // already running: single target on the lowest member under the band's line, the
    // AoE one when AoeMinMembers are under it. The Minor single one keeps its old name.
    public string? PartyHealOverTimeSpell { get; set; }
    public string? MinorPartyHealOverTimeAoeSpell { get; set; }
    public string? MajorPartyHealOverTimeSpell { get; set; }
    public string? MajorPartyHealOverTimeAoeSpell { get; set; }

    // Each one's own member HP % line (null: the band's member line) and recast cooldown
    // in seconds from when it lands (null: the spell's duration). A single-target one's
    // cooldown runs per member.
    public int? MinorPartyHealOverTimeMemberPercent { get; set; }
    public int? MinorPartyHealOverTimeAoeMemberPercent { get; set; }
    public int? MajorPartyHealOverTimeMemberPercent { get; set; }
    public int? MajorPartyHealOverTimeAoeMemberPercent { get; set; }
    public int? MinorPartyHealOverTimeCooldownSec { get; set; }
    public int? MinorPartyHealOverTimeAoeCooldownSec { get; set; }
    public int? MajorPartyHealOverTimeCooldownSec { get; set; }
    public int? MajorPartyHealOverTimeAoeCooldownSec { get; set; }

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
    // between-round cast stays free for healing. Each disease cure has its own.
    public bool CureHoldsAfterCombat { get; set; }
    public bool CurePoisonAfterCombat { get; set; }
    public bool CureDiseaseAfterCombat { get; set; }
    public bool CureMajorDiseaseAfterCombat { get; set; }
    public bool CureBlindnessAfterCombat { get; set; }

    // Every field is a value type or a string, so a member-wise copy is a full clone.
    public HealingSettings Clone() => (HealingSettings)MemberwiseClone();
}
