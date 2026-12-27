using System.Collections.Generic;
using MudPlay.Game.Combat;
using MudPlay.Game.Inventory;
using MudPlay.Models.Profile;
using Xunit;

namespace MudPlay.Tests;

// Combat profiles: the pure @profile best-match resolver, the swap report, the
// capture/overlay round-trip (now a full posture — spells + verbs + room
// thresholds + weapons + the whole Health tab), and the Default-set weapon
// write-back. UI wiring (chips, Action menu, remote handler, cross-tab staging) is
// smoke-tested via dotnet run per the no-VM-tests rule.
public sealed class CombatSpellProfileTests
{
    private static List<CombatSpellProfile> Named(params string[] names)
    {
        var list = new List<CombatSpellProfile>();
        foreach (string n in names) list.Add(new CombatSpellProfile { Name = n });
        return list;
    }

    [Fact]
    public void Matcher_BareNumber_IsPositional()
    {
        var p = Named("a", "b", "c");
        Assert.Equal(0, CombatSpellProfileMatcher.Resolve(p, "1"));
        Assert.Equal(2, CombatSpellProfileMatcher.Resolve(p, "3"));
        Assert.Null(CombatSpellProfileMatcher.Resolve(p, "0"));   // out of range, no name "0"
        Assert.Null(CombatSpellProfileMatcher.Resolve(p, "9"));
    }

    [Fact]
    public void Matcher_PicksClosestName()
    {
        var p = Named("fire spells", "lightning spells");
        Assert.Equal(0, CombatSpellProfileMatcher.Resolve(p, "fire"));    // the user's example
        Assert.Equal(1, CombatSpellProfileMatcher.Resolve(p, "light"));
    }

    [Fact]
    public void Matcher_ExactAndTierOrder()
    {
        var p = Named("Fire", "Firestorm");
        Assert.Equal(0, CombatSpellProfileMatcher.Resolve(p, "fire"));    // exact (ci) beats prefix
        Assert.Equal(1, CombatSpellProfileMatcher.Resolve(p, "storm"));   // substring of the 2nd only
    }

    [Fact]
    public void Matcher_NoMatchIsNull()
    {
        var p = Named("fire", "ice");
        Assert.Null(CombatSpellProfileMatcher.Resolve(p, "poison"));
        Assert.Null(CombatSpellProfileMatcher.Resolve(p, ""));
        Assert.Null(CombatSpellProfileMatcher.Resolve(p, "   "));
        Assert.Null(CombatSpellProfileMatcher.Resolve(new List<CombatSpellProfile>(), "fire"));
    }

    [Fact]
    public void Report_ListsCastCodes_OmitsEmptySlots()
    {
        var p = new CombatSpellProfile { Name = "Fire" };
        p.NormalAttackSpell.SpellName = "fbl";
        p.AlternateAttackSpell.SpellName = "fs";
        string r = CombatSpellProfileReport.Describe(p, 2);
        Assert.Contains("Combat profile 2 (Fire)", r);
        Assert.Contains("normal: fbl", r);
        Assert.Contains("alt: fs", r);
        Assert.DoesNotContain("multi:", r);
        Assert.DoesNotContain("drain:", r);
    }

    [Fact]
    public void Report_NoSpells()
    {
        string r = CombatSpellProfileReport.Describe(new CombatSpellProfile(), 1);
        Assert.Contains("Combat profile 1", r);
        Assert.Contains("no spells set", r);
    }

    [Fact]
    public void Roster_ListsCurrentThenStandby()
    {
        var p = Named("Fire", "Cold", "Lightning");
        Assert.Equal("{Current: 1)Fire, On Standby: 2)Cold, 3)Lightning}",
            CombatSpellProfileReport.DescribeRoster(p, 0));
        Assert.Equal("{Current: 2)Cold, On Standby: 1)Fire, 3)Lightning}",
            CombatSpellProfileReport.DescribeRoster(p, 1));
    }

    [Fact]
    public void Roster_LoneProfile_OmitsStandby()
    {
        Assert.Equal("{Current: 1)Fire}",
            CombatSpellProfileReport.DescribeRoster(Named("Fire"), 0));
    }

