using MudPlay.Game;
using MudPlay.Game.Combat;
using MudPlay.Game.Spells;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using MudPlay.ViewModels;
using Xunit;

namespace MudPlay.Tests;

// The Party & Healing window: its Healing tab edits the live healing and the active
// combat profile, its frames draw the heal and wait lines from that healing, a click
// on a frame, an ailment chip or a party heal chip queues the next between-round cast
// on the real casting director, and Simulate plays rounds with nothing sent.
public sealed class PartyHealingWindowTests
{
    private sealed class Harness : IDisposable
    {
        public MessageRouter Router { get; } = new();
        public LogService Log { get; } = new();
        public PlayerState Player { get; } = new();
        public PartyState Party { get; } = new();
        public LogDiagnosticState Diagnostics { get; } = new();
        public ManualTimers Timers { get; } = new();
        public CastCoordinator Cast { get; }
        public CastingDirector Director { get; }
        public CombatProfileManager Profiles { get; }
        public CharacterProfile Profile { get; }
        public List<string> CastsSent { get; } = new();
        public List<byte[]> SentBytes { get; } = new();
        public HealingSettings Healing { get; private set; } = new();
        private CombatSettings _combat = new();
        private HealthSettings _health = new();
        private SpellsSettings _spells = new();

        public Harness()
        {
            DefaultPatterns.Seed(Router);
            Cast = new CastCoordinator(Router, Log);
            Cast.SetWireSender(b => SentBytes.Add(b));
            Cast.CastSent += CastsSent.Add;
            Director = new CastingDirector(Player, Cast,
                conditions: null, party: Party,
                readSpells: () => _spells,
                readHealth: () => _health,
                readHealing: () => Healing,
                isEnabled: () => true,
                log: Log);
            Player.MaxHp = 200;
            Player.Hp = 200;
            Player.MaxMa = 100;
            Player.Ma = 100;
            Player.HasPromptData = true;

            Profile = new CharacterProfile
            {
                CombatProfiles = new CombatProfileSettings
                {
                    Profiles =
                    {
                        new CombatSpellProfile { Name = "melee" },
                        new CombatSpellProfile { Name = "caster" },
                    },
                    SchemaVersion = CombatProfileSettings.HealingSectionVersion,
                },
            };
            Profile.CombatProfiles.Profiles[0].Healing.AoeMinMembers = 2;
            Profile.CombatProfiles.Profiles[1].Healing.AoeMinMembers = 4;
            Profile.CombatProfiles.ActiveId = Profile.CombatProfiles.Profiles[0].Id;
            Profiles = new CombatProfileManager(
                profile: () => Profile,
                readCombat: () => _combat, writeCombat: c => _combat = c,
                readHealth: () => _health, writeHealth: h => _health = h,
                readSpells: () => _spells, writeSpells: s => _spells = s,
                equipment: () => null, save: () => { },
                log: Log,
                readHealing: () => Healing, writeHealing: h => Healing = h);
            Profiles.SwitchToIndex(0);
        }

        public PartyViewModel Window(ProfileService? profile = null) => new(Party, wireSender: null, profile,
            new PartyHealingServices(Director, Profiles, Player, Spellbook: null, Log, Diagnostics,
                Settings: null, Tick: null, Arm: Timers.Arm, PreviewHp: () => (Player.MaxHp, false)));

        // Set the healing as the Healing tab would, saved at once.
        public void Edit(Action<HealingSettings> edit) => Profiles.EditHealing(null, edit, "test setup");

        public PartyMember AddMember(string name, int hpPercent, bool self = false)
        {
            PartyMember m = new() { Name = name, BaselineHp = 100, HpPercent = hpPercent, BaselineMp = 100, MpPercent = 100, IsSelf = self };
            Party.Members.Add(m);
            if (!self) Party.IsInParty = true;
            return m;
        }

        public void Dispose()
        {
            Director.Dispose();
            Cast.Dispose();
        }
    }

    private static PartyFrameRowViewModel Row(PartyViewModel vm, string name) => vm.Rows.Single(r => r.Name == name);

    // ----- the Healing tab ------------------------------------------------------

