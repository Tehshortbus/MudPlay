using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using MudPlay.Game.Combat;
using MudPlay.Models.Profile;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// The move of every healing setting off Settings → Health / Spells / Party into the
// Party & Healing window's own section: the live section on profile load, then each
// combat profile's copy when the profile manager seeds. Nothing may heal differently
// after the update.
public sealed class HealingMigrationTests
{
    private static CharacterProfile OldProfile()
    {
        CharacterProfile profile = new() { SchemaVersion = 10 };
        SettingsSection.Write(profile, "Health", new HealthSettings
        {
            HpThresholdMode = ThresholdMode.Absolute,
            RestMaxHp = 300,
            HealRestTrigger = 250, MinorHealCombatTrigger = 200, MajorHealCombatTrigger = 120, EmergencyHealTrigger = 60,
            MaThresholdMode = ThresholdMode.Absolute,
            HealIfAboveMaResting = 30, HealIfAboveMaCombat = 10,
        }, "a test");
        SettingsSection.Write(profile, "Spells", new SpellsSettings
        {
            MinorHealSpell = "mihe", MajorHealSpell = "mahe", EmergencyHealSpell = "gheal", HpRegenSpell = "rege",
            CureHoldsSpell = "frees", CurePoisonSpell = "cpoi", CureDiseaseSpell = "cdis", CureMajorDiseaseSpell = "gdis",
            CureBlindnessSpell = "cbli", CureHoldsAfterCombat = true, CurePoisonAfterCombat = true,
            CureDiseaseAfterCombat = true, CureBlindnessAfterCombat = true,
            IgnorePoison = true,
        }, "a test");
        SettingsSection.Write(profile, "Party", new PartySettings
        {
            MinorPartyHealSpell = "pmin", MinorPartyHealAoeSpell = "phea", MajorPartyHealSpell = "pmaj",
            MajorPartyHealAoeSpell = "gphe", PartyHealOverTimeSpell = "renw",
            MinorHealMemberThresholdPercent = 65, MajorHealMemberThresholdPercent = 35, AoeMinMembers = 3,
            RequestHealChannel = HealRequestChannel.Gangpath, AnswerOutsideHealRequests = false,
        }, "a test");
        return profile;
    }

    [Fact]
    public void ProfileLoad_MovesEveryHealingSetting_AsItWas()
    {
        CharacterProfile profile = OldProfile();
        LogService log = new();

        Assert.True(ProfileMigrations.Apply(profile, log));

        HealingSettings h = SettingsSection.Read<HealingSettings>(profile, "Healing");
        Assert.Equal(ThresholdMode.Absolute, h.HpThresholdMode);
        Assert.Equal((250, 200, 120, 60), (h.HealRestTrigger, h.MinorHealCombatTrigger, h.MajorHealCombatTrigger, h.EmergencyHealTrigger));
        Assert.Equal(ThresholdMode.Absolute, h.MaThresholdMode);
        Assert.Equal((30, 10), (h.HealIfAboveMaResting, h.HealIfAboveMaCombat));
        Assert.Equal(("mihe", "mahe", "gheal", "rege"), (h.MinorHealSpell, h.MajorHealSpell, h.EmergencyHealSpell, h.HpRegenSpell));
        Assert.Equal(("pmin", "phea", "pmaj", "gphe", "renw"),
            (h.MinorPartyHealSpell, h.MinorPartyHealAoeSpell, h.MajorPartyHealSpell, h.MajorPartyHealAoeSpell, h.PartyHealOverTimeSpell));
        Assert.Equal((65, 35, 3), (h.MinorHealMemberThresholdPercent, h.MajorHealMemberThresholdPercent, h.AoeMinMembers));
        Assert.Equal(HealRequestChannel.Gangpath, h.RequestHealChannel);
        Assert.False(h.AnswerOutsideHealRequests);
        Assert.Equal(("frees", "cpoi", "cdis", "gdis", "cbli"),
            (h.CureHoldsSpell, h.CurePoisonSpell, h.CureDiseaseSpell, h.CureMajorDiseaseSpell, h.CureBlindnessSpell));
        Assert.True(h.CureHoldsAfterCombat && h.CurePoisonAfterCombat && h.CureDiseaseAfterCombat && h.CureBlindnessAfterCombat);

        // What stays in Settings is left where it was.
        Assert.Equal(300, SettingsSection.Read<HealthSettings>(profile, "Health").RestMaxHp);
        Assert.True(SettingsSection.Read<SpellsSettings>(profile, "Spells").IgnorePoison);
        Assert.Single(log.Snapshot(), e => e.Source == "ProfileMigrations" && e.Message.Contains("Healing settings moved"));
    }