    [Fact]
    public void Roster_UnnamedShowsPlaceholder()
    {
        Assert.Equal("{Current: 1)unnamed, On Standby: 2)Cold}",
            CombatSpellProfileReport.DescribeRoster(Named("", "Cold"), 0));
    }

    [Fact]
    public void DescribeConfig_ShowsAllSlots_Gates_AndKnobs()
    {
        var p = new CombatSpellProfile { Name = "Fire", DrainHpTrigger = 40, DrainsOverrideAoe = true };
        p.MultiAttackSpell.SpellName = "fbl";
        p.MultiAttackSpell.MinEnemies = 2;
        p.MultiAttackSpell.MinManaPerCast = 10;
        p.NormalAttackSpell.SpellName = "fbl";
        p.AlternateAttackSpell.SpellName = "fs";
        p.AlternateAttackSpell.MaxCastsPerRoom = 2;
        // AoE-debuff / single-target debuff / drain left empty

        string r = CombatSpellProfileReport.DescribeConfig(p, 2);

        Assert.Contains("Combat profile 2 (Fire)", r);
        Assert.Contains("multi fbl(≥2, m10)", r);        // room-wide min-enemies + mana gate
        Assert.Contains("AoE-debuff —", r);              // empty slots shown, never omitted
        Assert.Contains("drain —", r);
        Assert.Contains("normal fbl", r);
        Assert.Contains("alt fs(×2)", r);                // max-casts gate
        Assert.Contains("mana-mode=Percentage", r);
        Assert.Contains("drain-HP-trigger=40", r);
        Assert.Contains("drains-override-AoE=on", r);
    }

    [Fact]
    public void DescribeConfig_MinEnemies_OnlyReportedOnRoomWideRows()
    {
        var p = new CombatSpellProfile();
        p.SingleTargetDebuffSpell.SpellName = "curse";
        p.SingleTargetDebuffSpell.MinEnemies = 3;   // engine ignores it on single-target rows
        string r = CombatSpellProfileReport.DescribeConfig(p, 1);
        Assert.Contains("debuff curse", r);
        Assert.DoesNotContain("≥3", r);
    }

    [Fact]
    public void CaptureThenApply_RoundTrips_AndDeepCopies()
    {
        var src = new CombatSettings();
        src.NormalAttackSpell.SpellName = "mm";
        src.NormalAttackSpell.MinManaPerCast = 40;
        src.DrainSpell.SpellName = "vamp";
        src.DrainHpTrigger = 33;
        src.DrainsOverrideAoe = true;
        src.SpellManaThresholdMode = ThresholdMode.Absolute;

        CombatSpellProfile prof = CombatSpellProfile.Capture("X", src, new HealthSettings());
        Assert.Equal("mm", prof.NormalAttackSpell.SpellName);
        Assert.Equal(40, prof.NormalAttackSpell.MinManaPerCast);
        Assert.Equal("vamp", prof.DrainSpell.SpellName);
        Assert.Equal(33, prof.DrainHpTrigger);
        Assert.True(prof.DrainsOverrideAoe);
        Assert.Equal(ThresholdMode.Absolute, prof.SpellManaThresholdMode);

        // Deep copy: mutating the source after capture doesn't leak into the profile.
        src.NormalAttackSpell.SpellName = "changed";
        Assert.Equal("mm", prof.NormalAttackSpell.SpellName);

        // Overlay onto a fresh CombatSettings — the per-profile fields land; the
        // SHARED fields ApplyTo doesn't own (targeting / display) are untouched.
        var dst = new CombatSettings { ShowCombatRoundTotals = true };
        prof.ApplyTo(dst);
        Assert.Equal("mm", dst.NormalAttackSpell.SpellName);
        Assert.Equal("vamp", dst.DrainSpell.SpellName);
        Assert.Equal(33, dst.DrainHpTrigger);
        Assert.Equal(ThresholdMode.Absolute, dst.SpellManaThresholdMode);
        Assert.True(dst.ShowCombatRoundTotals);   // shared display field ApplyTo never writes

        // Overlay deep-copies too: editing the destination slot doesn't touch the profile.
        dst.NormalAttackSpell.SpellName = "q";
        Assert.Equal("mm", prof.NormalAttackSpell.SpellName);
    }

