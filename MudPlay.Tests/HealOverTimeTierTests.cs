using MudPlay.Game;
using MudPlay.Game.Conditions;
using MudPlay.Game.Spells;
using MudPlay.Models.GameData;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using Xunit;

namespace MudPlay.Tests;

// The Minor and Major heals over time, for us, for one member and for the whole party
// (user, 2026-12-26). Each goes ahead of its band's direct heal while it isn't running,
// and the direct heal tops up while it ticks; an emergency is always the direct heal; a
// running Major one covers the minor band; a Minor one never strips a running Major one;
// the party's AoE one goes ahead of ours.
public sealed class HealOverTimeTierTests
{
    private sealed class Rig : IDisposable
    {
        public MessageRouter Router { get; } = new();
        public LogService Log { get; } = new();
        public PlayerState State { get; } = new();
        public PartyState Party { get; } = new();
        public MessageStore Messages { get; } = new();
        public ServerFeed Server { get; }
        public ConditionTracker Conditions { get; }
        public CastCoordinator Cast { get; }
        public CastingDirector Director { get; }
        public List<string> CastsSent { get; } = new();
        public SpellsSettings Spells { get; } = new();
        public HealthSettings Health { get; } = new();
        public HealingSettings Healing { get; } = new()
        {
            MinorHealSpell = "mihe",
            MajorHealSpell = "mahe",
            MinorHealCombatTrigger = 70,
            MajorHealCombatTrigger = 40,
            EmergencyHealTrigger = 20,
            MinorHealMemberThresholdPercent = 70,
            MajorHealMemberThresholdPercent = 40,
        };
        public Dictionary<string, string[]> Removes { get; } = new(StringComparer.OrdinalIgnoreCase);
        public DateTime Now { get; set; } = new(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);

        // Self ones confirm on their applied line; single-target ones on a caster line
        // naming the member; the AoE ones land on everyone and time from the send.
        private static readonly Dictionary<string, (string Caster, long Seconds)> Durations = new()
        {
            ["rgen"] = ("", 300),
            ["grgn"] = ("", 300),
            ["renw"] = ("You cast renewal on {target}!", 300),
            ["grnw"] = ("You cast greater renewal on {target}!", 300),
            ["rejv"] = ("", 300),
            ["mrej"] = ("", 300),
        };

        public Rig()
        {
            DefaultPatterns.Seed(Router);
            Server = new ServerFeed(Router);
            Conditions = new ConditionTracker(Messages, Log);
            Conditions.AttachLineExtractor(Server.Lines);
            Cast = new CastCoordinator(Router, Log);
            Cast.SetWireSender(_ => { });
            Cast.CastSent += CastsSent.Add;
            Director = new CastingDirector(State, Cast, Conditions, party: Party,
                readSpells: () => Spells,
                readHealth: () => Health,
                readHealing: () => Healing,
                isEnabled: () => true,
                log: Log,
                now: () => Now);
            Director.AttachLineExtractor(Server.Lines);
            Director.SetBuffDurationSources(
                code => Durations.TryGetValue(code.Trim(), out var d) ? (d.Caster, d.Seconds) : null,
                record => record.Name,
                removesShortsFor: code => Removes.TryGetValue(code.Trim(), out string[]? v) ? v : Array.Empty<string>());
            Director.SetPartyWideBuffCheck(code => code.Trim() is "rejv" or "mrej");
            Record("rgen", "You begin to regenerate.");
            Record("grgn", "You feel a surge of regeneration.");
            State.MaxHp = 100;
            State.Hp = 100;
            State.MaxMa = 100;
            State.Ma = 100;
            State.HasPromptData = true;
        }

        private void Record(string name, string applied) =>
            Messages.Messages.Add(new MessageRecord(
                Id: MessageRecord.ComputeId(name, "", "", "", applied, ""),
                Name: name, Flags: MessageFlags.None, RawFlagsHex: 0,
                CasterMessage: string.Empty, TargetMessage: string.Empty, WitnessMessage: string.Empty,
                AppliedMessage: applied, AppliedEndsWith: string.Empty));