    [Fact]
    public void ProfileLoad_RunsOnce_SoAnEditInTheNewWindowIsNeverOverwritten()
    {
        CharacterProfile profile = OldProfile();
        ProfileMigrations.Apply(profile);
        HealingSettings edited = SettingsSection.Read<HealingSettings>(profile, "Healing");
        edited.MinorHealSpell = "newh";
        SettingsSection.Write(profile, "Healing", edited, "a test");
        profile.SchemaVersion = 10;   // even were the version stepped back

        ProfileMigrations.Apply(profile);

        Assert.Equal("newh", SettingsSection.Read<HealingSettings>(profile, "Healing").MinorHealSpell);
    }

    [Fact]
    public void ANewCharacter_GetsNoHealingSectionAndTheOldDefaults()
    {
        CharacterProfile profile = new() { SchemaVersion = 10 };
        LogService log = new();

        ProfileMigrations.Apply(profile, log);

        Assert.False(profile.Settings?.ContainsKey("Healing") == true);
        HealingSettings fresh = new();
        HealthSettings oldHealth = new();
        PartySettings oldParty = new();
        Assert.Equal((oldHealth.HealRestTrigger, oldHealth.MinorHealCombatTrigger, oldHealth.MajorHealCombatTrigger, oldHealth.EmergencyHealTrigger),
            (fresh.HealRestTrigger, fresh.MinorHealCombatTrigger, fresh.MajorHealCombatTrigger, fresh.EmergencyHealTrigger));
        Assert.Equal((oldHealth.HealIfAboveMaResting, oldHealth.HealIfAboveMaCombat), (fresh.HealIfAboveMaResting, fresh.HealIfAboveMaCombat));
        Assert.Equal((oldParty.MinorHealMemberThresholdPercent, oldParty.MajorHealMemberThresholdPercent, oldParty.AoeMinMembers),
            (fresh.MinorHealMemberThresholdPercent, fresh.MajorHealMemberThresholdPercent, fresh.AoeMinMembers));
        Assert.Equal((oldParty.RequestHealChannel, oldParty.AnswerOutsideHealRequests), (fresh.RequestHealChannel, fresh.AnswerOutsideHealRequests));
        Assert.DoesNotContain(log.Snapshot(), e => e.Source == "ProfileMigrations");
    }

    // ----- each combat profile's copy -----

    private static CombatProfileManager Manager(CharacterProfile profile) => new(
        profile: () => profile,
        readCombat: () => SettingsSection.Read<CombatSettings>(profile, "Combat"), writeCombat: _ => { },
        readHealth: () => SettingsSection.Read<HealthSettings>(profile, "Health"), writeHealth: _ => { },
        readSpells: () => SettingsSection.Read<SpellsSettings>(profile, "Spells"), writeSpells: _ => { },
        equipment: () => null, save: () => { },
        readParty: () => SettingsSection.Read<PartySettings>(profile, "Party"),
        readHealing: () => SettingsSection.Read<HealingSettings>(profile, "Healing"),
        writeHealing: h => SettingsSection.Write(profile, "Healing", h, "a test"));

    private static CombatSpellProfile Stored(string name, string minorHeal, int minorTrigger, int aoe)
    {
        CombatSpellProfile p = new() { Name = name };
        p.Spells.MinorHealSpell = minorHeal;
        p.Health.MinorHealCombatTrigger = minorTrigger;
        p.Party.AoeMinMembers = aoe;
        return p;
    }

    [Fact]
    public void EachCombatProfile_KeepsItsOwnHealing()
    {
        CharacterProfile profile = OldProfile();
        profile.CombatProfiles = new CombatProfileSettings
        {
            Profiles = { Stored("melee", "mihe", 200, 3), Stored("caster", "bigh", 90, 5) },
            SchemaVersion = CombatProfileSettings.PerProfileRunBlessPartyVersion,
        };
        profile.CombatProfiles.ActiveId = profile.CombatProfiles.Profiles[0].Id;
        ProfileMigrations.Apply(profile);

        Manager(profile).EnsureSeeded();

        CombatProfileSettings store = profile.CombatProfiles;
        Assert.Equal(CombatProfileSettings.HealingSectionVersion, store.SchemaVersion);
        CombatProfileHealing melee = store.Profiles[0].Healing, caster = store.Profiles[1].Healing;
        Assert.Equal(("mihe", 200, 3), (melee.MinorHealSpell, melee.MinorHealCombatTrigger, melee.AoeMinMembers));   // the active one: the live values
        Assert.Equal("mahe", melee.MajorHealSpell);
        Assert.Equal(("bigh", 90, 5), (caster.MinorHealSpell, caster.MinorHealCombatTrigger, caster.AoeMinMembers));
    }

