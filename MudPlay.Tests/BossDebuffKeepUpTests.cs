using MudPlay.Game.Spells;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using Xunit;

namespace MudPlay.Tests;

// Keeping a boss's debuffs up in its fight: what the Debuff Watchdog offers
// CastingDirector's Debuffing slot each round, and the success lines, fed as game text,
// that land what it cast. Only a boss a cycle was run on is kept debuffed, until it dies,
// and every debuff in the book is used on it unless the user unticked it.
public sealed class BossDebuffKeepUpTests
{
    private static readonly BossDebuffSpell Slow =
        new("slow", "slow", AtRoom: false, TimeSpan.FromSeconds(60), "You cast slow on {target}!", ReqLevel: 10);
    private static readonly BossDebuffSpell Fog =
        new("fogs", "fog of sorrow", AtRoom: true, TimeSpan.FromSeconds(30), "A grey fog rolls over the room!");

    private sealed class Rig : IDisposable
    {
        public ManualClock Clock { get; } = new();
        public MessageRouter Router { get; } = new();
        public ServerFeed Feed { get; }
        public BossDebuffTimers Timers { get; }
        public BossDebuffKeepUp KeepUp { get; }
        public BossDebuffSetup Setup { get; } = new()
        {
            MonsterNumber = 101,
            BossName = "ancient dragon",
            Debuffs = { new BossDebuffSlot { Spell = "slow" }, new BossDebuffSlot { Spell = "fogs" } },
        };
        public BossDebuffSetup? SetupShown { get; set; }
        public bool Fighting { get; set; } = true;
        public bool BossHere { get; set; } = true;
        public bool CycleRunning { get; set; }
        public int SpellImmunity { get; set; }

        // cycled: whether a cycle was run on the boss before its fight.
        public Rig(bool cycled = true)
        {
            DefaultPatterns.Seed(Router);
            Feed = new ServerFeed(Router, () => Clock.Now);
            Timers = new BossDebuffTimers(Router, () => Clock.Now);
            SetupShown = Setup;
            KeepUp = new BossDebuffKeepUp(Timers, n => n == 101 ? SetupShown : null, () => new[] { Slow, Fog },
                n => BossHere && n == 101 ? "ancient dragon" : null,
                () => Fighting, () => CycleRunning, spellImmunity: n => n == 101 ? SpellImmunity : 0);
            if (cycled) KeepUp.Arm(101, "ancient dragon");
        }

        // The slot cast what was offered, and the game answered with line.
        public void CastAndAnswer(string line)
        {
            Assert.True(KeepUp.Commit());
            Feed.Line(line);
        }

        public void Dispose() => Timers.Dispose();
    }

    // Down debuffs are offered one a round; each lands on its success line, and when all
    // are up nothing more is offered.
    [Fact]
    public void Fight_OffersEachDownDebuff_UntilAllAreUp()
    {
        using Rig rig = new();

        Assert.Equal(("slow", "ancient dragon"), rig.KeepUp.Pick());
        rig.CastAndAnswer("You cast slow on ancient dragon!");
        rig.Clock.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(("fogs", (string?)null), rig.KeepUp.Pick());
        rig.CastAndAnswer("A grey fog rolls over the room!");
        rig.Clock.Advance(TimeSpan.FromSeconds(5));

        Assert.Null(rig.KeepUp.Pick());
    }

    // A debuff about to wear off within the next round is offered again.
    [Fact]
    public void DebuffNearlyGone_IsRecast()
    {
        using Rig rig = new();
        rig.Setup.Debuffs[1].Enabled = false;
        rig.KeepUp.Pick();
        rig.CastAndAnswer("You cast slow on ancient dragon!");

        rig.Clock.Advance(TimeSpan.FromSeconds(50));
        Assert.Null(rig.KeepUp.Pick());
        rig.Clock.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(("slow", "ancient dragon"), rig.KeepUp.Pick());
    }