    // The second room slot has to ride every copy path a profile owns — Capture,
    // ApplyTo, CaptureCombatFrom and Clone. Missing one silently drops the slot on a
    // profile switch, which looks like "multi-attack 2 turned itself off".
    [Fact]
    public void MultiAttack2_RidesEveryProfileCopyPath()
    {
        var src = new CombatSettings { MultiAttack2Enabled = true };
        src.MultiAttack2Spell.SpellName = "star";
        src.MultiAttack2Spell.MaxCastsPerRoom = 3;
        src.MultiAttack2Spell.MinManaPerCast = 15;

        CombatSpellProfile prof = CombatSpellProfile.Capture("X", src, new HealthSettings());
        Assert.True(prof.MultiAttack2Enabled);
        Assert.Equal("star", prof.MultiAttack2Spell.SpellName);
        Assert.Equal(3, prof.MultiAttack2Spell.MaxCastsPerRoom);
        Assert.Equal(15, prof.MultiAttack2Spell.MinManaPerCast);

        var dst = new CombatSettings();
        prof.ApplyTo(dst);
        Assert.True(dst.MultiAttack2Enabled);
        Assert.Equal("star", dst.MultiAttack2Spell.SpellName);
        Assert.Equal(3, dst.MultiAttack2Spell.MaxCastsPerRoom);

        // Deep copy, not a shared reference.
        dst.MultiAttack2Spell.SpellName = "changed";
        Assert.Equal("star", prof.MultiAttack2Spell.SpellName);

        CombatSpellProfile copy = prof.Clone(newIdentity: true);
        Assert.True(copy.MultiAttack2Enabled);
        Assert.Equal("star", copy.MultiAttack2Spell.SpellName);

        var off = new CombatSettings { MultiAttack2Enabled = false };
        copy.CaptureCombatFrom(off);
        Assert.False(copy.MultiAttack2Enabled);
        Assert.Null(copy.MultiAttack2Spell.SpellName);
    }

    [Fact]
    public void CaptureThenApply_RoundTripsExpandedFields()
    {
        var src = new CombatSettings
        {
            NormalAttackCommand = "kick",
            AlternateAttackCommand = "swing",
            MinMonstersInRoom = 2,
            MaxMonstersInRoom = 9,
            RunDistance = 5,
        };
        var health = new HealthSettings { RestMaxHp = 88, RunIfBelowHp = 15, BlessIfAboveMa = 65 };

        CombatSpellProfile prof = CombatSpellProfile.Capture("Boss", src, health);
        Assert.Equal("kick", prof.NormalAttackCommand);
        Assert.Equal("swing", prof.AlternateAttackCommand);
        Assert.Equal(2, prof.MinMonstersInRoom);
        Assert.Equal(9, prof.MaxMonstersInRoom);
        Assert.Equal(5, prof.RunDistance);
        // Health captured as an independent clone.
        Assert.Equal(88, prof.Health.RestMaxHp);
        health.RestMaxHp = 1;
        Assert.Equal(88, prof.Health.RestMaxHp);

        // ApplyTo writes the per-profile combat fields (commands + room), not health.
        var dst = new CombatSettings();
        prof.ApplyTo(dst);
        Assert.Equal("kick", dst.NormalAttackCommand);
        Assert.Equal("swing", dst.AlternateAttackCommand);
        Assert.Equal(2, dst.MinMonstersInRoom);
        Assert.Equal(9, dst.MaxMonstersInRoom);
        Assert.Equal(5, dst.RunDistance);
    }

