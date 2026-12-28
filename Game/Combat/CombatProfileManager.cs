using System;
using System.Collections.Generic;
using MudPlay.Game.Inventory;
using MudPlay.Models.Profile;
using MudPlay.Services;

namespace MudPlay.Game.Combat;

// Owns the character's combat profiles (CharacterProfile.CombatProfiles): the
// named list, which one is active, and the CRUD + quick-swap operations. A profile
// is a full combat posture — the Combat tab's spell slots + attack verbs + room
// thresholds, the whole Health tab, and the primary/alternate weapons — so a
// switch reconfigures all of it at once:
//   - Combat section (Settings["Combat"]): overlay the profile's spell/verb/room
//     fields, which the engine re-reads each round.
//   - Health section (Settings["Health"]): write a clone of the profile's Health.
//   - Weapons: write the profile's four weapon names into the Workshop Default
//     gear set, the live surface EquipmentWeaponSync + AutoEquipCoordinator read.
//   - Spells section: the profile's Spells-tab subset (the between-round order).
//   - Healing section (Settings["Healing"]): the profile's healing subset. The
//     Party & Healing window edits it live through EditHealing.
// Targeting stays shared. Any group can be taken out of profiles
// (CombatProfileSettings.SharedGroups): every profile then holds the same copy of it,
// so the switch — which applies the whole profile — leaves it as it was.
//
// The ACTIVE profile's weapons *are* the Default-set weapon slots, so a Workshop
// edit made while a profile is active is snapshotted back into that profile on the
// switch away from it (CaptureDefaultWeapons) before the incoming profile's weapons
// overwrite the set — giving two-way sync with no separate Workshop hook.
//
// Invariant: there is always at least one profile, and the active profile's fields
// mirror the live sections (both change only on the Combat tab's Save or a switch
// here). Fires Changed on any list / active change so the Settings chips and
// toolbar buttons refresh.
public sealed class CombatProfileManager : IHealingEditor
{
    private readonly Func<CharacterProfile?> _profile;
    private readonly Func<CombatSettings> _readCombat;
    private readonly Action<CombatSettings> _writeCombat;   // serialize Settings["Combat"] + Save
    private readonly Func<HealthSettings> _readHealth;
    private readonly Action<HealthSettings> _writeHealth;   // serialize Settings["Health"] + Save
    private readonly Func<SpellsSettings> _readSpells;
    private readonly Action<SpellsSettings> _writeSpells;   // serialize Settings["Spells"] + Save
    private readonly Func<EquipmentSettings?> _equipment;   // the live per-char Equipment blob (mutated in place, persisted by Save)
    private readonly Func<PartySettings>? _readParty;         // the legacy party-healing back-fill only
    private readonly Func<HealingSettings>? _readHealing;
    private readonly Action<HealingSettings>? _writeHealing; // serialize Settings["Healing"] (no Save: callers save)
    private readonly Action _save;                           // Save only (metadata-only changes)
    private readonly LogService? _log;

    public event Action? Changed;

    // A Party & Healing window edit went live, so an open Settings window shows it.
    public event Action? HealingEdited;

    // Late-bound terminal echo — set by MainWindowViewModel to WriteTerminalStatus.
    // Every switch (UI chip / toolbar / Action menu / @profile) reports through it,
    // so the local player always sees which profile is now live and its slots.
    public Action<string>? Announce { get; set; }

    public CombatProfileManager(
        Func<CharacterProfile?> profile,
        Func<CombatSettings> readCombat,
        Action<CombatSettings> writeCombat,
        Func<HealthSettings> readHealth,
        Action<HealthSettings> writeHealth,
        Func<SpellsSettings> readSpells,
        Action<SpellsSettings> writeSpells,
        Func<EquipmentSettings?> equipment,
        Action save,
        LogService? log = null,
        Func<PartySettings>? readParty = null,
        Func<HealingSettings>? readHealing = null,
        Action<HealingSettings>? writeHealing = null)
    {
        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        _readCombat = readCombat ?? throw new ArgumentNullException(nameof(readCombat));
        _writeCombat = writeCombat ?? throw new ArgumentNullException(nameof(writeCombat));
        _readHealth = readHealth ?? throw new ArgumentNullException(nameof(readHealth));
        _writeHealth = writeHealth ?? throw new ArgumentNullException(nameof(writeHealth));
        _readSpells = readSpells ?? throw new ArgumentNullException(nameof(readSpells));
        _writeSpells = writeSpells ?? throw new ArgumentNullException(nameof(writeSpells));
        _equipment = equipment ?? throw new ArgumentNullException(nameof(equipment));
        _save = save ?? throw new ArgumentNullException(nameof(save));
        _log = log;
        _readParty = readParty;
        _readHealing = readHealing;
        _writeHealing = writeHealing;
    }