    [Fact]
    public void AnEdit_GoesLiveAndIntoTheActiveProfile_AfterThePause()
    {
        using Harness h = new();
        using PartyViewModel vm = h.Window();
        HealingPanelViewModel tab = vm.Healing!;

        tab.MinorHeal.Spell = "mihe";
        tab.MinorHealCombatTrigger = 65;
        Assert.Null(h.Healing.MinorHealSpell);                  // typed, not yet saved

        h.Timers.Advance(HealingPanelViewModel.EditPause);

        Assert.Equal("mihe", h.Healing.MinorHealSpell);
        Assert.Equal(65, h.Healing.MinorHealCombatTrigger);
        Assert.Equal("mihe", h.Profile.CombatProfiles!.Profiles[0].Healing.MinorHealSpell);
        Assert.Contains(h.Log.Snapshot(), e => e.Message.Contains("Edited in the Party & Healing window") && e.Message.Contains("Minor heal mihe"));
    }

    [Fact]
    public void TheHealOverTimeBoxes_GoLiveAndIntoTheActiveProfile()
    {
        using Harness h = new();
        using PartyViewModel vm = h.Window();
        HealingPanelViewModel tab = vm.Healing!;

        tab.MinorHot.Spell = "rgen";
        tab.MajorHot.Spell = "grgn";
        tab.MinorPartyHot.Spell = "renw";
        tab.MinorPartyHotAoe.Spell = "rejv";
        tab.MajorPartyHot.Spell = "grnw";
        tab.MajorPartyHotAoe.Spell = "mrej";
        h.Timers.Advance(HealingPanelViewModel.EditPause);

        HealingSettings live = h.Healing;
        Assert.Equal(("rgen", "grgn", "renw", "rejv", "grnw", "mrej"),
            (live.HpRegenSpell, live.MajorHealOverTimeSpell, live.PartyHealOverTimeSpell,
             live.MinorPartyHealOverTimeAoeSpell, live.MajorPartyHealOverTimeSpell, live.MajorPartyHealOverTimeAoeSpell));
        CombatProfileHealing saved = h.Profile.CombatProfiles!.Profiles[0].Healing;
        Assert.Equal(("grgn", "rejv", "grnw", "mrej"),
            (saved.MajorHealOverTimeSpell, saved.MinorPartyHealOverTimeAoeSpell, saved.MajorPartyHealOverTimeSpell, saved.MajorPartyHealOverTimeAoeSpell));
    }

    [Fact]
    public void AHealOverTimeLine_FollowsItsBandUntilSet_AndItsCooldownTakesMinutesAndSeconds()
    {
        using Harness h = new();
        using PartyViewModel vm = h.Window();
        HealingPanelViewModel tab = vm.Healing!;

        tab.MinorHealCombatTrigger = 65;
        Assert.Equal(65, tab.MinorHotRow.Line);
        tab.MajorPartyHotAoeRow.Line = 55;
        tab.MinorHotRow.CooldownText = "1:30";
        tab.MajorPartyHotAoeRow.CooldownText = "45";
        h.Timers.Advance(HealingPanelViewModel.EditPause);

        Assert.Equal((null, 55, 90, 45),
            (h.Healing.MinorHealOverTimeTrigger, h.Healing.MajorPartyHealOverTimeAoeMemberPercent,
             h.Healing.MinorHealOverTimeCooldownSec, h.Healing.MajorPartyHealOverTimeAoeCooldownSec));
        Assert.Equal(55, h.Profile.CombatProfiles!.Profiles[0].Healing.MajorPartyHealOverTimeAoeMemberPercent);

        tab.MinorHotRow.CooldownText = "1:3x";
        Assert.True(tab.MinorHotRow.CooldownInvalid);
        tab.MajorPartyHotAoeRow.CooldownText = "";
        h.Timers.Advance(HealingPanelViewModel.EditPause);
        Assert.Equal((90, (int?)null), (h.Healing.MinorHealOverTimeCooldownSec, h.Healing.MajorPartyHealOverTimeAoeCooldownSec));
    }

    [Fact]
    public void ClosingTheWindow_SendsTheEditStillWaiting()
    {
        using Harness h = new();
        PartyViewModel vm = h.Window();
        vm.Healing!.CurePoison.Spell = "cure";

        vm.Dispose();

        Assert.Equal("cure", h.Healing.CurePoisonSpell);
    }

