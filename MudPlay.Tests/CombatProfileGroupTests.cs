using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using MudPlay.Game.Combat;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.ViewModels.Settings;
using Xunit;

namespace MudPlay.Tests;

// "Include in combat profile" groups: each Settings header a combat profile can
// carry can be shared across every profile instead.
public sealed class CombatProfileGroupTests
{
    // ----- completeness: every profile field belongs to exactly one group -----

    // Fields kept only so the one-time move into the healing section can read an old
    // profile; nothing reads them after it, so no group carries them.
    private static readonly string[] Legacy =
    {
        "Party",
        "Spells.MinorHealSpell", "Spells.MajorHealSpell", "Spells.EmergencyHealSpell", "Spells.HpRegenSpell",
        "Health.HealRestTrigger", "Health.MinorHealCombatTrigger", "Health.MajorHealCombatTrigger",
        "Health.EmergencyHealTrigger", "Health.HealIfAboveMaResting", "Health.HealIfAboveMaCombat",
    };

    // Flatten a profile to path → JSON value, descending into the nested settings
    // objects a profile carries.
    private static Dictionary<string, string> Flatten(CombatSpellProfile p)
    {
        var map = new Dictionary<string, string>();
        void Walk(object obj, string prefix)
        {
            foreach (PropertyInfo prop in obj.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!prop.CanWrite || prop.GetIndexParameters().Length > 0) continue;
                object? v = prop.GetValue(obj);
                string path = prefix + prop.Name;
                if (v is HealthSettings or CombatProfileSpells or CombatProfileHealing)
                    Walk(v, path + ".");
                else
                    map[path] = JsonSerializer.Serialize(v);
            }
        }
        Walk(p, "");
        foreach (string legacy in Legacy) map.Remove(legacy);
        map.Remove("Id");
        map.Remove("Name");
        return map;
    }

    // A profile whose every field differs from a fresh one.
    private static CombatSpellProfile Distinct()
    {
        var p = new CombatSpellProfile();
        void Fill(object obj)
        {
            foreach (PropertyInfo prop in obj.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!prop.CanWrite || prop.Name is "Id" or "Name") continue;
                Type t = prop.PropertyType;
                object? cur = prop.GetValue(obj);
                if (cur is HealthSettings or CombatProfileSpells or CombatProfileHealing) { Fill(cur); continue; }
                if (cur is CombatSpellSlot slot) { Fill(slot); continue; }
                if (t == typeof(bool)) prop.SetValue(obj, !(bool)cur!);
                else if (t == typeof(int)) prop.SetValue(obj, (int)cur! + 7);
                else if (t == typeof(int?)) prop.SetValue(obj, ((int?)cur ?? 0) + 7);
                else if (t == typeof(string)) prop.SetValue(obj, "x" + prop.Name);
                else if (t.IsEnum)
                {
                    Array values = Enum.GetValues(t);
                    prop.SetValue(obj, values.Cast<object>().First(v => !v.Equals(cur)));
                }
            }
        }
        Fill(p);
        return p;
    }

    [Fact]
    public void EveryProfileField_BelongsToExactlyOneGroup()
    {
        CombatSpellProfile src = Distinct();
        Dictionary<string, string> fresh = Flatten(new CombatSpellProfile());
        Dictionary<string, string> full = Flatten(src);
        HashSet<string> needed = full.Where(kv => fresh[kv.Key] != kv.Value).Select(kv => kv.Key).ToHashSet();
        Assert.Equal(fresh.Count, needed.Count);   // the fixture really changed every field

        var owner = new Dictionary<string, CombatProfileGroup>();
        var everyGroup = new CombatSpellProfile();
        foreach (CombatProfileGroup g in Enum.GetValues<CombatProfileGroup>())
        {
            var target = new CombatSpellProfile();
            CombatProfileGroupCopy.Copy(g, src, target);
            CombatProfileGroupCopy.Copy(g, src, everyGroup);
            foreach (var kv in Flatten(target).Where(kv => fresh[kv.Key] != kv.Value))
            {
                Assert.False(owner.ContainsKey(kv.Key), $"{kv.Key} is copied by both {owner.GetValueOrDefault(kv.Key)} and {g}");
                owner[kv.Key] = g;
            }
        }
        Assert.Empty(needed.Except(owner.Keys));   // a field no group copies would never share
        // Copying every group reproduces the profile exactly, down to each spell slot's
        // own fields (Ignore mana's FireRegardlessOfMana): a slot field the copy drops
        // would otherwise pass, the slot still differing from a fresh one by its name.
        Assert.Equal(full, Flatten(everyGroup));
    }

    // ----- manager: a live switch -----

    private static (CharacterProfile Profile, CombatProfileManager Mgr, Func<CombatSettings> Live, Func<HealingSettings> LiveHealing)
        TwoProfiles()
    {
        CombatSettings combat = new();
        HealthSettings health = new();
        SpellsSettings spells = new();
        HealingSettings healing = new();
        CharacterProfile profile = new()
        {
            CombatProfiles = new CombatProfileSettings
            {
                Profiles =
                {
                    new CombatSpellProfile { Name = "melee", DoBackstab = true, KillAllEngaged = true },
                    new CombatSpellProfile { Name = "caster", DoBackstab = false, KillAllEngaged = false },
                },
                SchemaVersion = CombatProfileSettings.HealingSectionVersion,
            },
        };
        profile.CombatProfiles.Profiles[0].Healing.AoeMinMembers = 2;
        profile.CombatProfiles.Profiles[1].Healing.AoeMinMembers = 4;
        profile.CombatProfiles.ActiveId = profile.CombatProfiles.Profiles[0].Id;
        CombatProfileManager mgr = new(
            profile: () => profile,
            readCombat: () => combat, writeCombat: c => combat = c,
            readHealth: () => health, writeHealth: h => health = h,
            readSpells: () => spells, writeSpells: s => spells = s,
            equipment: () => null, save: () => { },
            readHealing: () => healing, writeHealing: h => healing = h);
        mgr.SwitchToIndex(0);
        return (profile, mgr, () => combat, () => healing);
    }

    [Fact]
    public void Switch_SwapsIncludedGroups()
    {
        var (_, mgr, live, healing) = TwoProfiles();
        mgr.SwitchToIndex(1);
        Assert.False(live().DoBackstab);
        Assert.Equal(4, healing().AoeMinMembers);
    }

    // What a Settings commit stores for a shared group: the flag, and the active
    // profile's values copied into every profile.
    private static void Share(CharacterProfile profile, params CombatProfileGroup[] groups)
    {
        CombatProfileSettings s = profile.CombatProfiles!;
        s.SharedGroups = groups.ToList();
        CombatProfileGroupCopy.SyncShared(groups, s.Profiles[0], s.Profiles);
    }

    [Fact]
    public void SharedGroup_StaysPutAcrossASwitch()
    {
        var (profile, mgr, live, healing) = TwoProfiles();
        Share(profile, CombatProfileGroup.Backstab, CombatProfileGroup.PartyHealing);

        mgr.SwitchToIndex(1);
        Assert.True(live().DoBackstab);                 // shared: unchanged
        Assert.Equal(2, healing().AoeMinMembers);       // shared: unchanged
        Assert.False(live().KillAllEngaged);            // Room thresholds still per profile
    }

    [Fact]
    public void SharedGroup_EditedInThePartyHealingWindow_ReachesEveryProfile()
    {
        var (profile, mgr, _, healing) = TwoProfiles();
        Share(profile, CombatProfileGroup.PartyHealing);
        mgr.EditHealing(CombatProfileGroup.PartyHealing, h => h.AoeMinMembers = 5, "AOE member count 5");

        Assert.All(profile.CombatProfiles!.Profiles, p => Assert.Equal(5, p.Healing.AoeMinMembers));
        mgr.SwitchToIndex(1);
        Assert.Equal(5, healing().AoeMinMembers);
    }

    [Fact]
    public void PerProfileGroup_EditedInThePartyHealingWindow_StaysWithTheActiveProfile()
    {
        var (profile, mgr, _, healing) = TwoProfiles();
        mgr.EditHealing(CombatProfileGroup.PartyHealing, h => h.AoeMinMembers = 3, "AOE member count 3");

        Assert.Equal(3, profile.CombatProfiles!.Profiles[0].Healing.AoeMinMembers);
        Assert.Equal(4, profile.CombatProfiles.Profiles[1].Healing.AoeMinMembers);
        mgr.SwitchToIndex(1);
        Assert.Equal(4, healing().AoeMinMembers);
        mgr.SwitchToIndex(0);
        Assert.Equal(3, healing().AoeMinMembers);
    }

    [Fact]
    public void PerCharacterHealing_IsNotSwappedByAProfileSwitch()
    {
        // The cures belong to the character, not to a combat profile.
        var (_, mgr, _, healing) = TwoProfiles();
        mgr.EditHealing(null, h => h.CurePoisonSpell = "cpoi", "Cure poison cpoi");

        mgr.SwitchToIndex(1);
        Assert.Equal("cpoi", healing().CurePoisonSpell);
    }

    [Fact]
    public void SetShared_CopiesTheActiveProfilesHealingToEveryProfile()
    {
        var (profile, mgr, _, _) = TwoProfiles();
        mgr.SetShared(CombatProfileGroup.PartyHealing, shared: true);

        Assert.True(mgr.IsShared(CombatProfileGroup.PartyHealing));
        Assert.All(profile.CombatProfiles!.Profiles, p => Assert.Equal(2, p.Healing.AoeMinMembers));
    }

    // ----- Settings-window staging -----

    private static (ProfileService Profile, CombatProfileManager Bound, Func<HealingSettings> Live) Bound(int liveAoe = 2)
    {
        ProfileService profile = TestProfiles.Service();
        profile.LoadDefaultProfile();
        var (store, _, _, _) = TwoProfiles();
        profile.Current!.CombatProfiles = store.CombatProfiles;
        HealingSettings live = new() { AoeMinMembers = liveAoe };
        CombatProfileManager bound = new(
            profile: () => profile.Current,
            readCombat: () => new CombatSettings(), writeCombat: _ => { },
            readHealth: () => new HealthSettings(), writeHealth: _ => { },
            readSpells: () => new SpellsSettings(), writeSpells: _ => { },
            equipment: () => null, save: () => { },
            readHealing: () => live, writeHealing: h => live = h);
        return (profile, bound, () => live);
    }

    [Fact]
    public void Staging_SharedFlagsSurviveASave()
    {
        var (profile, bound, _) = Bound();
        using CombatProfileStagingSession session = new(bound, profile, () => null);

        session.SetShared(CombatProfileGroup.Backstab, shared: true);
        session.CommitIfDirty();

        Assert.True(profile.Current!.CombatProfiles!.SharedGroups?.Contains(CombatProfileGroup.Backstab) == true);
        Assert.All(profile.Current.CombatProfiles.Profiles, p => Assert.True(p.DoBackstab));
    }

    [Fact]
    public void Staging_ReIncluding_StartsEveryProfileFromTheSharedValue()
    {
        var (profile, bound, _) = Bound();
        using CombatProfileStagingSession session = new(bound, profile, () => null);

        session.SetShared(CombatProfileGroup.Backstab, shared: true);
        session.SetShared(CombatProfileGroup.Backstab, shared: false);
        session.CommitIfDirty();

        Assert.False(profile.Current!.CombatProfiles!.SharedGroups?.Contains(CombatProfileGroup.Backstab) == true);
        Assert.All(profile.Current.CombatProfiles.Profiles, p => Assert.True(p.DoBackstab));
    }

    [Fact]
    public void Staging_ChipSwitch_CarriesSharedGroups()
    {
        var (profile, bound, _) = Bound();
        using CombatProfileStagingSession session = new(bound, profile, () => null);

        session.SetShared(CombatProfileGroup.Backstab, shared: true);
        session.Active.DoBackstab = false;              // edited on screen after sharing
        session.SwitchTo(1);

        Assert.False(session.Active.DoBackstab);        // the shared value followed the switch
        Assert.False(session.Active.KillAllEngaged);    // per-profile stays the caster's
    }

    [Fact]
    public void Staging_StartsTheActiveProfileFromTheLiveHealing()
    {
        var (profile, bound, _) = Bound(liveAoe: 5);
        using CombatProfileStagingSession session = new(bound, profile, () => null);

        Assert.Equal(5, session.Active.Healing.AoeMinMembers);
    }

    [Fact]
    public void Staging_CommitKeepsHealingEditedInThePartyHealingWindowMeanwhile()
    {
        // Settings is open while the Party & Healing window edits healing and shares a
        // group; the Settings Save must not write its older copy back over either.
        var (profile, bound, live) = Bound();
        using CombatProfileStagingSession session = new(bound, profile, () => null);

        bound.EditHealing(CombatProfileGroup.PartyHealing, h => h.AoeMinMembers = 6, "AOE member count 6");
        bound.SetShared(CombatProfileGroup.SelfHealing, shared: true);
        session.SetShared(CombatProfileGroup.Backstab, shared: true);
        session.CommitIfDirty();

        CombatProfileSettings stored = profile.Current!.CombatProfiles!;
        Assert.Equal(6, stored.Profiles[0].Healing.AoeMinMembers);
        Assert.Equal(6, live().AoeMinMembers);
        Assert.Contains(CombatProfileGroup.SelfHealing, stored.SharedGroups!);
        Assert.Contains(CombatProfileGroup.Backstab, stored.SharedGroups!);
    }

    [Fact]
    public void Staging_ChipSwitchAndSave_MakesTheNewActiveProfilesHealingLive()
    {
        var (profile, bound, live) = Bound();
        using CombatProfileStagingSession session = new(bound, profile, () => null);

        session.SwitchTo(1);
        session.CommitIfDirty();

        Assert.Equal(4, live().AoeMinMembers);
    }
}