    // Seed a first profile from the current combat settings when none exist, and
    // repair a stale active pointer. Call on construction and every ProfileLoaded.
    public void EnsureSeeded()
    {
        if (_profile() is not { } p) return;
        CombatProfileSettings store = p.CombatProfiles ??= new CombatProfileSettings();
        bool changed = false;
        // A store older than the full loadout has never held its own heal spells.
        bool healingWasShared = store.Profiles.Count > 0
            && store.SchemaVersion < CombatProfileSettings.FullLoadoutVersion;
        if (store.Profiles.Count == 0)
        {
            CombatSpellProfile seed = CombatSpellProfile.Capture(string.Empty, _readCombat(), _readHealth());
            if (_equipment() is { } eq) EquipmentWeaponSync.CaptureDefaultWeapons(eq, seed);
            seed.Spells.CaptureFrom(_readSpells());
            if (_readHealing is not null) seed.Healing.CaptureFrom(_readHealing());
            store.Profiles.Add(seed);
            store.ActiveId = seed.Id;
            changed = true;
            _log?.Log(LogSeverity.Info, "CombatProfiles",
                "Seeded first combat profile from live combat + health + spell settings and the Default-set weapons");
        }
        else if (IndexOfActive(store) < 0)
        {
            store.ActiveId = store.Profiles[0].Id;
            changed = true;
            _log?.Log(LogSeverity.Info, "CombatProfiles",
                $"Active combat profile pointer was stale; reset to profile 1 of {store.Profiles.Count}");
        }
        if (MigrateToFullLoadout(store)) changed = true;
        if (MigrateActionOrderPerProfile(store)) changed = true;
        if (MigrateRunBlessPartyPerProfile(store)) changed = true;
        if (MigrateHealingSection(store, healingWasShared)) changed = true;
        if (CaptureActiveWeapons(store)) changed = true;
        if (changed) _save();
        Changed?.Invoke();
    }

    // The active profile's weapons ARE the Default set's, so a Workshop edit to that
    // set (Update from live, a row edit) changes them. Copy them back into its stored
    // fields whenever the set is edited, so Settings, the engaged log and a bug report
    // read the weapon actually in use rather than the one from the last switch.
    public void SyncActiveWeaponsFromGear()
    {
        if (Store() is { } s && CaptureActiveWeapons(s)) _save();
    }

    private bool CaptureActiveWeapons(CombatProfileSettings store)
    {
        int i = IndexOfActive(store);
        if (i < 0 || _equipment() is not { } eq || !EquipmentWeaponSync.HasDefaultSet(eq)) return false;
        CombatSpellProfile a = store.Profiles[i];
        var before = (a.NormalWeapon, a.NormalOffHand, a.AlternateWeapon, a.AlternateOffHand);
        EquipmentWeaponSync.CaptureDefaultWeapons(eq, a);
        if (before == (a.NormalWeapon, a.NormalOffHand, a.AlternateWeapon, a.AlternateOffHand)) return false;
        _log?.Log(LogSeverity.Info, "CombatProfiles",
            $"Active profile's weapons updated from the Default gear set: {a.NormalWeapon ?? "(none)"}");
        return true;
    }