    // No success line: the watch closes with the debuff still down, so it is offered
    // again, and marked failed for the window.
    [Fact]
    public void NoSuccessLine_LeavesItDown()
    {
        using Rig rig = new();
        rig.KeepUp.Pick();
        rig.CastAndAnswer("The ancient dragon resists your spell!");
        Assert.Null(rig.KeepUp.Pick());

        rig.Clock.Advance(BossDebuffKeepUp.WatchWindow);

        Assert.Equal(("slow", "ancient dragon"), rig.KeepUp.Pick());
        Assert.True(rig.Timers.TimerFor("ancient dragon", "slow").LastCastFailed);
    }

    // Nothing is offered out of the fight, with the boss gone, with keep-up off, or while
    // the cycle casts for itself; and the combat profile's debuff gets the slot.
    [Fact]
    public void NothingOffered_OutsideItsFight()
    {
        using Rig rig = new();
        rig.Fighting = false;
        Assert.Null(rig.KeepUp.Pick());
        rig.Fighting = true;
        rig.BossHere = false;
        Assert.Null(rig.KeepUp.Pick());
        rig.BossHere = true;
        rig.CycleRunning = true;
        Assert.Null(rig.KeepUp.Pick());
        rig.CycleRunning = false;
        rig.Setup.KeepUpInFight = false;
        Assert.Null(rig.KeepUp.Pick());

        Assert.False(rig.KeepUp.Commit());
    }

    // The boss died: what was on it is forgotten.
    [Fact]
    public void BossDeath_ForgetsItsDebuffs()
    {
        using Rig rig = new();
        rig.KeepUp.Pick();
        rig.CastAndAnswer("You cast slow on ancient dragon!");
        Assert.NotNull(rig.Timers.Remaining("ancient dragon", "slow"));

        rig.Timers.Forget("ancient dragon");

        Assert.Null(rig.Timers.Remaining("ancient dragon", "slow"));
    }

    // A boss immune to spells learned below its level is never offered a single-target
    // debuff under it; a room debuff lands whatever the immunity, so it still is.
    [Fact]
    public void SpellImmuneBoss_IsOfferedOnlyWhatLandsOnIt()
    {
        using Rig rig = new() { SpellImmunity = 15 };

        Assert.Equal(("fogs", (string?)null), rig.KeepUp.Pick());
        rig.CastAndAnswer("A grey fog rolls over the room!");

        Assert.Null(rig.KeepUp.Pick());

        rig.SpellImmunity = 10;
        Assert.Equal(("slow", "ancient dragon"), rig.KeepUp.Pick());
    }

    // A boss fought with no cycle run on it first is fought as the combat profile has it.
    [Fact]
    public void NoCycleRun_NothingOffered()
    {
        using Rig rig = new(cycled: false);

        Assert.Null(rig.KeepUp.Pick());
        Assert.False(rig.KeepUp.Commit());
    }

    // The boss died: its next fight needs a cycle of its own.
    [Fact]
    public void BossDeath_EndsTheKeepUp()
    {
        using Rig rig = new();
        Assert.NotNull(rig.KeepUp.Pick());

        rig.KeepUp.Disarm(101);

        Assert.Null(rig.KeepUp.Pick());
    }

    // A boss never set up uses every debuff in the book; one the user unticked isn't cast.
    [Fact]
    public void EveryDebuffInTheBook_IsUsed_UntilUnticked()
    {
        using Rig rig = new() { SetupShown = null };
        Assert.Equal(("slow", "ancient dragon"), rig.KeepUp.Pick());

        rig.SetupShown = new BossDebuffSetup
        {
            MonsterNumber = 101,
            BossName = "ancient dragon",
            Debuffs = { new BossDebuffSlot { Spell = "slow", Enabled = false } },
        };

        Assert.Equal(("fogs", (string?)null), rig.KeepUp.Pick());
    }
}
