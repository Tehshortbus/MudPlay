using MudPlay.Services;

namespace MudPlay.Models.Profile;

// Per-character "Health" settings — drives Game.Health.HealthManager passive
// HP / MA threshold behavior: rest, meditate, run, hang. Stored as the "Health"
// entry in CharacterProfile.Settings.
//
// HealthManager asserts HealthRecovery / ManaRecovery gates on
// Game.Map.MovementCoordinator when the live HP/MA crosses the configured
// trigger; clears the gate once recovery passes the "rest until" target.
//
// Healing (which heal to cast and when) lives on HealingSettings, edited in the
// Party & Healing window.
public sealed class HealthSettings
{
    // ----- HP -------------------------------------------------------

    // How RestMaxHp / RestIfBelowHp / RunIfBelowHp / HangIfBelowHp are read at
    // engine time. Default Percentage.
    public ThresholdMode HpThresholdMode { get; set; } = ThresholdMode.Percentage;

    // Stop resting once HP reaches this value (per HpThresholdMode). Default 95 (%).
    [SettingRange(0, 100_000)]
    public int RestMaxHp { get; set; } = 95;

    // Assert HealthRecovery gate when HP falls below this value. Default 60 (%).
    [SettingRange(0, 100_000)]
    public int RestIfBelowHp { get; set; } = 60;

    // Trigger flee behavior when HP falls below this value. 0 disables the
    // HP flee entirely (never run on HP). Default 20 (%).
    [SettingRange(0, 100_000)]
    public int RunIfBelowHp { get; set; } = 20;

    // Drop the connection when HP falls below this emergency threshold. Default 5 (%).
    // A point on one continuous HP scale (per HpThresholdMode): from 100 %/max down
    // through 0 into the negatives — HP% goes negative while bleeding out, as the
    // game's par display shows. It may go negative in either mode, down to the
    // realm's death floor (RealmProfile.PlayerDiesAtHp), letting the player set the
    // hangup deep in the bleeding-out band, closer to death. There is no zero
    // sentinel: turning the auto-hangup off is GeneralSettings.DisableHangups.
    [SettingRange(-999, 100_000)]
    public int HangIfBelowHp { get; set; } = 5;

    // "Sys goto wimpy instead of hanging": when set, the emergency low-HP escape
    // that would normally drop the carrier (HangIfBelowHp, see above) instead breaks
    // active combat and fires `sys goto <SysGotoWimpyLocation>` to flee to safety.
    // Only meaningful when the active BBS grants the Sysop goto power and the named
    // location is in that BBS's Sys Goto table — otherwise the engine falls back to
    // the normal hangup. Gated at the same point as the hangup, so
    // GeneralSettings.DisableHangups (never auto-drop) suppresses this too. Default
    // false.
    public bool SysGotoWimpyInsteadOfHanging { get; set; }

    // The Sys Goto location keyword the wimpy escape jumps to (a Name from the active
    // BBS's SysopGotos table). Empty = unset (the escape can't fire, falls back to
    // hangup). Default empty.
    public string SysGotoWimpyLocation { get; set; } = string.Empty;

    // ----- LEGACY heal-spell thresholds -------------------------------
    // Moved to HealingSettings (the Party & Healing window). Only the one-time
    // healing migration reads these; nothing else does.

    // Cast the rest-time heal spell (SpellsSettings.MinorHealSpell) during a
    // rest cycle when HP drops below this value. Default 80 (%).
    [SettingRange(0, 100_000)]
    public int HealRestTrigger { get; set; } = 80;

    // Cast SpellsSettings.MinorHealSpell during combat when HP drops below this
    // value. Default 70 (%).
    [SettingRange(0, 100_000)]
    public int MinorHealCombatTrigger { get; set; } = 70;

    // Cast SpellsSettings.MajorHealSpell during combat when HP drops below this
    // value. Default 40 (%).
    [SettingRange(0, 100_000)]
    public int MajorHealCombatTrigger { get; set; } = 40;

    // Cast SpellsSettings.EmergencyHealSpell — falling back to Major then Minor
    // when unset — the instant HP drops to or below this value, in ANY state
    // (combat, resting, mid-walk). Unlike every other heal tier, this one
    // ignores HealIfAboveMaCombat/Resting (see CastingDirector.PickEmergencySelfHeal):
    // an emergency spends whatever mana is left rather than conserving the pool
    // for later — there might not BE a later. Default 20 (%).
    [SettingRange(0, 100_000)]
    public int EmergencyHealTrigger { get; set; } = 20;

    // ----- MA / Kai -------------------------------------------------

