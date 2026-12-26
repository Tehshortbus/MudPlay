namespace MudPlay.Models.Profile;

// A settings group (one header in Settings) that a combat profile can carry. Each
// can be marked shared instead (CombatProfileSettings.SharedGroups): one value for
// the whole character, the same under every combat profile. Stored by name, so
// don't rename members.
public enum CombatProfileGroup
{
    // Combat tab
    ActionOrder,
    WeaponsAndCommands,
    Backstab,
    RoomThresholds,
    SpellCombat,
    // Health tab
    HealthHp,
    HealthMana,
    RestingOptions,
    EmergencyEscape,
    RestingCommands,
    // Spells tab
    SpellPriority,
    // LEGACY: the self-heal spells moved to the Party & Healing window (SelfHealing);
    // kept so stored group sets still load and migrate.
    HealingRegen,
    // LEGACY: bless timing moved onto each buff slot; kept so stored group sets still load.
    BlessTiming,
    // Party & Healing window (PartyHealing kept its name from the Party tab)
    PartyHealing,
    // LEGACY: party bless timing moved onto each buff slot too; kept as BlessTiming is.
    PartyBless,
    // Party & Healing window: healing yourself (the heal triggers, the mana floors and
    // the self-heal spells) and the frame-click spells.
    SelfHealing,
    FrameClickHealing,
}