    [Fact]
    public void AProfileChip_SwitchesProfile_AndTheTabShowsItsHealing()
    {
        using Harness h = new();
        using PartyViewModel vm = h.Window();
        HealingPanelViewModel tab = vm.Healing!;
        Assert.Equal(new[] { "melee", "caster" }, tab.ProfileChips.Select(c => c.Name));
        Assert.Equal(2, tab.AoeMinMembers);

        tab.PickProfileCommand.Execute(tab.ProfileChips[1]);

        Assert.Equal(1, h.Profiles.ActiveIndex);
        Assert.Equal(4, tab.AoeMinMembers);
        Assert.True(tab.ProfileChips[1].IsActive);
    }

    [Fact]
    public void UntickingInProfile_SharesTheGroupAcrossProfiles()
    {
        using Harness h = new();
        using PartyViewModel vm = h.Window();
        Assert.True(vm.Healing!.PartyInProfile);

        vm.Healing.PartyInProfile = false;

        Assert.True(h.Profiles.IsShared(CombatProfileGroup.PartyHealing));
        Assert.Equal(2, h.Profile.CombatProfiles!.Profiles[1].Healing.AoeMinMembers);   // the active profile's copy everywhere
    }

    [Fact]
    public void TheHpLines_ShowWhatEachValueMeansInTheOtherUnit()
    {
        using Harness h = new();
        using PartyViewModel vm = h.Window();
        HealingPanelViewModel tab = vm.Healing!;
        tab.MinorHealCombatTrigger = 70;
        Assert.Equal("140/200 (live)", tab.MinorHealConverted);

        tab.HpModeValue = true;
        tab.MinorHealCombatTrigger = 50;

        Assert.Equal("25% (live)", tab.MinorHealConverted);
        h.Timers.Advance(HealingPanelViewModel.EditPause);
        Assert.Equal(ThresholdMode.Absolute, h.Healing.HpThresholdMode);
    }

    // ----- the frames' lines --------------------------------------------------------

    [Fact]
    public void OurRow_DrawsOurOwnHealLines_AndMembersDrawTheMemberLines()
    {
        using Harness h = new();
        h.Edit(x =>
        {
            x.MinorHealSpell = "mihe";
            x.EmergencyHealSpell = "lstr";
            x.MinorPartyHealSpell = "pmih";
            x.HpThresholdMode = ThresholdMode.Absolute;
            x.MinorHealCombatTrigger = 100;          // 100 of our 200 HP
            x.EmergencyHealTrigger = 40;
        });
        h.AddMember("Cidir", 100, self: true);
        h.AddMember("Tank", 100);
        using PartyViewModel vm = h.Window();

        PartyFrameRowViewModel self = Row(vm, "Cidir"), tank = Row(vm, "Tank");
        Assert.Equal(50, self.MinorLine);
        Assert.Equal(-1, self.MajorLine);                       // no Major heal spell: no line
        Assert.Equal(20, self.EmergencyLine);
        Assert.Equal(70, tank.MinorLine);                       // the member threshold, a %
        Assert.Equal(-1, tank.EmergencyLine);                   // emergency is ours only
        Assert.Equal(40, tank.MajorBand);                       // the bar still colours under the major line
    }

    [Fact]
    public void TheWaitLine_ShowsOnMembers_OnlyWhileWeLead()
    {
        using Harness h = new();
        ProfileService profile = TestProfiles.Loaded();
        profile.Current!.Settings ??= new();
        profile.Current.Settings["Party"] = System.Text.Json.JsonSerializer.SerializeToElement(new PartySettings { WaitIfMemberBelowPercent = 55 });
        h.AddMember("Tank", 100);
        using PartyViewModel vm = h.Window(profile);
        Assert.Equal(-1, Row(vm, "Tank").WaitLine);

        h.Party.SelfIsLeader = true;

        Assert.Equal(55, Row(vm, "Tank").WaitLine);
    }

