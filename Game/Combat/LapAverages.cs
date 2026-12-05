namespace MudPlay.Game.Combat;

// The Time Analysis panel's per-lap averages: how much of each figure (time resting,
// time poisoned, kills, coin…) the laps a loop completed took, divided by those laps.
// Read as each lap ends, so a lap under way counts once it's done.
//
// The time figures (TimeAnalysisTracker) and the session totals (SessionActivityTracker)
// are reset apart, from their panels, a party @reset or a loop start, so each side
// keeps the laps and figures it started from. A side reset part-way round a lap starts
// again at the next lap's end, leaving that broken lap out. A new run starts both.
public sealed class LapAverages
{
    private readonly Side<TimeAnalysisStats> _time = new();
    private readonly Side<SessionActivityStats> _totals = new();

    // A run reached its loop; its stats were reset with it when the player asks for that.
    public void RunStarted(TimeAnalysisTracker time, SessionActivityTracker totals)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(totals);
        _time.Restart(0, time.Snapshot(), time.Resets);
        _totals.Restart(0, totals.Snapshot(), totals.Resets);
    }

    // completedLaps is the loop runner's count of laps done in its run.
    public void LapEnded(int completedLaps, TimeAnalysisTracker time, SessionActivityTracker totals)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(totals);
        _time.Observe(completedLaps, time.Snapshot(), time.Resets);
        _totals.Observe(completedLaps, totals.Snapshot(), totals.Resets);
    }

    // The laps each side averages over, and the reset counts they were taken since.
    public int TimeLaps(int resets) => _time.LapsSince(resets);
    public int TotalsLaps(int resets) => _totals.LapsSince(resets);

    // Null until a lap has ended since the side's figures were last reset.
    public TimeSpan? PerLap(int resets, Func<TimeAnalysisStats, TimeSpan> figure) =>
        _time.LapsSince(resets) is var laps and > 0 ? (figure(_time.AtLap) - figure(_time.Start)) / laps : null;

    public double? PerLap(int resets, Func<SessionActivityStats, long> figure) =>
        _totals.LapsSince(resets) is var laps and > 0 ? (double)(figure(_totals.AtLap) - figure(_totals.Start)) / laps : null;

    private sealed class Side<T> where T : struct
    {
        private int _startLaps;
        private int _seenLaps;
        private int _resets = -1;

        public T Start { get; private set; }
        public T AtLap { get; private set; }

        // None while the figures have been reset since the side last started.
        public int LapsSince(int resets) => resets == _resets ? _seenLaps - _startLaps : 0;

        public void Restart(int laps, T now, int resets)
        {
            _startLaps = _seenLaps = laps;
            Start = AtLap = now;
            _resets = resets;
        }

        public void Observe(int laps, T now, int resets)
        {
            if (resets != _resets || laps < _seenLaps)
            {
                Restart(laps, now, resets);
                return;
            }
            _seenLaps = laps;
            AtLap = now;
        }
    }
}
