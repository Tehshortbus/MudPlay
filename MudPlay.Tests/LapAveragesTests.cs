using MudPlay.Game;
using MudPlay.Game.Combat;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using Xunit;

namespace MudPlay.Tests;

// The Session Stats per-lap averages (report paradigm-20261204-232447): each time
// figure, rest count, session total and the damage taken over the laps a loop
// completed, read as a lap ends, with the time figures, the totals and the combat
// figures reset apart.
public sealed class LapAveragesTests : IDisposable
{
    private DateTimeOffset _now = new(2026, 12, 4, 21, 0, 0, TimeSpan.Zero);
    private readonly TimeAnalysisTracker _time;
    private readonly SessionActivityTracker _totals;
    private readonly LapAverages _laps = new();
    private readonly MessageRouter _router = new();
    private readonly RoundDamageTracker _rounds;
    private readonly CombatSessionTracker _combat;
    private readonly ServerFeed _feed;

    public LapAveragesTests()
    {
        _time = new TimeAnalysisTracker(() => _now);
        _time.NoteInGame();
        _totals = new SessionActivityTracker(() => _now);
        DefaultPatterns.Seed(_router);
        _rounds = new RoundDamageTracker(_router, new PlayerState());
        _combat = new CombatSessionTracker(_router, _rounds);
        _rounds.NoteRoomEntities(new RoomEntitiesObservation(
            "Also here: giant rat.",
            new[] { new RoomEntity("giant rat", "giant rat", EntityKind.Monster, 1) },
            DateTimeOffset.UtcNow));
        _feed = new ServerFeed(_router);
    }

    public void Dispose()
    {
        _combat.Dispose();
        _rounds.Dispose();
    }

    private void RunStarted() => _laps.RunStarted(_time, _totals, _combat);
    private void LapEnded(int laps) => _laps.LapEnded(laps, _time, _totals, _combat);

    private void Advance(double seconds) => _now += TimeSpan.FromSeconds(seconds);

    // A lap of one rest, 60 s resting for HP, 30 s of it poisoned, a 3-damage bite,
    // 4 kills and 200 copper.
    private void RestingLap()
    {
        _feed.Line("The giant rat bites you for 3 damage!");
        _time.NotePlayerState(false, Game.PlayerPosition.Resting, 50, 100, 100, 100);
        _time.NoteAfflictions(false, true, false, false, false);
        Advance(30);
        _time.NoteAfflictions(false, false, false, false, false);
        Advance(30);
        _time.NotePlayerState(false, Game.PlayerPosition.Standing, 100, 100, 100, 100);
        for (int i = 0; i < 4; i++) _totals.NoteKill();
        _totals.NoteCurrencyCollected(200, 2);
    }

    private TimeSpan? RestingPerLap => _laps.PerLap(_time.Resets, t => t.RestingHp);
    private TimeSpan? PoisonedPerLap => _laps.PerLap(_time.Resets, t => t.Poisoned);
    private double? KillsPerLap => _laps.PerLap(_totals.Resets, a => a.MonstersKilled);
    private double? CoinPerLap => _laps.PerLap(_totals.Resets, a => a.CurrencyCollected);
    private double? RestsPerLap => _laps.PerLap(_time.Resets, t => t.Rests);
    private double? DamagePerLap => _laps.PerLap(_combat.Resets, c => c.HitTakenTotalDamage);

    // Two laps done, a third under way: the averages are over the two, and the lap
    // under way doesn't count until it ends.
    [Fact]
    public void TheAverages_AreOverTheLapsDone()
    {
        RunStarted();
        Assert.Null(RestingPerLap);

        RestingLap();
        LapEnded(1);
        RestingLap();
        LapEnded(2);
        RestingLap();

        Assert.Equal(TimeSpan.FromSeconds(60), RestingPerLap);
        Assert.Equal(TimeSpan.FromSeconds(30), PoisonedPerLap);
        Assert.Equal(4, KillsPerLap);
        Assert.Equal(200, CoinPerLap);
        Assert.Equal(1, RestsPerLap);
        Assert.Equal(3, DamagePerLap);
        Assert.Equal(2, _laps.TimeLaps(_time.Resets));
    }

    // The Session Statistics reset part-way round a lap: the totals show nothing
    // until the next lap ends, then start again from there, leaving the broken lap
    // out; the time and combat figures, not reset, carry on over every lap.
    [Fact]
    public void AReset_StartsItsSideAgainAtTheNextLapEnd()
    {
        RunStarted();
        RestingLap();
        LapEnded(1);

        _totals.ResetTotals();
        Assert.Null(KillsPerLap);
        RestingLap();
        LapEnded(2);
        Assert.Null(KillsPerLap);
        RestingLap();
        _totals.NoteKill();
        LapEnded(3);

        Assert.Equal(5, KillsPerLap);
        Assert.Equal(1, _laps.TotalsLaps(_totals.Resets));
        Assert.Equal(TimeSpan.FromSeconds(60), RestingPerLap);
        Assert.Equal(3, _laps.TimeLaps(_time.Resets));
        Assert.Equal(3, DamagePerLap);
        Assert.Equal(3, _laps.CombatLaps(_combat.Resets));
    }

    // A new run counts its laps from naught again: the old run's laps aren't mixed in.
    [Fact]
    public void ANewRun_StartsBothSidesAgain()
    {
        RunStarted();
        RestingLap();
        LapEnded(1);

        Advance(600);                       // waiting between the runs
        RunStarted();
        _time.NotePlayerState(false, Game.PlayerPosition.Resting, 50, 100, 100, 100);
        Advance(20);
        _time.NotePlayerState(false, Game.PlayerPosition.Standing, 100, 100, 100, 100);
        LapEnded(1);

        Assert.Equal(TimeSpan.FromSeconds(20), RestingPerLap);
        Assert.Equal(0, KillsPerLap);
    }
}