    // The ☰ options are kept per character: a toggle goes into the profile, and the
    // next window opened for it starts from what was saved.
    [Fact]
    public void TheFrameOptions_SaveToTheCharacter_AndTheNextWindowStartsFromThem()
    {
        using Harness h = new();
        ProfileService profile = TestProfiles.Loaded();
        using (PartyViewModel vm = h.Window(profile))
        {
            vm.ShowManaBars = false;
            vm.HpColourByHealLines = false;
            vm.ShowPoisonChip = false;
            vm.AnimateHits = false;
        }

        PartyFrameShow saved = profile.Current!.PartyFrameShow;
        Assert.Equal((false, false, false, false), (saved.ManaBars, saved.HpColourByHealLines, saved.PoisonChip, saved.AnimateHits));
        Assert.True(saved.HpNumbers && saved.ManaNumbers && saved.HeldChip && saved.RankChips && saved.ClassAndLevel);

        using PartyViewModel next = h.Window(profile);
        Assert.Equal((false, false, false, false, true), (next.ShowManaBars, next.HpColourByHealLines, next.ShowPoisonChip, next.AnimateHits, next.ShowDiseaseChip));
    }

    // A member's pool size comes only from their client; until then mana is a percent.
    // Their bar stays once seen, so a caster drained to 0% keeps it.
    [Fact]
    public void AManaBar_StaysAtZero_OnceSeen()
    {
        using Harness h = new();
        PartyMember caster = h.AddMember("Mage", 90);
        caster.BaselineMp = 0;
        caster.MpPercent = 40;
        PartyMember fighter = h.AddMember("Tank", 90);
        fighter.BaselineMp = 0;
        fighter.MpPercent = 0;
        using PartyViewModel vm = h.Window();

        caster.MpPercent = 0;

        Assert.True(Row(vm, "Mage").HasMana);
        Assert.False(Row(vm, "Tank").HasMana);
    }

    // ----- clicks -------------------------------------------------------------------

    [Fact]
    public void AFrameClick_CastsTheClickSpellOnThatMember()
    {
        using Harness h = new();
        h.Edit(x => { x.LeftClickSpell = "mahe"; });
        h.AddMember("Tank", 90);
        using PartyViewModel vm = h.Window();
        Assert.Equal("Left click: mahe on Tank", Row(vm, "Tank").ClickTip);

        vm.ClickFrame(Row(vm, "Tank"), left: true);

        Assert.Equal(new[] { "mahe Tank" }, h.CastsSent);
    }

    [Fact]
    public void AClickWithNoSpellSet_DoesNothing()
    {
        using Harness h = new();
        h.Edit(x => { x.LeftClickSpell = "mahe"; });
        h.AddMember("Tank", 90);
        using PartyViewModel vm = h.Window();

        vm.ClickFrame(Row(vm, "Tank"), left: false);

        Assert.Empty(h.CastsSent);
        Assert.Null(h.Director.PendingOverride);
    }

    [Fact]
    public void AWaitingClick_LightsItsFrame_AndTheSameClickTakesItBack()
    {
        using Harness h = new();
        h.Edit(x => { x.MinorPartyHealSpell = "mihe"; x.RightClickSpell = "mahe"; });
        h.AddMember("Tank", 50);
        using PartyViewModel vm = h.Window();
        h.Director.Evaluate();                                  // this round's slot goes to the due heal
        Assert.Equal(new[] { "mihe Tank" }, h.CastsSent);

        vm.ClickFrame(Row(vm, "Tank"), left: false);
        Assert.Equal("mahe next", Row(vm, "Tank").PendingText);
        Assert.NotNull(vm.PendingText);

        vm.ClickFrame(Row(vm, "Tank"), left: false);
        Assert.Null(h.Director.PendingOverride);
        Assert.Null(Row(vm, "Tank").PendingText);
    }

    [Fact]
    public void AnAilmentChip_CastsItsCure_AndOneWithNoCureOnlyShows()
    {
        using Harness h = new();
        h.Edit(x => { x.CurePoisonSpell = "cure"; });
        PartyMember tank = h.AddMember("Tank", 100);
        tank.Poisoned = true;
        tank.Blinded = true;
        using PartyViewModel vm = h.Window();
        PartyFrameRowViewModel row = Row(vm, "Tank");
        Assert.Null(row.BlindCure);
        Assert.Contains("No Cure blindness spell set", row.BlindTip);

        vm.CureBlindCommand.Execute(row);
        Assert.Empty(h.CastsSent);
        vm.CurePoisonCommand.Execute(row);

        Assert.Equal(new[] { "cure Tank" }, h.CastsSent);
    }

