using System.Text;
using MudPlay.Game;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

public sealed class PromptParserTests
{
    private static (WirePromptScanner scanner, PlayerState state, PromptParser parser) Setup()
    {
        WirePromptScanner scanner = new();
        PlayerState state = new();
        PromptParser parser = new(scanner, state);
        return (scanner, state, parser);
    }

    private static void Feed(WirePromptScanner scanner, string text)
        => scanner.Append(Encoding.Latin1.GetBytes(text));

    [Fact]
    public void BasicHpMaPrompt_PopulatesHpAndMa()
    {
        var (scanner, state, _) = Setup();
        Feed(scanner, "[HP=779/MA=571]:");

        Assert.Equal(779,            state.Hp);
        Assert.Equal(571,            state.Ma);
        Assert.Equal(ManaType.Mana,  state.ManaType);
        Assert.Equal(PlayerPosition.Standing, state.Position);
        Assert.True(state.HasPromptData);
    }

    [Fact]
    public void KaiPrompt_FlagsManaTypeKai()
    {
        var (scanner, state, _) = Setup();
        Feed(scanner, "[HP=44/KAI=2]:");

        Assert.Equal(44, state.Hp);
        Assert.Equal(2,  state.Ma);
        Assert.Equal(ManaType.Kai, state.ManaType);
    }

    [Fact]
    public void HpOnlyPrompt_LeavesManaZeroAndManaTypeNone()
    {
        var (scanner, state, _) = Setup();
        Feed(scanner, "[HP=120]:");

        Assert.Equal(120, state.Hp);
        Assert.Equal(0,   state.Ma);
        Assert.Equal(ManaType.None, state.ManaType);
    }

    [Fact]
    public void RestingTrailingParens_SetsPosition()
    {
        var (scanner, state, _) = Setup();
        Feed(scanner, "[HP=779/MA=571]: (Resting)");
        Assert.Equal(PlayerPosition.Resting, state.Position);
    }

    [Fact]
    public void MeditatingLeadingParens_SetsPosition()
    {
        var (scanner, state, _) = Setup();
        Feed(scanner, "[HP=44/KAI=2 (Meditating) ]:");
        Assert.Equal(PlayerPosition.Meditating, state.Position);
    }

    [Fact]
    public void MaxHpMaxMa_RatchetWithLargestObserved()
    {
        var (scanner, state, _) = Setup();
        Feed(scanner, "[HP=400/MA=100]:");
        Feed(scanner, "[HP=500/MA=120]:");
        Feed(scanner, "[HP=300/MA=80]:");   // dropped lower; max stays put.

        Assert.Equal(500, state.MaxHp);
        Assert.Equal(120, state.MaxMa);
        Assert.Equal(300, state.Hp);                // current value reflects last prompt.
        Assert.Equal(80,  state.Ma);
    }

    [Fact]
    public void StatScreenMax_SnapsMaxAbovePromptHighWaterMark()
    {
        var (scanner, state, parser) = Setup();
        Feed(scanner, "[HP=240/MA=90]:");           // prompt learns a low HWM.
        Assert.Equal(240, state.MaxHp);

        parser.ApplyStatScreenMax(320, 140);         // stat screen is authoritative.
        Assert.Equal(320, state.MaxHp);
        Assert.Equal(140, state.MaxMa);
    }

    [Fact]
    public void StatScreenMax_OverridesDownward_BecauseStatScreenIsTruth()
    {
        var (scanner, state, parser) = Setup();
        Feed(scanner, "[HP=500/MA=200]:");           // a spuriously-high HWM.
        parser.ApplyStatScreenMax(320, 140);
        Assert.Equal(320, state.MaxHp);
        Assert.Equal(140, state.MaxMa);
    }

    [Fact]
    public void StatScreenMax_LaterLowHp_DoesNotDropTheMax()
    {
        var (scanner, state, parser) = Setup();
        parser.ApplyStatScreenMax(320, 140);
        Feed(scanner, "[HP=100/MA=30]:");            // a low current reading.
        Assert.Equal(100, state.Hp);
        Assert.Equal(320, state.MaxHp);              // max stays authoritative.
        Assert.Equal(140, state.MaxMa);
    }

