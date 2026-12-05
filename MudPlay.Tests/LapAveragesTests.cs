using MudPlay.Game.Combat;
using Xunit;

namespace MudPlay.Tests;

// The Time Analysis panel's per-lap averages (report paradigm-20261204-232447): each
// time figure and session total over the laps a loop completed, read as a lap ends,
// with the time figures and the totals reset apart.
public sealed class LapAveragesTests
{
    private DateTimeOffset _now = new(2026, 12, 4, 21, 0, 0, TimeSpan.Zero);
    private readonly TimeAnalysisTracker _time;
    private readonly SessionActivityTracker _totals;
    private readonly LapAverages _laps = new();

    public LapAveragesTests()
    {
        _time = new TimeAnalysisTracker(() => _now);
        _time.NoteInGame();
        _totals = new SessionActivityTracker(() => _now);
    }

    private void Advance(double seconds) => _now += TimeSpan.FromSeconds(seconds);

    // A lap of 60 s resting for HP, 30 s of it poisoned, 4 kills and 200 copper.
    private void RestingLap()
    {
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

    // Two laps done, a third under way: the averages are over the two, and the lap
    // under way doesn't count until it ends.
    [Fact]
    public void TheAverages_AreOverTheLapsDone()
    {
        _laps.RunStarted(_time, _totals);
        Assert.Null(RestingPerLap);

        RestingLap();
        _laps.LapEnded(1, _time, _totals);
        RestingLap();
        _laps.LapEnded(2, _time, _totals);
        RestingLap();

        Assert.Equal(TimeSpan.FromSeconds(60), RestingPerLap);
        Assert.Equal(TimeSpan.FromSeconds(30), PoisonedPerLap);
        Assert.Equal(4, KillsPerLap);
        Assert.Equal(200, CoinPerLap);
        Assert.Equal(2, _laps.TimeLaps(_time.Resets));
    }

    // The Session Statistics reset part-way round a lap: the totals show nothing
    // until the next lap ends, then start again from there, leaving the broken lap
    // out; the time figures, not reset, carry on over every lap.
    [Fact]
    public void AReset_StartsItsSideAgainAtTheNextLapEnd()
    {
        _laps.RunStarted(_time, _totals);
        RestingLap();
        _laps.LapEnded(1, _time, _totals);

        _totals.ResetTotals();
        Assert.Null(KillsPerLap);
        RestingLap();
        _laps.LapEnded(2, _time, _totals);
        Assert.Null(KillsPerLap);
        RestingLap();
        _totals.NoteKill();
        _laps.LapEnded(3, _time, _totals);

        Assert.Equal(5, KillsPerLap);
        Assert.Equal(1, _laps.TotalsLaps(_totals.Resets));
        Assert.Equal(TimeSpan.FromSeconds(60), RestingPerLap);
        Assert.Equal(3, _laps.TimeLaps(_time.Resets));
    }

    // A new run counts its laps from naught again: the old run's laps aren't mixed in.
    [Fact]
    public void ANewRun_StartsBothSidesAgain()
    {
        _laps.RunStarted(_time, _totals);
        RestingLap();
        _laps.LapEnded(1, _time, _totals);

        Advance(600);                       // waiting between the runs
        _laps.RunStarted(_time, _totals);
        _time.NotePlayerState(false, Game.PlayerPosition.Resting, 50, 100, 100, 100);
        Advance(20);
        _time.NotePlayerState(false, Game.PlayerPosition.Standing, 100, 100, 100, 100);
        _laps.LapEnded(1, _time, _totals);

        Assert.Equal(TimeSpan.FromSeconds(20), RestingPerLap);
        Assert.Equal(0, KillsPerLap);
    }
}