    // One-time back-fill for profiles created before the action-order / backstab /
    // kill-all-engaged fields became per-profile: the new fields deserialize to their
    // defaults, which wouldn't match a character whose shared values differed — so the
    // first switch would silently flip them. Seed EVERY profile from the live (previously
    // shared) values once, then stamp the version so a later per-profile edit sticks.
    private bool MigrateActionOrderPerProfile(CombatProfileSettings store)
    {
        if (store.SchemaVersion >= CombatProfileSettings.PerProfileActionOrderVersion) return false;

        CombatSettings live = _readCombat();
        foreach (CombatSpellProfile prof in store.Profiles)
        {
            prof.ActionOrder = live.ActionOrder;
            prof.CycleRoundsPhysical = live.CycleRoundsPhysical;
            prof.CycleRoundsSpell = live.CycleRoundsSpell;
            prof.CycleStartOnSpell = live.CycleStartOnSpell;
            prof.DoBackstab = live.DoBackstab;
            prof.SkipBackstabIfMultiAttack = live.SkipBackstabIfMultiAttack;
            prof.RunIfBackstabFails = live.RunIfBackstabFails;
            prof.HitAndRunTactics = live.HitAndRunTactics;
            prof.HitAndRunMaxRuns = live.HitAndRunMaxRuns;
            prof.ClearHostilesWhenSeenHidden = live.ClearHostilesWhenSeenHidden;
            prof.KillAllEngaged = live.KillAllEngaged;
        }
        store.SchemaVersion = CombatProfileSettings.PerProfileActionOrderVersion;
        _log?.Log(LogSeverity.Info, "CombatProfiles",
            $"Back-filled action order / backstab / kill-all-engaged onto {store.Profiles.Count} combat profile(s) from the live (previously shared) values — now per-profile");
        return true;
    }

    // One-time back-fill for profiles created before run direction / break-before-
    // running, self-bless timing and the Party-tab healing + bless became per-profile:
    // seed every profile from the live (previously shared) values so the first switch
    // doesn't flip them to defaults.
    private bool MigrateRunBlessPartyPerProfile(CombatProfileSettings store)
    {
        if (store.SchemaVersion >= CombatProfileSettings.PerProfileRunBlessPartyVersion) return false;

        CombatSettings live = _readCombat();
        SpellsSettings spells = _readSpells();
        PartySettings? party = _readParty?.Invoke();
        foreach (CombatSpellProfile prof in store.Profiles)
        {
            prof.RunDirection = live.RunDirection;
            prof.BreakBeforeFleeing = live.BreakBeforeFleeing;
            prof.Spells.SelfBlessWhileResting = spells.SelfBlessWhileResting;
            prof.Spells.SelfBlessDuringCombat = spells.SelfBlessDuringCombat;
            if (party is not null) prof.Party.CaptureFrom(party);
        }
        store.SchemaVersion = CombatProfileSettings.PerProfileRunBlessPartyVersion;
        _log?.Log(LogSeverity.Info, "CombatProfiles",
            $"Back-filled run direction / break-before-running / self-bless timing / party healing + bless onto {store.Profiles.Count} combat profile(s) from the live values — now per-profile");
        return true;
    }

    // One-time move of each profile's healing off its Health / Spells / Party copies
    // onto its own Healing subset. The active profile takes the live section, which
    // ProfileMigrations built from the live sections it mirrors; so does every profile
    // of a store whose healing was still shared.
    private bool MigrateHealingSection(CombatProfileSettings store, bool healingWasShared)
    {
        if (store.SchemaVersion >= CombatProfileSettings.HealingSectionVersion) return false;

        int active = IndexOfActive(store);
        HealingSettings? live = _readHealing?.Invoke();
        for (int i = 0; i < store.Profiles.Count; i++)
        {
            CombatSpellProfile prof = store.Profiles[i];
            if ((i == active || healingWasShared) && live is not null) prof.Healing.CaptureFrom(live);
            else prof.Healing = HealingMigration.FromProfile(prof);
        }
        store.SharedGroups = HealingMigration.SharedGroups(store.SharedGroups);
        store.SchemaVersion = CombatProfileSettings.HealingSectionVersion;
        _log?.Log(LogSeverity.Info, "CombatProfiles",
            $"Moved the healing settings of {store.Profiles.Count} combat profile(s) into their own healing section (the Party & Healing window)");
        return true;
    }

