using MudPlay.Game;
using MudPlay.Game.Spells;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using Xunit;

namespace MudPlay.Tests;

// Heal-over-time spells in a party, and spells only another player can take. Settings →
// Party's Heal over time slot is cast on a member under the Minor threshold before the
// instant heal, and not again on them until it has run out; renewal on Anomaly
// (Spells.Targets 0, "User") is never cast on us from a self slot, which the game would
// refuse.
public sealed class HealOverTimeTests
{
    private const long RenewalSeconds = 15;

    private sealed class Rig : IDisposable
    {
        public MessageRouter Router { get; } = new();
        public LogService Log { get; } = new();
        public PlayerState State { get; } = new();
        public PartyState Party { get; } = new();
        public ServerFeed Server { get; }
        public CastCoordinator Cast { get; }
        public CastingDirector Director { get; }
        public List<string> CastsSent { get; } = new();
        public List<string> Warnings { get; } = new();
        public SpellsSettings Spells { get; } = new();
        public HealthSettings Health { get; } = new();
        public PartySettings PartySettings { get; } = new()
        {
            MinorPartyHealSpell = "mend",
            PartyHealOverTimeSpell = "renw",
            MinorHealMemberThresholdPercent = 70,
            MajorHealMemberThresholdPercent = 40,
        };
        public DateTime Now { get; set; } = new(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);

        public Rig()
        {
            DefaultPatterns.Seed(Router);
            Server = new ServerFeed(Router);
            Cast = new CastCoordinator(Router, Log);
            Cast.SetWireSender(_ => { });
            Cast.CastSent += CastsSent.Add;
            Director = new CastingDirector(State, Cast,
                conditions: null, party: Party,
                readSpells: () => Spells,
                readHealth: () => Health,
                readPartySettings: () => PartySettings,
                isEnabled: () => true,
                log: Log,
                now: () => Now);
            Director.AttachLineExtractor(Server.Lines);
            // Renewal as Anomaly v1.16 has it: Targets 0, a duration, and the caster's
            // line naming the member.
            Director.SetBuffDurationSources(
                code => code == "renw" ? ("You cast renewal on {target}!", RenewalSeconds) : null,
                _ => null);
            Director.SetOthersOnlySpellCheck(code => code.Trim() == "renw");
            Log.EntryAdded += e => { if (e.Severity == LogSeverity.Warn) Warnings.Add(e.Message); };
            State.MaxHp = 200;
            State.Hp = 200;
            State.MaxMa = 100;
            State.Ma = 100;
            State.HasPromptData = true;
        }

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

        // The next round, its cast slot free again.
        public void NextRound(TimeSpan after)
        {
            Now += after;
            Cast.OnCombatTick();
            Director.NotifyRoundComplete();
            Director.Evaluate();
        }

        public void Dispose()
        {
            Director.Dispose();
            Cast.Dispose();
        }
    }

    // ----- the party slot ------------------------------------------------

    [Fact]
    public void AMemberUnderTheMinorThreshold_GetsTheHealOverTime_ThenTheInstantHealWhileItRuns()
    {
        using Rig r = new();
        r.Member("Tank", hpPercent: 60);

        r.Director.Evaluate();
        Assert.Equal(new[] { "renw Tank" }, r.CastsSent);
        r.Server.Line("You cast renewal on Tank!");

        r.NextRound(TimeSpan.FromSeconds(5));
        Assert.Equal(new[] { "renw Tank", "mend Tank" }, r.CastsSent);

        // Run out, it goes on them again.
        r.NextRound(TimeSpan.FromSeconds(RenewalSeconds));
        Assert.Equal(new[] { "renw Tank", "mend Tank", "renw Tank" }, r.CastsSent);
    }

    [Fact]
    public void TheHealOverTime_GoesToTheLowestMemberStillWithoutIt()
    {
        using Rig r = new();
        r.Member("Tank", hpPercent: 50);
        r.Member("Bard", hpPercent: 65);
        r.PartySettings.AoeMinMembers = 3;

        r.Director.Evaluate();
        r.Server.Line("You cast renewal on Tank!");
        r.NextRound(TimeSpan.FromSeconds(5));

        Assert.Equal(new[] { "renw Tank", "renw Bard" }, r.CastsSent);
    }

    [Fact]
    public void UnderTheMajorThreshold_TheMajorHealGoesInstead()
    {
        using Rig r = new();
        r.PartySettings.MajorPartyHealSpell = "grme";
        r.Member("Tank", hpPercent: 30);

        r.Director.Evaluate();

        Assert.Equal(new[] { "grme Tank" }, r.CastsSent);
    }

    [Fact]
    public void WithTheAoeHealDue_TheAoeHealGoesInstead()
    {
        using Rig r = new();
        r.PartySettings.MinorPartyHealAoeSpell = "hrai";
        r.Member("Tank", hpPercent: 60);
        r.Member("Bard", hpPercent: 60);

        r.Director.Evaluate();

        Assert.Equal(new[] { "hrai" }, r.CastsSent);
    }

    [Fact]
    public void TheHealOverTime_IsNeverCastOnUs()
    {
        using Rig r = new();
        r.Member("Me", hpPercent: 50, self: true);
        r.Member("Tank", hpPercent: 100);

        r.Director.Evaluate();

        Assert.Empty(r.CastsSent);
    }

    // ----- spells only another player can take --------------------------

    [Fact]
    public void ASelfHealSlotHoldingRenewal_IsPassedOver_AndSaidOnce()
    {
        using Rig r = new();
        r.Spells.MinorHealSpell = "renw";
        r.State.InCombat = true;
        r.State.Hp = 100;   // under the minor combat trigger

        r.Director.Evaluate();
        r.NextRound(TimeSpan.FromSeconds(5));

        Assert.Empty(r.CastsSent);
        Assert.Single(r.Warnings, w => w.Contains("renw not cast"));
        Assert.Contains(r.Director.DescribeOthersOnlySkips(), s => s.StartsWith("renw (MinorSelfHeal)"));
    }

    [Fact]
    public void AnHpRegenSlotHoldingRenewal_LeavesTheRoundToTheMinorHeal()
    {
        using Rig r = new();
        r.Spells.HpRegenSpell = "renw";
        r.Spells.MinorHealSpell = "mend";
        r.State.InCombat = true;
        r.State.Hp = 100;

        r.Director.Evaluate();

        Assert.Equal(new[] { "mend" }, r.CastsSent);
    }

    [Fact]
    public void ACastWhenFullSlotHoldingRenewal_WaitsForATarget()
    {
        using Rig r = new();
        r.Spells.CastWhenHpFullSpell = "renw";
        r.Director.OnIdleHeartbeat();
        Assert.Empty(r.CastsSent);

        r.Spells.CastWhenHpFullTarget = "Tank";
        r.Now += TimeSpan.FromSeconds(6);
        r.Director.OnIdleHeartbeat();
        Assert.Equal(new[] { "renw Tank" }, r.CastsSent);
    }
}