    [Fact]
    public void APartyHealChip_QueuesTheWholePartyHeal_AndShowsOnlyWhenSet()
    {
        using Harness h = new();
        h.AddMember("Tank", 50);
        using PartyViewModel vm = h.Window();
        Assert.False(vm.ShowPartyChips);

        vm.Healing!.MinorPartyAoe.Spell = "phea";
        h.Timers.Advance(HealingPanelViewModel.EditPause);
        Assert.True(vm.ShowPartyChips);
        Assert.Equal("phea", vm.MinorPartySpell);

        vm.PartyHealCommand.Execute("minor");

        Assert.Equal(new[] { "phea" }, h.CastsSent);
    }

    // ----- Simulate -----------------------------------------------------------------

    [Fact]
    public void Simulate_Solo_BringsStandIns_PlaysRounds_AndSendsNothing()
    {
        using Harness h = new();
        h.Edit(x => { x.MinorPartyHealSpell = "mihe"; x.LeftClickSpell = "mahe"; });
        h.AddMember("Cidir", 100, self: true);
        h.Diagnostics.ShowSimulateParty = true;
        using PartyViewModel vm = h.Window();
        Assert.True(vm.ShowSimulate);

        vm.ToggleSimulationCommand.Execute(null);
        Assert.Equal(4, vm.Rows.Count);                         // us and three stand-ins
        PartyFrameRowViewModel standIn = vm.Rows.First(r => r.IsStandIn);
        vm.ClickFrame(standIn, left: true);
        Assert.Equal("mahe next", standIn.PendingText);

        for (int i = 0; i < 5; i++) vm.PlaySimulatedRound();

        Assert.Null(standIn.PendingText);                       // the click went out on the first round
        Assert.Empty(h.CastsSent);
        Assert.Empty(h.SentBytes);
        Assert.Null(h.Director.PendingOverride);

        h.Diagnostics.ShowSimulateParty = false;                // hiding the button ends it
        Assert.False(vm.Simulating);
        Assert.Single(vm.Rows);
    }

    [Fact]
    public void Simulate_KeepsItsOwnRound_WhenTheGameSendsNone()
    {
        using Harness h = new();
        h.AddMember("Cidir", 100, self: true);
        using PartyViewModel vm = h.Window();
        vm.ToggleSimulationCommand.Execute(null);
        List<int> before = vm.Rows.Select(r => r.HpPercent + r.MpPercent).ToList();

        for (int i = 0; i < 6; i++) h.Timers.Advance(TimeSpan.FromSeconds(6));

        Assert.NotEqual(before, vm.Rows.Select(r => r.HpPercent + r.MpPercent).ToList());
    }

    [Fact]
    public void TheSimulation_HealsTheLowestMemberUnderTheLine_WithTheSetSpell()
    {
        PartyHealingSimulation sim = new(seed: 7);
        IReadOnlyList<PartyFrameRowViewModel> rows = PartyHealingSimulation.StandIns(withSelf: false);
        foreach (PartyFrameRowViewModel r in rows) r.MinorBand = 70;
        rows[1].SimulateVitals(30, 100);

        IReadOnlyList<string> events = sim.PlayRound(rows, new HealingSettings { MinorPartyHealSpell = "mihe" });

        Assert.Contains(events, e => e.StartsWith($"minor heal mihe on {rows[1].Name}"));
    }

    [Fact]
    public void TheSimulation_ShowsAilmentChips_FromItsFirstRound()
    {
        PartyHealingSimulation sim = new(seed: 3);
        IReadOnlyList<PartyFrameRowViewModel> rows = PartyHealingSimulation.StandIns(withSelf: true);

        sim.PlayRound(rows, new HealingSettings());

        Assert.Equal(2, rows.Count(r => r.Held || r.Poisoned || r.Diseased || r.Blinded || r.Confused));
    }
}