    // One-time back-fill for profiles created before combat profiles became a full
    // loadout: those carry only the spell config, so their Health / weapon / spell
    // subset default to blank. Before the upgrade all profiles shared the one live
    // Health / Spells section + Default gear set, so seed EVERY profile from those
    // live values — otherwise the first switch would overwrite the character's real
    // settings with blanks. Runs once (stamped by SchemaVersion).
    private bool MigrateToFullLoadout(CombatProfileSettings store)
    {
        if (store.SchemaVersion >= CombatProfileSettings.FullLoadoutVersion) return false;

        HealthSettings liveHealth = _readHealth();
        SpellsSettings liveSpells = _readSpells();
        EquipmentSettings? eq = _equipment();
        foreach (CombatSpellProfile prof in store.Profiles)
        {
            prof.Health = liveHealth.Clone();
            prof.Spells.CaptureFrom(liveSpells);
            if (eq is not null) EquipmentWeaponSync.CaptureDefaultWeapons(eq, prof);
        }
        store.SchemaVersion = CombatProfileSettings.FullLoadoutVersion;
        _log?.Log(LogSeverity.Info, "CombatProfiles",
            $"Migrated {store.Profiles.Count} combat profile(s) to full loadout — back-filled Health / weapons / spell picks from the live (previously shared) settings");
        return true;
    }

    public IReadOnlyList<CombatSpellProfile> Profiles =>
        Store()?.Profiles ?? (IReadOnlyList<CombatSpellProfile>)Array.Empty<CombatSpellProfile>();

    // 0-based index of the active profile, or -1 when no profile is loaded.
    public int ActiveIndex
    {
        get
        {
            CombatProfileSettings? s = Store();
            if (s is null || s.Profiles.Count == 0) return -1;
            int i = IndexOfActive(s);
            return i >= 0 ? i : 0;
        }
    }

    public CombatSpellProfile? Active
    {
        get
        {
            int i = ActiveIndex;
            CombatProfileSettings? s = Store();
            return s is not null && i >= 0 && i < s.Profiles.Count ? s.Profiles[i] : null;
        }
    }

    // Switch to the profile at index — reconfigure the whole combat posture to it
    // (spells + verbs + room thresholds onto the live Combat section, the Health
    // section, and the primary/alternate weapons into the Default gear set), mark it
    // active, persist, and return the one-line swap report (null when the index is
    // out of range / no profile loaded).
    public string? SwitchToIndex(int index)
    {
        CombatProfileSettings? s = Store();
        if (s is null || index < 0 || index >= s.Profiles.Count) return null;
        CombatSpellProfile target = s.Profiles[index];
        EquipmentSettings? eq = _equipment();

        // Snapshot the OUTGOING profile's live weapons + spell subset out first, so a
        // Workshop weapon edit or a live Settings["Spells"] tweak made while it was
        // active is remembered before the incoming profile overwrites them (the active
        // profile's weapons ARE the Default-set slots; its spell subset lives in the
        // live Settings["Spells"]).
        int prev = IndexOfActive(s);
        if (prev >= 0 && prev != index)
        {
            CombatSpellProfile outgoing = s.Profiles[prev];
            if (eq is not null) EquipmentWeaponSync.CaptureDefaultWeapons(eq, outgoing);
            outgoing.Spells.CaptureFrom(_readSpells());
            if (_readHealing is not null) outgoing.Healing.CaptureFrom(_readHealing());
            // Shared groups ride along unchanged: the incoming profile takes the
            // outgoing one's copy (edits made in Settings or the Party & Healing window included).
            CombatProfileGroupCopy.SyncShared(s.SharedGroups, outgoing, new[] { target });
        }

        s.ActiveId = target.Id;
        CombatSettings combat = _readCombat();
        target.ApplyTo(combat);
        _writeCombat(combat);                 // Save persists Settings["Combat"], the active pointer + the snapshot-out
        _writeHealth(target.Health.Clone());  // Save persists Settings["Health"] (clone so the profile keeps its own copy)

        // Overlay the incoming profile's spell subset onto the live Spells section,
        // leaving the per-character fields (cures, ailments, self-bless slots) intact.
        SpellsSettings spells = _readSpells();
        target.Spells.WriteInto(spells);
        _writeSpells(spells);

        if (_readHealing is not null && _writeHealing is not null)
        {
            HealingSettings healing = _readHealing();
            target.Healing.WriteInto(healing);
            _writeHealing(healing);
            _save();
        }

        if (eq is not null)
        {
            EquipmentWeaponSync.WriteProfileWeapons(eq, target);
            _save();                          // persist the mutated Equipment blob
        }
        string report = CombatSpellProfileReport.Describe(target, index + 1);
        _log?.Log(LogSeverity.Info, "CombatProfiles", "Switched to " + report);
        _log?.Debug("CombatProfiles", CombatSpellProfileReport.DescribeConfig(target, index + 1));
        Announce?.Invoke(report);
        Changed?.Invoke();
        return report;
    }