    [Fact]
    public void GossipQuotedPrompt_DoesNotPoisonCurrentOrMaximumPools()
    {
        // End-to-end regression for paradigm-20260824-010304. Mindcrime's pasted
        // Ninja prompt must never reach PromptParser, otherwise its ordinary
        // high-water rule turns Ermias's authoritative 176 MaxHp into 671 and the
        // percentage-based major-heal trigger remains permanently true.
        var (scanner, state, parser) = Setup();
        parser.ApplyStatScreenMax(176, 214);
        Feed(scanner, "\x1b[79D\x1b[K[HP=157/MA=100]:");

        Feed(scanner,
            "\x1b[79D\x1b[KMindcrime gossips: \x1b[0;35m[HP=671/KAI=40]:w\r\n");

        Assert.Equal(157, state.Hp);
        Assert.Equal(176, state.MaxHp);
        Assert.Equal(100, state.Ma);
        Assert.Equal(214, state.MaxMa);
        Assert.Equal(ManaType.Mana, state.ManaType);
    }

    [Fact]
    public void StatScreenMax_NonPositive_LeavesLearnedMaxIntact()
    {
        var (scanner, state, parser) = Setup();
        Feed(scanner, "[HP=320/MA=140]:");
        parser.ApplyStatScreenMax(0, 0);             // failed / absent parse.
        Assert.Equal(320, state.MaxHp);
        Assert.Equal(140, state.MaxMa);
    }

    [Fact]
    public void StatScreenMax_NoManaClass_DoesNotApplyPhantomMaxMa()
    {
        // A no-mana class (ManaType.None) whose stat / exp screen lists a latent
        // MaxMana must NOT get it pushed into MaxMa — a Ninja reads MaxMana 8 on
        // `exp` yet has no live pool. A phantom MaxMa > 0, even for one tick,
        // defeats HealthManager's `MaxMa > 0` guards and trips a spurious MA-flee
        // ("break combat and run") the moment the player types `exp` mid-combat
        // (reports stock-20260730-150957 / -151145).
        var (scanner, state, parser) = Setup();
        Feed(scanner, "[HP=44]:");                   // HP-only → ManaType None, MaxMa 0
        Assert.Equal(ManaType.None, state.ManaType);

        parser.ApplyStatScreenMax(44, 8);            // exp screen lists MaxMana 8
        Assert.Equal(44, state.MaxHp);               // HP ceiling still applies
        Assert.Equal(0, state.MaxMa);                // ...but no phantom mana pool
    }

    [Fact]
    public void EquipmentMaxDelta_ComposesWithPromptRatchet()
    {
        var (scanner, state, parser) = Setup();
        Feed(scanner, "[HP=400/MA=184]:");            // ratchet learns 184.

        parser.ApplyEquipmentMaxDelta(0, 50);          // equip +50-mana item.
        Assert.Equal(234, state.MaxMa);

        parser.ApplyEquipmentMaxDelta(0, -50);         // remove it again.
        Assert.Equal(184, state.MaxMa);
    }

    [Fact]
    public void EquipmentMaxDelta_FloorsAtZero()
    {
        var (scanner, state, parser) = Setup();
        Feed(scanner, "[HP=20/MA=10]:");

        parser.ApplyEquipmentMaxDelta(-100, -100);
        Assert.Equal(0, state.MaxHp);
        Assert.Equal(0, state.MaxMa);
    }

    [Fact]
    public void EquipmentMaxDelta_ZeroDelta_LeavesMaxUntouched()
    {
        var (scanner, state, parser) = Setup();
        Feed(scanner, "[HP=400/MA=184]:");

        parser.ApplyEquipmentMaxDelta(0, 0);
        Assert.Equal(400, state.MaxHp);
        Assert.Equal(184, state.MaxMa);
    }

    // A Mystic's `stat` screen as the game prints it, read by the client's StatParser
    // and handed to the parser as AppServices does on ScreenParsed.
    private static void StatScreen(PromptParser parser, int kai, int maxKai)
    {
        ManualTimers timers = new();
        ServerFeed feed = new();
        PlayerStats stats = new();
        StatParser stat = new(stats, schedule: timers.Arm);
        stat.AttachLineExtractor(feed.Lines);
        stat.ScreenParsed += snap => parser.ApplyStatScreen(snap, stat.LastCaptureReadHits, stat.LastCaptureReadPool);
        stat.ObserveOutbound(Encoding.Latin1.GetBytes("stat\r"));
        feed.Line("Name: Arax Spindreft                  Lives/CP:           9/1");
        feed.Line("Race: Half-Orc     Exp: 879739     Perception:         58");
        feed.Line("Class: Mystic      Level: 11       Stealth:            75");
        feed.Line("Hits:     135/138      Armour Class:  21/0    Thievery:     0");
        feed.Line($"Kai:     {kai}/{maxKai}                         Traps:           0");
        timers.RunAll();
    }