    [Fact]
    public void Clone_DeepCopies_Weapons_Health_And_Healing()
    {
        var prof = new CombatSpellProfile
        {
            Name = "Melee",
            NormalWeapon = "long sword", NormalOffHand = "buckler",
            AlternateWeapon = "great axe", AlternateOffHand = null,
        };
        prof.Health.RestMaxHp = 77;
        prof.Healing.MinorHealSpell = "mihe";
        prof.Healing.EmergencyHealSpell = "lastr";
        prof.Spells.PriorityCuring = 2;

        CombatSpellProfile copy = prof.Clone(newIdentity: true);
        Assert.NotEqual(prof.Id, copy.Id);              // new identity
        Assert.Equal("long sword", copy.NormalWeapon);
        Assert.Equal("buckler", copy.NormalOffHand);
        Assert.Equal("great axe", copy.AlternateWeapon);
        Assert.Equal(77, copy.Health.RestMaxHp);
        Assert.Equal("mihe", copy.Healing.MinorHealSpell);
        Assert.Equal("lastr", copy.Healing.EmergencyHealSpell);
        Assert.Equal(2, copy.Spells.PriorityCuring);

        // Independent Health + weapon + healing fields.
        copy.Health.RestMaxHp = 1;
        copy.NormalWeapon = "dagger";
        copy.Healing.MinorHealSpell = "cure";
        Assert.Equal(77, prof.Health.RestMaxHp);
        Assert.Equal("long sword", prof.NormalWeapon);
        Assert.Equal("mihe", prof.Healing.MinorHealSpell);
    }

    [Fact]
    public void ProfileSpells_CaptureFrom_WriteInto_RoundTrips_AndPreservesPerCharacter()
    {
        // The profile subset captures the priority order and the self-bless timing;
        // the heal spells are the healing section's.
        var live = new SpellsSettings
        {
            PriorityMinorPartyHeal = 3, PriorityCuring = 1, PriorityDebuffing = 7,
            SelfBlessWhileResting = true,
        };
        var subset = new CombatProfileSpells();
        subset.CaptureFrom(live);
        Assert.Equal(3, subset.PriorityMinorPartyHeal);
        Assert.Equal(1, subset.PriorityCuring);

        // WriteInto overlays the subset but leaves per-character fields intact.
        var dst = new SpellsSettings
        {
            CurePoisonSpell = "cure", IgnorePoison = true,
            PriorityMinorPartyHeal = 99,   // per-profile — will be overwritten
        };
        dst.BlessSlots[1] = "prot";
        subset.WriteInto(dst);

        Assert.Equal(3, dst.PriorityMinorPartyHeal);   // per-profile overwritten
        Assert.True(dst.SelfBlessWhileResting);        // bless timing is per-profile now
        Assert.Equal("cure", dst.CurePoisonSpell);     // per-character preserved
        Assert.True(dst.IgnorePoison);
        Assert.Equal("prot", dst.BlessSlots[1]);       // self-bless slots untouched
    }

    [Fact]
    public void CaptureCombatFrom_LeavesHealthAndWeaponsIntact()
    {
        var prof = new CombatSpellProfile { NormalWeapon = "mace" };
        prof.Health.RestMaxHp = 90;

        var combat = new CombatSettings { NormalAttackCommand = "bash", MaxMonstersInRoom = 7 };
        combat.NormalAttackSpell.SpellName = "mm";
        prof.CaptureCombatFrom(combat);

        Assert.Equal("bash", prof.NormalAttackCommand);
        Assert.Equal(7, prof.MaxMonstersInRoom);
        Assert.Equal("mm", prof.NormalAttackSpell.SpellName);
        Assert.Equal("mace", prof.NormalWeapon);        // weapons untouched
        Assert.Equal(90, prof.Health.RestMaxHp);        // health untouched
    }

    [Fact]
    public void HealthSettings_Clone_IsIndependent()
    {
        var h = new HealthSettings { RestMaxHp = 95, PreRestCommand = "peer" };
        HealthSettings c = h.Clone();
        Assert.Equal(95, c.RestMaxHp);
        Assert.Equal("peer", c.PreRestCommand);
        c.RestMaxHp = 10;
        Assert.Equal(95, h.RestMaxHp);
    }

    [Fact]
    public void WriteProfileWeapons_WritesIntoDefaultSet_CreatingItWhenMissing()
    {
        var equip = new EquipmentSettings();   // no sets at all
        var prof = new CombatSpellProfile
        {
            NormalWeapon = "long sword", NormalOffHand = "buckler",
            AlternateWeapon = "great axe", AlternateOffHand = null,
        };

        EquipmentWeaponSync.WriteProfileWeapons(equip, prof);

        // ApplyWeapons reads them straight back off the Default set — the live surface.
        var combat = new CombatSettings();
        EquipmentWeaponSync.ApplyWeapons(combat, equip);
        Assert.Equal("long sword", combat.NormalWeapon);
        Assert.Equal("buckler", combat.NormalOffHand);
        Assert.Equal("great axe", combat.AlternateWeapon);
        Assert.Null(combat.AlternateOffHand);           // null profile weapon = bare slot
    }