    // Resolve @profile's argument (number or best-match name) and switch. Returns
    // the swap report, or null when nothing matched.
    public string? SwitchByArg(string? arg)
    {
        CombatProfileSettings? s = Store();
        if (s is null) return null;
        return CombatSpellProfileMatcher.Resolve(s.Profiles, arg) is { } i ? SwitchToIndex(i) : null;
    }

    // Advance to the next profile in order (wraps) — the toolbar cycle button's
    // left-click. Returns the swap report.
    public string? Cycle()
    {
        CombatProfileSettings? s = Store();
        if (s is null || s.Profiles.Count == 0) return null;
        return SwitchToIndex((Math.Max(0, IndexOfActive(s)) + 1) % s.Profiles.Count);
    }

    // Step back to the previous profile (wraps) — the cycle button's right-click.
    public string? CycleBack()
    {
        CombatProfileSettings? s = Store();
        if (s is null || s.Profiles.Count == 0) return null;
        int count = s.Profiles.Count;
        return SwitchToIndex((Math.Max(0, IndexOfActive(s)) - 1 + count) % count);
    }

    // The settings groups taken out of combat profiles ("Include in combat profile"
    // unchecked), in enum order.
    public IReadOnlyList<CombatProfileGroup> SharedGroups =>
        Store()?.SharedGroups is { } g ? g : Array.Empty<CombatProfileGroup>();

    public void LogSharedGroups() =>
        _log?.Log(LogSeverity.Info, "CombatProfiles", SharedGroups.Count == 0
            ? "Every settings group is per combat profile"
            : "Shared by every combat profile: " + string.Join(", ", SharedGroups));

    // ----- Healing (the Party & Healing window) ----------------------

    // The live healing section; defaults when none is wired.
    public HealingSettings ReadHealing() => _readHealing?.Invoke() ?? new HealingSettings();