    [Fact]
    public void AMysticsStatScreen_SetsTheKaiCeiling_EvenBelowWhatTheClientHeld()
    {
        // Report paradigm-20261228-201704: the stat screen read Kai 10/10 over and
        // over while the client held 19, since only its Mana line was applied.
        var (scanner, state, parser) = Setup();
        Feed(scanner, "[HP=138/KAI=12]:");
        Assert.Equal(12, state.MaxMa);

        StatScreen(parser, 10, 10);

        Assert.Equal(10, state.MaxMa);
        Assert.Equal(138, state.MaxHp);
    }

    [Fact]
    public void PlusMaxManaGear_LeavesAKaiPoolAlone()
    {
        var (scanner, state, parser) = Setup();
        Feed(scanner, "[HP=138/KAI=10]:");

        parser.ApplyEquipmentMaxDelta(0, 10);          // the serpent ring's +10 max mana
        Assert.Equal(10, state.MaxMa);

        parser.ApplyEquipmentMaxDelta(0, -10);         // and taking it off again
        Assert.Equal(10, state.MaxMa);
    }

    [Fact]
    public void AReadingOverTheReadCeiling_IsAnOvershoot_NotANewMax()
    {
        // A potion that restores more than the pool holds reads over the max until
        // the next tick brings it back.
        var (scanner, state, parser) = Setup();
        StatScreen(parser, 8, 10);
        Feed(scanner, "[HP=138/KAI=15]:");

        Assert.Equal(15, state.Ma);
        Assert.Equal(10, state.MaxMa);

        Feed(scanner, "[HP=138/KAI=10]:");
        Assert.Equal(10, state.MaxMa);
    }

    [Fact]
    public void ALevelGained_LetsPromptsRaiseTheCeilingAgain()
    {
        var (scanner, state, parser) = Setup();
        StatScreen(parser, 10, 10);

        parser.ReleaseManaCeiling();
        Feed(scanner, "[HP=138/KAI=11]:");

        Assert.Equal(11, state.MaxMa);
    }

    [Fact]
    public void NoPromptDataYet_HasPromptDataIsFalse()
    {
        var (_, state, _) = Setup();
        Assert.False(state.HasPromptData);
        Assert.Equal(0, state.Hp);
    }

    [Fact]
    public void ResetForProfileSwap_WipesLiveStateToNoData()
    {
        // A profile swap must not carry the outgoing character's live HP/MA into
        // the new character. The reported bug: Fujin's current HP (66) survived
        // into FujinPVP while its max was re-seeded, tripping the low-HP hangup.
        var (scanner, state, parser) = Setup();
        Feed(scanner, "[HP=66/MA=40]: (Resting)");
        Assert.True(state.HasPromptData);

        parser.ResetForProfileSwap();

        Assert.Equal(0, state.Hp);
        Assert.Equal(0, state.MaxHp);
        Assert.Equal(0, state.Ma);
        Assert.Equal(0, state.MaxMa);
        Assert.Equal(ManaType.None, state.ManaType);
        Assert.Equal(PlayerPosition.Standing, state.Position);
        Assert.False(state.HasPromptData);
    }

    [Fact]
    public void ResetForProfileSwap_ThenStatScreenMax_LeavesHasPromptDataFalse()
    {
        // Mirrors the real ProfileLoaded order: reset, then seed the incoming
        // character's max ceiling. HasPromptData must stay false so nothing
        // HP-driven acts until the new character's first live prompt.
        var (scanner, state, parser) = Setup();
        Feed(scanner, "[HP=66/MA=40]:");

        parser.ResetForProfileSwap();
        parser.ApplyStatScreenMax(324, 0);           // FujinPVP's max seeded from profile.

        Assert.Equal(324, state.MaxHp);
        Assert.Equal(0, state.Hp);
        Assert.False(state.HasPromptData);
    }

    [Fact]
    public void Dispose_UnsubscribesAndStopsUpdates()
    {
        var (scanner, state, parser) = Setup();
        Feed(scanner, "[HP=100/MA=50]:");
        Assert.Equal(100, state.Hp);

        parser.Dispose();
        Feed(scanner, "[HP=999/MA=999]:");
        Assert.Equal(100, state.Hp);                // no further updates after dispose.
        Assert.Equal(50,  state.Ma);
    }
}