    [Fact]
    public void WriteProfileWeapons_ClearingAWeapon_DropsTheSlot()
    {
        var equip = new EquipmentSettings();
        EquipmentWeaponSync.WriteProfileWeapons(equip, new CombatSpellProfile { NormalWeapon = "sword" });
        // Now switch to a no-weapon profile — the slot must clear, not linger.
        EquipmentWeaponSync.WriteProfileWeapons(equip, new CombatSpellProfile());
        var combat = new CombatSettings();
        EquipmentWeaponSync.ApplyWeapons(combat, equip);
        Assert.Null(combat.NormalWeapon);
    }

    [Fact]
    public void CaptureDefaultWeapons_ReadsBackWhatWasWritten()
    {
        var equip = new EquipmentSettings();
        var written = new CombatSpellProfile
        {
            NormalWeapon = "spear", NormalOffHand = "shield",
            AlternateWeapon = "bow", AlternateOffHand = "quiver",
        };
        EquipmentWeaponSync.WriteProfileWeapons(equip, written);

        var readBack = new CombatSpellProfile();
        EquipmentWeaponSync.CaptureDefaultWeapons(equip, readBack);
        Assert.Equal("spear", readBack.NormalWeapon);
        Assert.Equal("shield", readBack.NormalOffHand);
        Assert.Equal("bow", readBack.AlternateWeapon);
        Assert.Equal("quiver", readBack.AlternateOffHand);
    }

    [Fact]
    public void EnsureSeeded_MigratesPreLoadoutProfiles_BackfillsFromLiveSharedSettings()
    {
        // A profile blob from before combat profiles became a full loadout: two
        // profiles carrying only spell config (default Health / weapons / spells),
        // SchemaVersion 0. Before the upgrade they shared the one live Health /
        // Spells section + Default gear set.
        var profile = new CharacterProfile
        {
            CombatProfiles = new CombatProfileSettings
            {
                Profiles = { new CombatSpellProfile { Name = "A" }, new CombatSpellProfile { Name = "B" } },
                SchemaVersion = 0,
            },
        };
        profile.CombatProfiles.ActiveId = profile.CombatProfiles.Profiles[0].Id;

        var liveHealth = new HealthSettings { RestMaxHp = 88 };
        var liveSpells = new SpellsSettings { PriorityCuring = 1 };
        var liveHealing = new HealingSettings { MinorHealSpell = "mihe" };
        // The previously-shared combat values action order / backstab / kill-all-engaged
        // must also back-fill onto every profile (else the first switch flips them).
        var liveCombat = new CombatSettings
        {
            ActionOrder = CombatActionOrder.PhysicalFirst,
            DoBackstab = true,
            KillAllEngaged = true,
        };
        var equip = new EquipmentSettings();
        EquipmentWeaponSync.WriteProfileWeapons(equip, new CombatSpellProfile { NormalWeapon = "long sword" });

        var mgr = new CombatProfileManager(
            profile: () => profile,
            readCombat: () => liveCombat,
            writeCombat: _ => { },
            readHealth: () => liveHealth,
            writeHealth: _ => { },
            readSpells: () => liveSpells,
            writeSpells: _ => { },
            equipment: () => equip,
            save: () => { },
            readHealing: () => liveHealing);

        mgr.EnsureSeeded();

        Assert.Equal(CombatProfileSettings.HealingSectionVersion, profile.CombatProfiles.SchemaVersion);
        foreach (CombatSpellProfile p in profile.CombatProfiles.Profiles)
        {
            Assert.Equal(88, p.Health.RestMaxHp);          // health back-filled (not the 95 default)
            Assert.Equal("mihe", p.Healing.MinorHealSpell); // the shared healing back-filled
            Assert.Equal(1, p.Spells.PriorityCuring);
            Assert.Equal("long sword", p.NormalWeapon);    // weapons back-filled from the Default set
            Assert.Equal(CombatActionOrder.PhysicalFirst, p.ActionOrder);  // action order back-filled
            Assert.True(p.DoBackstab);                     // backstab back-filled
            Assert.True(p.KillAllEngaged);                 // kill-all-engaged back-filled
        }

        // Idempotent: a second pass (already stamped) leaves the profiles alone even
        // if the live values change.
        liveHealth.RestMaxHp = 5;
        mgr.EnsureSeeded();
        Assert.Equal(88, profile.CombatProfiles.Profiles[0].Health.RestMaxHp);
    }