    // How RestMaxMa / RestIfBelowMa / RunIfBelowMa / BlessIfAboveMa are read at
    // engine time. Default Percentage.
    public ThresholdMode MaThresholdMode { get; set; } = ThresholdMode.Percentage;

    // Stop resting (caster pool) once MA reaches this value. Default 95 (%).
    [SettingRange(0, 100_000)]
    public int RestMaxMa { get; set; } = 95;

    // Assert ManaRecovery gate when MA falls below this value. Default 30 (%).
    [SettingRange(0, 100_000)]
    public int RestIfBelowMa { get; set; } = 30;

    // Trigger flee behavior when the caster pool drops below this. 0 disables
    // the MA flee entirely (never run on mana). Default 10 (%).
    [SettingRange(0, 100_000)]
    public int RunIfBelowMa { get; set; } = 10;

    // LEGACY: the one mana floor every buff shared. Each buff slot carries its own
    // now (BuffSlot.BlessIfAboveMa); profile schema 5 copied this value onto the
    // slots that existed then. Kept so an older profile still loads and migrates,
    // and its default stays the 70 those profiles were playing with.
    [SettingRange(0, 100_000)]
    public int BlessIfAboveMa { get; set; } = 70;

    // LEGACY, moved to HealingSettings like the thresholds above.
    // Mana-floor for heal spells while resting / idle (out of combat):
    // CastingDirector only casts a heal when the caster pool sits at or above
    // this value (per MaThresholdMode), so a low pool regenerates instead of
    // being drained on heals. 0 disables the gate. Default 50 (%).
    [SettingRange(0, 100_000)]
    public int HealIfAboveMaResting { get; set; } = 50;

    // Mana-floor for heal spells while in combat — same meaning as
    // HealIfAboveMaResting but applied during combat, where survival usually
    // outweighs mana conservation. 0 disables the gate (always heal). Default 0.
    [SettingRange(0, 100_000)]
    public int HealIfAboveMaCombat { get; set; }

    // ----- Resting Options ------------------------------------------

    // Use the class-specific meditate command on classes that have it. Default false.
    public bool UseMeditateAbility { get; set; }

    // Sit and meditate first when both HP and MA are low. Default false (rest
    // covers both).
    public bool MeditateBeforeResting { get; set; }

    // Rest while hidden/sneaking without leaving stealth, on classes that have the
    // ShadowRest ability (Paradigm; game-data code 1103). When on, a solo, stealthed
    // ShadowRest character rests in place even with a monster in the room — the game
    // keeps it un-attacked while stealthed. Inert on classes without the ability.
    // Default false.
    public bool UtilizeShadowRest { get; set; }

    // ----- Resting commands -----------------------------------------

    // Sent right before rest / meditate. ^M and ; are both treated as carriage
    // returns so multiple commands can be chained. Default empty.
    public string PreRestCommand { get; set; } = string.Empty;

    // Sent right after standing up from rest / meditate. Same chaining rules as
    // PreRestCommand. Default empty.
    public string PostRestCommand { get; set; } = string.Empty;

    // Deep copy — every field is a value type or immutable string, so a member-wise
    // copy is a full clone. A combat profile snapshots the whole Health tab this way
    // (CombatSpellProfile.Health), and the manager writes a fresh clone into the live
    // Settings["Health"] on switch so the stored profile never shares a reference.
    public HealthSettings Clone() => new()
    {
        HpThresholdMode = HpThresholdMode,
        RestMaxHp = RestMaxHp,
        RestIfBelowHp = RestIfBelowHp,
        RunIfBelowHp = RunIfBelowHp,
        HangIfBelowHp = HangIfBelowHp,
        SysGotoWimpyInsteadOfHanging = SysGotoWimpyInsteadOfHanging,
        SysGotoWimpyLocation = SysGotoWimpyLocation,
        HealRestTrigger = HealRestTrigger,
        MinorHealCombatTrigger = MinorHealCombatTrigger,
        MajorHealCombatTrigger = MajorHealCombatTrigger,
        EmergencyHealTrigger = EmergencyHealTrigger,
        MaThresholdMode = MaThresholdMode,
        RestMaxMa = RestMaxMa,
        RestIfBelowMa = RestIfBelowMa,
        RunIfBelowMa = RunIfBelowMa,
        BlessIfAboveMa = BlessIfAboveMa,
        HealIfAboveMaResting = HealIfAboveMaResting,
        HealIfAboveMaCombat = HealIfAboveMaCombat,
        UseMeditateAbility = UseMeditateAbility,
        MeditateBeforeResting = MeditateBeforeResting,
        UtilizeShadowRest = UtilizeShadowRest,
        PreRestCommand = PreRestCommand,
        PostRestCommand = PostRestCommand,
    };
}