        public PartyMember Member(string name, int hpPercent, bool self = false)
        {
            PartyMember m = new()
            {
                Name = name, BaselineHp = 100, HpPercent = hpPercent,
                BaselineMp = 100, MpPercent = 100, IsSelf = self,
            };
            Party.Members.Add(m);
            Party.IsInParty = true;
            return m;
        }

        public void Fighting(int hp)
        {
            State.InCombat = true;
            State.Hp = hp;
        }

        public void NextRound()
        {
            Now += TimeSpan.FromSeconds(5);
            Cast.OnCombatTick();
            Director.NotifyRoundComplete();
            Director.Evaluate();
        }

        public void Dispose()
        {
            Director.Dispose();
            Cast.Dispose();
            Conditions.Dispose();
        }
    }

    // ----- healing yourself ------------------------------------------------

    [Fact]
    public void InTheMajorBand_TheMajorHealOverTimeGoesFirst_ThenTheMajorHealWhileItRuns()
    {
        using Rig r = new();
        r.Healing.MajorHealOverTimeSpell = "grgn";

        r.Fighting(hp: 30);
        Assert.Equal(new[] { "grgn" }, r.CastsSent);

        r.Server.Line("You feel a surge of regeneration.");
        r.NextRound();
        Assert.Equal(new[] { "grgn", "mahe" }, r.CastsSent);
    }

    [Fact]
    public void UnderTheEmergencyLine_OnlyTheDirectHealGoes()
    {
        using Rig r = new();
        r.Healing.MajorHealOverTimeSpell = "grgn";
        r.Healing.EmergencyHealSpell = "ghea";

        r.Fighting(hp: 15);

        Assert.Equal(new[] { "ghea" }, r.CastsSent);
    }

    [Fact]
    public void InTheMinorBand_ARunningMajorHealOverTime_LeavesItToTheMinorHeal()
    {
        using Rig r = new();
        r.Healing.HpRegenSpell = "rgen";
        r.Healing.MajorHealOverTimeSpell = "grgn";
        r.Fighting(hp: 30);
        r.Server.Line("You feel a surge of regeneration.");

        r.State.Hp = 60;
        r.NextRound();

        Assert.Equal(new[] { "grgn", "mihe" }, r.CastsSent);
    }

    [Fact]
    public void OurHealOverTime_WaitsForTheParty_s_ThenGoesNextRound()
    {
        using Rig r = new();
        r.Healing.HpRegenSpell = "rgen";
        r.Healing.MinorPartyHealOverTimeAoeSpell = "rejv";
        r.Spells.PriorityMinorSelfHeal = 0;        // ours ranked ahead of the party's
        r.Member("Me", hpPercent: 60, self: true);
        r.Member("Tank", hpPercent: 60);

        r.Fighting(hp: 60);
        Assert.Equal(new[] { "rejv" }, r.CastsSent);

        r.NextRound();
        Assert.Equal(new[] { "rejv", "rgen" }, r.CastsSent);
    }

    // ----- healing the party -----------------------------------------------

    [Fact]
    public void ThePartyHealOverTime_GoesAheadOfThePartyHeal_AndIsNotRecastWhileItRuns()
    {
        using Rig r = new();
        r.Healing.MinorPartyHealOverTimeAoeSpell = "rejv";
        r.Healing.MinorPartyHealAoeSpell = "hrai";
        r.Member("Tank", hpPercent: 60);
        r.Member("Bard", hpPercent: 60);

        r.Director.Evaluate();
        Assert.Equal(new[] { "rejv" }, r.CastsSent);

        r.NextRound();
        Assert.Equal(new[] { "rejv", "hrai" }, r.CastsSent);
    }