    [Fact]
    public void ActiveProfileWeapons_FollowTheDefaultSet_WhenTheWorkshopChangesIt()
    {
        var profile = new CharacterProfile
        {
            CombatProfiles = new CombatProfileSettings
            {
                Profiles = { new CombatSpellProfile { NormalWeapon = "shortsword" }, new CombatSpellProfile { NormalWeapon = "club" } },
                SchemaVersion = CombatProfileSettings.PerProfileRunBlessPartyVersion,
            },
        };
        profile.CombatProfiles.ActiveId = profile.CombatProfiles.Profiles[0].Id;
        var equip = new EquipmentSettings();
        EquipmentWeaponSync.WriteProfileWeapons(equip, new CombatSpellProfile { NormalWeapon = "ice crystal falchion" });
        int saves = 0;
        var mgr = new CombatProfileManager(
            profile: () => profile,
            readCombat: () => new CombatSettings(),
            writeCombat: _ => { },
            readHealth: () => new HealthSettings(),
            writeHealth: _ => { },
            readSpells: () => new SpellsSettings(),
            writeSpells: _ => { },
            equipment: () => equip,
            save: () => saves++);

        // A profile saved stale (the set changed while Settings was closed) is repaired on load.
        mgr.EnsureSeeded();
        Assert.Equal("ice crystal falchion", profile.CombatProfiles.Profiles[0].NormalWeapon);
        Assert.Equal("club", profile.CombatProfiles.Profiles[1].NormalWeapon);

        // A later Workshop edit to the Default set carries over too.
        EquipmentWeaponSync.WriteProfileWeapons(equip, new CombatSpellProfile { NormalWeapon = "silver longsword" });
        saves = 0;
        mgr.SyncActiveWeaponsFromGear();
        Assert.Equal("silver longsword", profile.CombatProfiles.Profiles[0].NormalWeapon);
        Assert.Equal(1, saves);

        mgr.SyncActiveWeaponsFromGear();
        Assert.Equal(1, saves);
    }

    // A manager over a swappable character, with the log's entries collected. Each
    // character carries the same two profiles, the first active.
    private static (CombatProfileManager Mgr, List<MudPlay.Services.LogEntry> Entries,
                    Func<CharacterProfile> Current, Action LoadAnotherCharacter)
        EngageLogRig(bool combatDiagnostics)
    {
        static CharacterProfile Character()
        {
            CharacterProfile c = new()
            {
                CombatProfiles = new CombatProfileSettings
                {
                    Profiles = { new CombatSpellProfile { Name = "Script" }, new CombatSpellProfile() },
                },
            };
            c.CombatProfiles.ActiveId = c.CombatProfiles.Profiles[0].Id;
            return c;
        }

        CharacterProfile current = Character();
        var log = new MudPlay.Services.LogService
        {
            Diagnostics = new MudPlay.Services.LogDiagnosticState { CombatDiagnostics = combatDiagnostics },
        };
        var entries = new List<MudPlay.Services.LogEntry>();
        log.EntryAdded += entries.Add;
        var mgr = new CombatProfileManager(
            profile: () => current,
            readCombat: () => new CombatSettings(),
            writeCombat: _ => { },
            readHealth: () => new HealthSettings(),
            writeHealth: _ => { },
            readSpells: () => new SpellsSettings(),
            writeSpells: _ => { },
            equipment: () => new EquipmentSettings(),
            save: () => { },
            log: log);
        mgr.EnsureSeeded();
        entries.Clear();
        return (mgr, entries, () => current, () =>
        {
            current = Character();
            mgr.OnProfileLoaded();
            entries.Clear();
        });
    }

