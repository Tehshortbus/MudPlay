using MudPlay.Game.Combat;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.ViewModels;
using MudPlay.ViewModels.Settings;
using Xunit;

namespace MudPlay.Tests;

// The healing set in two places: Settings → Healing stages its edits on the Settings
// window's combat profiles until OK, and the Party & Healing window edits the live
// copy at once. Each shows what the other saved. Also the Combat Round Meter's menu,
// which sets the terminal's round table, and the meter showing its options as saved
// from Settings.
public sealed class HealingSettingsMirrorTests
{
    private sealed class Harness : IDisposable
    {
        public ProfileService Profile { get; } = TestProfiles.Service();
        public CombatProfileManager Live { get; }
        public HealingSettings Healing { get; private set; } = new() { AoeMinMembers = 2 };
        public ManualTimers Timers { get; } = new();
        public CombatProfileStagingSession Session { get; }
        public HealingSectionViewModel SettingsTab { get; }
        public HealingPanelViewModel PartyWindowTab { get; }

        public Harness()
        {
            Profile.LoadDefaultProfile();
            CombatProfileSettings store = new()
            {
                Profiles =
                {
                    new CombatSpellProfile { Name = "melee" },
                    new CombatSpellProfile { Name = "caster" },
                },
                SchemaVersion = CombatProfileSettings.HealingSectionVersion,
            };
            store.Profiles[0].Healing.AoeMinMembers = 2;
            store.Profiles[1].Healing.AoeMinMembers = 4;
            store.ActiveId = store.Profiles[0].Id;
            Profile.Current!.CombatProfiles = store;
            Live = new CombatProfileManager(
                profile: () => Profile.Current,
                readCombat: () => new CombatSettings(), writeCombat: _ => { },
                readHealth: () => new HealthSettings(), writeHealth: _ => { },
                readSpells: () => new SpellsSettings(), writeSpells: _ => { },
                equipment: () => null, save: () => { },
                readHealing: () => Healing.Clone(), writeHealing: h => Healing = h);
            Session = new CombatProfileStagingSession(Live, Profile, () => null);
            SettingsTab = new HealingSectionViewModel(Session, Profile, spellbook: null);
            PartyWindowTab = new HealingPanelViewModel(Live, spellbook: null, Timers.Arm);
        }

        // A Party & Healing window edit, sent after its pause.
        public void EditInPartyWindow(Action<HealingPanelViewModel> edit)
        {
            edit(PartyWindowTab);
            Timers.Advance(HealingPanelViewModel.EditPause);
        }

        public void Dispose()
        {
            PartyWindowTab.Dispose();
            SettingsTab.Dispose();
            Session.Dispose();
        }
    }

    [Fact]
    public void ASettingsEdit_WaitsForOk_ThenShowsInThePartyHealingWindow()
    {
        using Harness h = new();

        h.SettingsTab.Panel.MinorHeal.Spell = "mihe";
        h.SettingsTab.Panel.AoeMinMembers = 3;

        Assert.True(h.SettingsTab.IsDirty);
        Assert.Null(h.Healing.MinorHealSpell);
        Assert.Equal(2, h.PartyWindowTab.AoeMinMembers);

        h.SettingsTab.Apply();

        Assert.False(h.SettingsTab.IsDirty);
        Assert.Equal("mihe", h.Healing.MinorHealSpell);
        Assert.Equal(3, h.Healing.AoeMinMembers);
        Assert.Equal("mihe", h.Profile.Current!.CombatProfiles!.Profiles[0].Healing.MinorHealSpell);
        Assert.Equal("mihe", h.PartyWindowTab.MinorHeal.Spell);
        Assert.Equal(3, h.PartyWindowTab.AoeMinMembers);
    }

    [Fact]
    public void AProfileAddedInSettings_GetsItsHealingBeforeItIsSaved()
    {
        using Harness h = new();

        h.SettingsTab.ChipBar.AddProfileCommand.Execute(null);
        h.SettingsTab.Panel.AoeMinMembers = 5;
        h.SettingsTab.Panel.MajorHeal.Spell = "mahe";
        h.SettingsTab.Apply();

        IReadOnlyList<CombatSpellProfile> stored = h.Profile.Current!.CombatProfiles!.Profiles;
        Assert.Equal(3, stored.Count);
        Assert.Equal(5, stored[2].Healing.AoeMinMembers);
        Assert.Equal("mahe", stored[2].Healing.MajorHealSpell);
        Assert.Equal(2, stored[0].Healing.AoeMinMembers);
        Assert.Null(stored[0].Healing.MajorHealSpell);
        // The new profile is the one saved active, so its healing is live.
        Assert.Equal(5, h.Healing.AoeMinMembers);
        Assert.Equal("mahe", h.PartyWindowTab.MajorHeal.Spell);
    }