    [Fact]
    public void AMinorPartyHealOverTime_IsHeld_WhereItWouldStripARunningMajorOne()
    {
        using Rig r = new();
        r.Healing.MajorHealOverTimeSpell = "grgn";
        r.Healing.MinorPartyHealOverTimeAoeSpell = "rejv";
        r.Healing.MinorPartyHealAoeSpell = "hrai";
        r.Removes["rejv"] = new[] { "grgn" };
        r.Member("Me", hpPercent: 100, self: true);
        r.Director.NoteManualBuffCast("grgn");     // our Major heal over time, typed by hand
        r.Member("Tank", hpPercent: 60);
        r.Member("Bard", hpPercent: 60);

        r.Director.Evaluate();

        Assert.Equal(new[] { "hrai" }, r.CastsSent);
        Assert.Equal("rejv held: it would strip grgn, which is still running", r.Director.LastHotHeld);
    }

    [Fact]
    public void AMajorPartyHealOverTime_IsCastOverARunningMinorOneItStrips()
    {
        using Rig r = new();
        r.Healing.MinorPartyHealOverTimeAoeSpell = "rejv";
        r.Healing.MajorPartyHealOverTimeAoeSpell = "mrej";
        r.Removes["mrej"] = new[] { "rejv" };
        r.Member("Tank", hpPercent: 60);
        r.Member("Bard", hpPercent: 60);
        r.Director.Evaluate();
        Assert.Equal(new[] { "rejv" }, r.CastsSent);

        r.Party.Members[0].HpPercent = 30;
        r.Party.Members[1].HpPercent = 30;
        r.NextRound();

        Assert.Equal(new[] { "rejv", "mrej" }, r.CastsSent);
    }

    [Fact]
    public void AMajorHealOverTime_GoesOnTheLowestMemberUnderTheMajorLine_ThenTheMajorHeal()
    {
        using Rig r = new();
        r.Healing.MajorPartyHealOverTimeSpell = "grnw";
        r.Healing.MajorPartyHealSpell = "grme";
        r.Member("Tank", hpPercent: 30);

        r.Director.Evaluate();
        Assert.Equal(new[] { "grnw Tank" }, r.CastsSent);

        r.Server.Line("You cast greater renewal on Tank!");
        r.NextRound();
        Assert.Equal(new[] { "grnw Tank", "grme Tank" }, r.CastsSent);
        Assert.Contains(r.Director.DescribeRunningHots(), l => l == "grnw: running on tank");
    }

    [Fact]
    public void AMemberWithAMajorHealOverTimeRunning_GetsTheMinorHeal_NotTheMinorHealOverTime()
    {
        using Rig r = new();
        r.Healing.MajorPartyHealOverTimeSpell = "grnw";
        r.Healing.PartyHealOverTimeSpell = "renw";
        r.Healing.MinorPartyHealSpell = "mend";
        PartyMember tank = r.Member("Tank", hpPercent: 30);
        r.Director.Evaluate();
        r.Server.Line("You cast greater renewal on Tank!");

        tank.HpPercent = 60;
        r.NextRound();

        Assert.Equal(new[] { "grnw Tank", "mend Tank" }, r.CastsSent);
    }

    // ----- each slot's cooldown and line -----------------------------------

    [Fact]
    public void ACooldownShorterThanTheDuration_RecastsItOnceTheCooldownHasRun()
    {
        using Rig r = new();
        r.Healing.MajorHealOverTimeSpell = "grgn";
        r.Healing.MajorHealOverTimeCooldownSec = 10;
        r.Fighting(hp: 30);
        r.Server.Line("You feel a surge of regeneration.");

        r.NextRound();                              // 5 s into its 10 s cooldown
        r.NextRound();                              // 10 s: the cooldown has run

        Assert.Equal(new[] { "grgn", "mahe", "grgn" }, r.CastsSent);
    }