    // A Party & Healing window edit: applied to the live section at once, folded into
    // the active profile, and copied to every profile when group is shared, then saved.
    // group is null for a per-character field (the cures, the @heal request fields).
    public void EditHealing(CombatProfileGroup? group, Action<HealingSettings> edit, string what)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if (_readHealing is null || _writeHealing is null || _profile() is null) return;
        HealingSettings healing = _readHealing();
        edit(healing);
        _writeHealing(healing);
        if (Store() is { } s && IndexOfActive(s) is var i and >= 0)
        {
            CombatSpellProfile active = s.Profiles[i];
            active.Healing.CaptureFrom(healing);
            if (group is { } g && s.SharedGroups?.Contains(g) == true)
                CombatProfileGroupCopy.SyncShared(new[] { g }, active, s.Profiles);
        }
        _save();
        _log?.Log(LogSeverity.Info, "Healing", "Edited in the Party & Healing window: " + what);
        HealingEdited?.Invoke();
    }

    void IHealingEditor.SwitchTo(int index) => SwitchToIndex(index);

    public bool IsShared(CombatProfileGroup group) => SharedGroups.Contains(group);

    // The Party & Healing window's "in profile" toggle for one of its groups. Taking a
    // group out of profiles makes the active profile's values the one shared value.
    public void SetShared(CombatProfileGroup group, bool shared)
    {
        if (Store() is not { } s || IsShared(group) == shared) return;
        List<CombatProfileGroup> groups = s.SharedGroups is { } g ? new(g) : new();
        if (shared)
        {
            groups.Add(group);
            groups.Sort();
            if (IndexOfActive(s) is var i and >= 0)
                CombatProfileGroupCopy.SyncShared(new[] { group }, s.Profiles[i], s.Profiles);
        }
        else groups.Remove(group);
        s.SharedGroups = groups.Count > 0 ? groups : null;
        _save();
        LogSharedGroups();
        Changed?.Invoke();
    }

    // The live healing into a profile: the live section is the active profile's
    // source of truth until Settings → Healing edits it.
    public void CaptureHealingInto(CombatSpellProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (_readHealing is not null) profile.Healing.CaptureFrom(_readHealing());
    }

    // A profile's healing onto the live section (the Settings window's commit, when
    // it changed the active profile). characterFields carries the cures and the @heal
    // fields Settings → Healing edited; null keeps the live ones.
    public void WriteHealingFrom(CombatSpellProfile profile, HealingSettings? characterFields = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (_readHealing is null || _writeHealing is null) return;
        HealingSettings healing = characterFields?.Clone() ?? _readHealing();
        profile.Healing.WriteInto(healing);
        _writeHealing(healing);
        if (characterFields is not null)
            _log?.Log(LogSeverity.Info, "Healing", "Saved from Settings → Healing, with combat profile "
                + (string.IsNullOrWhiteSpace(profile.Name) ? "(unnamed)" : profile.Name.Trim()) + " live");
    }

    // Fire Changed without a state change — the Combat tab calls this after Apply
    // commits its staged profile list, so the Action-menu / toolbar pick up the
    // new set + active profile.
    public void RaiseChanged() => Changed?.Invoke();

    // The @profile query roster (no switch) — the active profile plus the others
    // on standby, e.g. "{Current: 1)Fire, On Standby: 2)Cold, 3)Lightning}". Null
    // when none is loaded.
    public string? RosterReport()
    {
        CombatProfileSettings? s = Store();
        if (s is null || s.Profiles.Count == 0) return null;
        return CombatSpellProfileReport.DescribeRoster(s.Profiles, ActiveIndex);
    }

    // The configuration the last full "engaged" line carried.
    private string? _engagedConfigLogged;

    // A profile was loaded. Whatever was last logged was another character's, so
    // this one's first fight is logged in full even when its profile reads the same.
    public void OnProfileLoaded()
    {
        _engagedConfigLogged = null;
        EnsureSeeded();
    }

    // Combat was engaged: anchor the fight to the profile driving it. The full
    // configuration (slots + gates + knobs) goes to the log at Info only when it
    // differs from the last one logged, a character's first fight included. A
    // caster's combat drops and re-engages on every cast, so the same 400-character
    // line was written a dozen times a minute and pushed the fight itself out of a
    // bug report's log window (report paradigm-20261010-145330); a repeat now names
    // the profile only, on the Combat channel. The bug report's Combat profiles
    // section carries every profile's configuration whatever the log holds.
    public void NoteCombatEngaged()
    {
        int i = ActiveIndex;
        if (Active is not { } active || i < 0) return;
        string config = CombatSpellProfileReport.DescribeConfig(active, i + 1);
        if (config == _engagedConfigLogged)
        {
            _log?.Combat("CombatProfiles", $"engaged — {CombatSpellProfileReport.Label(active, i + 1)}, configured as last logged");
            return;
        }
        _engagedConfigLogged = config;
        _log?.Log(LogSeverity.Info, "CombatProfiles", "engaged — " + config);
    }

    private CombatProfileSettings? Store() => _profile()?.CombatProfiles;

    private static int IndexOfActive(CombatProfileSettings s)
    {
        for (int i = 0; i < s.Profiles.Count; i++)
            if (s.Profiles[i].Id == s.ActiveId) return i;
        return -1;
    }
}