    [Fact]
    public void AStoreFromBeforeFullLoadouts_GivesEveryProfileTheSharedHealing()
    {
        // Back then every profile used the one live Spells section's heal spells.
        CharacterProfile profile = OldProfile();
        profile.CombatProfiles = new CombatProfileSettings
        {
            Profiles = { new CombatSpellProfile { Name = "a" }, new CombatSpellProfile { Name = "b" } },
            SchemaVersion = 0,
        };
        profile.CombatProfiles.ActiveId = profile.CombatProfiles.Profiles[0].Id;
        ProfileMigrations.Apply(profile);

        Manager(profile).EnsureSeeded();

        Assert.All(profile.CombatProfiles.Profiles, p =>
        {
            Assert.Equal("mihe", p.Healing.MinorHealSpell);
            Assert.Equal(200, p.Healing.MinorHealCombatTrigger);
            Assert.Equal(3, p.Healing.AoeMinMembers);
        });
    }

    [Fact]
    public void AnImport_IsNotBackFilledAgain()
    {
        CharacterProfile profile = OldProfile();
        profile.CombatProfiles = new CombatProfileSettings
        {
            Profiles = { new CombatSpellProfile { Name = "a" }, new CombatSpellProfile { Name = "b" } },
            SchemaVersion = CombatProfileSettings.HealingSectionVersion,
        };
        profile.CombatProfiles.Profiles[1].Healing.MinorHealSpell = "own";
        profile.CombatProfiles.ActiveId = profile.CombatProfiles.Profiles[0].Id;
        ProfileMigrations.Apply(profile);

        Manager(profile).EnsureSeeded();

        Assert.Equal("own", profile.CombatProfiles.Profiles[1].Healing.MinorHealSpell);
    }

    [Theory]
    [InlineData(new[] { CombatProfileGroup.HealthHp, CombatProfileGroup.HealthMana, CombatProfileGroup.HealingRegen }, true)]
    [InlineData(new[] { CombatProfileGroup.HealthHp, CombatProfileGroup.HealingRegen }, false)]
    [InlineData(new[] { CombatProfileGroup.HealingRegen }, false)]
    public void HealingYourself_IsSharedOnlyWhenAllItCameFromWas(CombatProfileGroup[] before, bool selfShared)
    {
        CharacterProfile profile = OldProfile();
        profile.CombatProfiles = new CombatProfileSettings
        {
            Profiles = { new CombatSpellProfile(), new CombatSpellProfile() },
            SchemaVersion = CombatProfileSettings.PerProfileRunBlessPartyVersion,
            SharedGroups = before.Append(CombatProfileGroup.PartyHealing).ToList(),
        };
        profile.CombatProfiles.ActiveId = profile.CombatProfiles.Profiles[0].Id;
        ProfileMigrations.Apply(profile);

        Manager(profile).EnsureSeeded();

        List<CombatProfileGroup> shared = profile.CombatProfiles.SharedGroups!;
        Assert.Equal(selfShared, shared.Contains(CombatProfileGroup.SelfHealing));
        Assert.DoesNotContain(CombatProfileGroup.HealingRegen, shared);
        Assert.Contains(CombatProfileGroup.PartyHealing, shared);
    }

    [Fact]
    public void TheMovedSection_SurvivesASaveAndReload()
    {
        CharacterProfile profile = OldProfile();
        ProfileMigrations.Apply(profile);

        CharacterProfile reloaded = JsonSerializer.Deserialize<CharacterProfile>(
            JsonSerializer.Serialize(profile, JsonStore.Options), JsonStore.Options)!;

        Assert.Equal("gphe", SettingsSection.Read<HealingSettings>(reloaded, "Healing").MajorPartyHealAoeSpell);
        Assert.False(ProfileMigrations.Apply(reloaded));
    }
}