    [Fact]
    public void ACooldownLongerThanTheDuration_WaitsItOutAfterTheSpellHasEnded()
    {
        using Rig r = new();
        r.Healing.MajorHealOverTimeSpell = "grgn";
        r.Healing.MajorHealOverTimeCooldownSec = 600;
        r.Fighting(hp: 30);
        r.Server.Line("You feel a surge of regeneration.");

        r.Now += TimeSpan.FromSeconds(400);         // its 300 s have run out
        r.NextRound();

        Assert.Equal(new[] { "grgn", "mahe" }, r.CastsSent);
    }

    [Fact]
    public void ARefusedCast_StartsNoCooldown()
    {
        using Rig r = new();
        r.Healing.MajorHealOverTimeSpell = "grgn";
        r.Healing.MajorHealOverTimeCooldownSec = 600;
        r.Fighting(hp: 30);

        r.Server.Line("You attempt to cast greater regeneration, but fail.");
        r.Now += TimeSpan.FromSeconds(5);           // past the same-heal repeat guard
        r.NextRound();

        Assert.Equal(new[] { "grgn", "grgn" }, r.CastsSent);
        Assert.Contains(r.Log.Snapshot(), e => e.Message.Contains("did not cast (Fizzled): no cooldown for MajorSelf"));
    }

    [Fact]
    public void AHealOverTimeWithItsOwnLine_GoesAboveTheDirectHealsLine()
    {
        using Rig r = new();
        r.Healing.HpRegenSpell = "rgen";
        r.Healing.MinorHealOverTimeTrigger = 90;

        r.Fighting(hp: 85);                         // over the minor heal's 70, under 90
        r.Server.Line("You begin to regenerate.");
        r.NextRound();

        Assert.Equal(new[] { "rgen" }, r.CastsSent);
    }

    [Fact]
    public void ASingleTargetCooldown_RunsPerMember()
    {
        using Rig r = new();
        r.Healing.PartyHealOverTimeSpell = "renw";
        r.Healing.MinorPartyHealOverTimeCooldownSec = 10;
        r.Healing.MinorPartyHealSpell = "mend";
        r.Member("Tank", hpPercent: 60);
        r.Director.Evaluate();
        r.Server.Line("You cast renewal on Tank!");

        r.Member("Bard", hpPercent: 65);
        r.NextRound();                              // Tank's cooldown has 5 s left; Bard's hasn't started

        Assert.Equal(new[] { "renw Tank", "renw Bard" }, r.CastsSent);
    }

    [Fact]
    public void APartyHealOverTimeWithItsOwnLine_GoesOnAMemberAboveTheMinorLine()
    {
        using Rig r = new();
        r.Healing.PartyHealOverTimeSpell = "renw";
        r.Healing.MinorPartyHealOverTimeMemberPercent = 90;
        r.Member("Tank", hpPercent: 80);

        r.Director.Evaluate();

        Assert.Equal(new[] { "renw Tank" }, r.CastsSent);
    }

    [Fact]
    public void EachHeal_SaysWhyInTheProgramLog()
    {
        using Rig r = new();
        r.Healing.MajorHealOverTimeSpell = "grgn";
        r.Healing.MajorHealOverTimeCooldownSec = 60;
        r.Fighting(hp: 30);
        r.Server.Line("You feel a surge of regeneration.");
        r.NextRound();

        string[] decisions = r.Log.Snapshot().Select(e => e.Message).Where(m => m.StartsWith("heal decision:", StringComparison.Ordinal)).ToArray();
        Assert.Equal(2, decisions.Length);
        Assert.Contains("MajorSelfHeal cast grgn on us, a heal over time (MajorSelf). HP 30/100 (in combat)", decisions[0]);
        Assert.Contains("MajorSelfHeal cast mahe on us, a direct heal.", decisions[1]);
        Assert.Contains("MajorSelf grgn running, cooldown 0:55 left", decisions[1]);
    }
}