    [Fact]
    public void AChipSwitchInSettings_ShowsThatProfilesHealing()
    {
        using Harness h = new();

        h.SettingsTab.ChipBar.Chips[1].SwitchCommand.Execute(null);

        Assert.Equal(4, h.SettingsTab.Panel.AoeMinMembers);
        Assert.Equal(2, h.Healing.AoeMinMembers);
    }

    [Fact]
    public void APartyHealingWindowEdit_ShowsInSettings_UntilSettingsHasEditsOfItsOwn()
    {
        using Harness h = new();

        h.EditInPartyWindow(t => t.AoeMinMembers = 3);
        Assert.Equal(3, h.SettingsTab.Panel.AoeMinMembers);
        Assert.False(h.SettingsTab.IsDirty);

        // Once Settings has its own edit, a later Party & Healing window edit no longer
        // replaces what Settings shows, and OK saves what Settings shows.
        h.SettingsTab.Panel.CurePoison.Spell = "cpoi";
        h.EditInPartyWindow(t => t.AoeMinMembers = 4);
        Assert.Equal(3, h.SettingsTab.Panel.AoeMinMembers);

        h.SettingsTab.Apply();
        Assert.Equal(3, h.Healing.AoeMinMembers);
        Assert.Equal("cpoi", h.Healing.CurePoisonSpell);
        Assert.Equal(3, h.PartyWindowTab.AoeMinMembers);
    }

    [Fact]
    public void CancelInSettings_DropsItsHealingEdits()
    {
        using Harness h = new();

        h.SettingsTab.Panel.MinorHeal.Spell = "mihe";
        h.SettingsTab.Discard();

        Assert.False(h.SettingsTab.IsDirty);
        Assert.True(string.IsNullOrEmpty(h.SettingsTab.Panel.MinorHeal.Spell));
        Assert.Null(h.Healing.MinorHealSpell);
    }

    [Fact]
    public void AnInProfileBoxInSettings_IsSavedWithOk()
    {
        using Harness h = new();

        h.SettingsTab.Panel.PartyInProfile = false;
        Assert.False(h.Live.IsShared(CombatProfileGroup.PartyHealing));
        Assert.True(h.SettingsTab.IsDirty);

        h.SettingsTab.Apply();
        Assert.True(h.Live.IsShared(CombatProfileGroup.PartyHealing));
        Assert.All(h.Profile.Current!.CombatProfiles!.Profiles, p => Assert.Equal(2, p.Healing.AoeMinMembers));
        Assert.False(h.PartyWindowTab.PartyInProfile);
    }

    // ----- the Combat Round Meter's menu ------------------------------------

    private static (ProfileService Profile, CombatRoundMeterViewModel Meter) Meter()
    {
        ProfileService profile = TestProfiles.Service();
        profile.LoadDefaultProfile();
        profile.UpdateSection<CombatSettings>("Combat", c => c.ShowCombatRoundTotals = true);
        CombatEncounterLog log = new(profile, _ => false,
            () => SettingsSection.Read<RoundTotalsWindowSettings>(profile.Current, RoundTotalsWindowSettings.SectionKey));
        return (profile, new CombatRoundMeterViewModel(log, profile, new SettingsService()));
    }

    [Fact]
    public void TheMetersMenu_SetsTheTerminalTable_KeepingTheOtherRows()
    {
        var (profile, meter) = Meter();
        using CombatRoundMeterViewModel _ = meter;

        meter.PrintsParty = false;
        meter.PrintsEachMonster = true;
        meter.PrintsRounds = false;

        CombatSettings saved = SettingsSection.Read<CombatSettings>(profile.Current, "Combat");
        Assert.False(saved.ShowCombatRoundTotals);
        Assert.False(saved.ShowCombatRoundTotalsParty);
        Assert.True(saved.ShowCombatRoundTotalsSelf);
        Assert.True(saved.ShowCombatRoundTotalsPlayers);
        Assert.True(saved.ShowCombatRoundTotalsMonsters);
        Assert.True(saved.ShowCombatRoundTotalsEachMonster);

        // Turned back on, the rows are as they were left.
        meter.PrintsRounds = true;
        Assert.False(meter.PrintsParty);
        Assert.True(meter.PrintsSelf);
    }

    [Fact]
    public void TheMetersOptions_SavedFromSettings_ShowInTheOpenMeter()
    {
        var (profile, meter) = Meter();
        using CombatRoundMeterViewModel _ = meter;
        Assert.False(meter.ShowTaken);

        // What Settings → Combat's OK writes for the meter's boxes.
        profile.UpdateSection<RoundTotalsWindowSettings>(RoundTotalsWindowSettings.SectionKey, s =>
        {
            s.ShowTaken = true;
            s.ShowParty = false;
        });

        Assert.True(meter.ShowTaken);
        Assert.False(meter.ShowParty);
    }
}