    // A caster's combat drops and re-engages on every cast: the full configuration
    // is logged when it has changed, not on every engage (report
    // paradigm-20261010-145330).
    [Fact]
    public void NoteCombatEngaged_LogsTheFullConfigurationOnlyWhenItChanges()
    {
        var (mgr, entries, current, _) = EngageLogRig(combatDiagnostics: true);

        mgr.NoteCombatEngaged();
        mgr.NoteCombatEngaged();
        mgr.NoteCombatEngaged();

        Assert.Equal(3, entries.Count);
        Assert.Equal(MudPlay.Services.LogSeverity.Info, entries[0].Severity);
        Assert.StartsWith("engaged — Combat profile 1 (Script): multi", entries[0].Message);
        Assert.All(entries.GetRange(1, 2), e =>
        {
            Assert.Equal(MudPlay.Services.LogSeverity.Combat, e.Severity);
            Assert.Equal("engaged — Combat profile 1 (Script), configured as last logged", e.Message);
        });

        current().CombatProfiles!.Profiles[0].NormalAttackSpell.SpellName = "nebo";
        mgr.NoteCombatEngaged();

        Assert.Equal(MudPlay.Services.LogSeverity.Info, entries[^1].Severity);
        Assert.Contains("normal nebo", entries[^1].Message);
    }

    // The full line is Info: it is there with Combat diagnostics off, where the
    // repeat writes nothing.
    [Fact]
    public void NoteCombatEngaged_ProfileSwitchedAndBack_IsLoggedInFullEachTime()
    {
        var (mgr, entries, current, _) = EngageLogRig(combatDiagnostics: false);
        CombatProfileSettings store = current().CombatProfiles!;

        mgr.NoteCombatEngaged();
        store.ActiveId = store.Profiles[1].Id;
        mgr.NoteCombatEngaged();
        store.ActiveId = store.Profiles[0].Id;
        mgr.NoteCombatEngaged();
        mgr.NoteCombatEngaged();

        Assert.Equal(3, entries.Count);
        Assert.All(entries, e => Assert.Equal(MudPlay.Services.LogSeverity.Info, e.Severity));
        Assert.StartsWith("engaged — Combat profile 2:", entries[1].Message);
        Assert.StartsWith("engaged — Combat profile 1 (Script):", entries[2].Message);
    }

    // A knob that is not a spell slot: the health thresholds a profile carries.
    [Fact]
    public void NoteCombatEngaged_HealthThresholdEdited_IsLoggedInFull()
    {
        var (mgr, entries, current, _) = EngageLogRig(combatDiagnostics: false);

        mgr.NoteCombatEngaged();
        current().CombatProfiles!.Profiles[0].Health!.RestIfBelowHp += 7;
        mgr.NoteCombatEngaged();

        Assert.Equal(2, entries.Count);
    }

    // What was last logged was another character's: this one's first fight is
    // logged in full though its profile reads the same.
    [Fact]
    public void NoteCombatEngaged_AnotherCharacterWithTheSameConfiguration_FirstFightIsLoggedInFull()
    {
        var (mgr, entries, _, loadAnotherCharacter) = EngageLogRig(combatDiagnostics: false);
        mgr.NoteCombatEngaged();
        Assert.Single(entries);

        loadAnotherCharacter();
        mgr.NoteCombatEngaged();

        MudPlay.Services.LogEntry entry = Assert.Single(entries);
        Assert.Equal(MudPlay.Services.LogSeverity.Info, entry.Severity);
        Assert.StartsWith("engaged — Combat profile 1 (Script):", entry.Message);
    }

    [Fact]
    public void DescribeConfig_IncludesVerbs_Room_Weapons_AndHealth()
    {
        var prof = new CombatSpellProfile
        {
            Name = "Melee",
            NormalAttackCommand = "kick", AlternateAttackCommand = "swing",
            MinMonstersInRoom = 1, MaxMonstersInRoom = 8, RunDistance = 4,
            NormalWeapon = "long sword", NormalOffHand = "buckler",
        };
        prof.Health.RestMaxHp = 90;

        string r = CombatSpellProfileReport.DescribeConfig(prof, 1);
        Assert.Contains("atk=kick/swing", r);
        Assert.Contains("monsters=1-8", r);
        Assert.Contains("run=4", r);
        Assert.Contains("wpn=long sword+buckler", r);
        Assert.Contains("health[", r);
    }
}
