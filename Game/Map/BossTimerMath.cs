using System;
using System.Collections.Generic;

namespace MudPlay.Game.Map;

// Snapshot of a live boss timer at a moment in time: how long until the
// guaranteed (100%) respawn, and the next un-passed early window.
public readonly record struct BossWindowState(
    bool Expired,
    TimeSpan FullRemaining,
    string NextLabel,
    TimeSpan NextRemaining);

// Realm-aware boss respawn-window math, shared by the Bosses tab (window display +
// live status), the @timer report, events and sounds. Given a full respawn timer, a boss
// can spawn at a set of fractions of that timer, earliest first, ending at 1.0
// (guaranteed):
//   Stock:    87.5% then full.
//   Paradigm: 80% (-20), 90% (-10), 95% (-5), then full.
//   Anomaly:  70% for a timer of 3 hours or less, 50% for a longer one, then full.
public static class BossTimerMath
{
    // The rules for the active game data: its formula family, and Anomaly's own.
    public static BossTimerRules RulesFor(RealmType realm, bool anomaly) =>
        anomaly ? BossTimerRules.Anomaly : realm == RealmType.ParaMud ? BossTimerRules.Paradigm : BossTimerRules.Stock;

    public static BossTimerRules RulesFor(Services.GameDataCache gameData)
    {
        ArgumentNullException.ThrowIfNull(gameData);
        return RulesFor(gameData.ActiveRealm, gameData.ActiveSetIsAnomaly);
    }

    // Anomaly's one early point, by the boss's own timer (GAME_MECHANICS "Boss monsters").
    public static double AnomalyEarlyFraction(double fullHours) => fullHours <= 3 ? 0.70 : 0.50;

    public static IReadOnlyList<double> SpawnFractions(BossTimerRules rules, double fullHours) => rules switch
    {
        BossTimerRules.Paradigm => new[] { 0.80, 0.90, 0.95, 1.0 },
        BossTimerRules.Anomaly => new[] { AnomalyEarlyFraction(fullHours), 1.0 },
        _ => new[] { 0.875, 1.0 },
    };

    // The early spawn fractions (excluding the guaranteed 100%) in the tab's
    // left-to-right column order, matching the spreadsheet: Paradigm 5% / 10% / 20%
    // off (fractions 0.95, 0.90, 0.80); Stock the single 87.5% point; Anomaly its one
    // point, which depends on the boss's timer. Each column counts down to its fraction
    // and blanks once that moment passes.
    public static IReadOnlyList<double> EarlyFractionsInDisplayOrder(BossTimerRules rules, double fullHours) => rules switch
    {
        BossTimerRules.Paradigm => new[] { 0.95, 0.90, 0.80 },
        BossTimerRules.Anomaly => new[] { AnomalyEarlyFraction(fullHours) },
        _ => new[] { 0.875 },
    };

    // Column header labels paired with EarlyFractionsInDisplayOrder. Paradigm names
    // the early points by discount off the full timer ("-5%" / "-10%" / "-20%", i.e.
    // the boss can spawn that far before 100%); Stock names its single watch point by
    // elapsed fraction ("87.5%"); Anomaly's one column is each boss's own point.
    public static IReadOnlyList<string> EarlyColumnLabels(BossTimerRules rules) => rules switch
    {
        BossTimerRules.Paradigm => new[] { "-5%", "-10%", "-20%" },
        BossTimerRules.Anomaly => new[] { "Early" },
        _ => new[] { "87.5%" },
    };

    // Label for a spawn fraction, matching how the realm expresses it: Paradigm
    // names the early points by discount off the full timer ("-20%", "-10%",
    // "-5%"), Stock and Anomaly by elapsed fraction ("87.5%", "70%").
    // ASCII only — these labels ride the BBS wire in @timer replies, where a
    // Unicode minus degrades to '?'.
    public static string WindowLabel(BossTimerRules rules, double f)
    {
        if (f >= 1.0) return "full";
        if (rules == BossTimerRules.Paradigm)
            return $"-{Trim((1.0 - f) * 100.0)}%";
        return $"{Trim(f * 100.0)}%";
    }

    // Full respawn state for a kill: elapsed since kill vs the full timer. Expired
    // once elapsed reaches the full timer (the boss is guaranteed up — no longer
    // counting down). Otherwise reports time-to-full plus the earliest un-passed
    // early window (which is "full" itself once every early point has passed).
    public static BossWindowState Describe(BossTimerRules rules, double fullHours, TimeSpan elapsed)
    {
        double fullSecs = fullHours * 3600.0;
        double elapsedSecs = elapsed.TotalSeconds;
        if (fullSecs <= 0 || elapsedSecs >= fullSecs)
            return new BossWindowState(true, TimeSpan.Zero, "full", TimeSpan.Zero);

        TimeSpan fullRem = TimeSpan.FromSeconds(fullSecs - elapsedSecs);
        foreach (double f in SpawnFractions(rules, fullHours))
        {
            double pointSecs = f * fullSecs;
            if (elapsedSecs < pointSecs)
                return new BossWindowState(false, fullRem,
                    WindowLabel(rules, f), TimeSpan.FromSeconds(pointSecs - elapsedSecs));
        }
        // Past every early point but not yet full (only reachable through rounding);
        // the next event is the guaranteed spawn.
        return new BossWindowState(false, fullRem, "full", fullRem);
    }

    // Every un-passed early spawn window for a live timer, soonest first, each with its
    // remaining time. Excludes the guaranteed 100% point (FullRemaining already covers
    // that) and any window whose moment has already passed, so the list shrinks as the
    // timer runs down and is empty once every early point is behind us. Drives the
    // @timer report's full list of windows (the tab renders the same points as fixed
    // columns via EarlyFractionsInDisplayOrder).
    public static IReadOnlyList<(string Label, TimeSpan Remaining)> EarlyWindows(
        BossTimerRules rules, double fullHours, TimeSpan elapsed)
    {
        double fullSecs = fullHours * 3600.0;
        double elapsedSecs = elapsed.TotalSeconds;
        if (fullSecs <= 0) return Array.Empty<(string, TimeSpan)>();

        var windows = new List<(string, TimeSpan)>();
        foreach (double f in SpawnFractions(rules, fullHours))   // ascending; the trailing 1.0 is skipped
        {
            if (f >= 1.0) continue;
            double pointSecs = f * fullSecs;
            if (elapsedSecs < pointSecs)
                windows.Add((WindowLabel(rules, f), TimeSpan.FromSeconds(pointSecs - elapsedSecs)));
        }
        return windows;
    }

    // Hours (decimal) -> "2h14m" (or "45m" under an hour), clamped at zero. The
    // report format for @timer replies and the bug-report boss-timer capture.
    public static string FormatHours(double hours)
    {
        if (hours < 0) hours = 0;
        int totalMinutes = (int)Math.Round(hours * 60.0);
        int h = totalMinutes / 60, m = totalMinutes % 60;
        return h > 0 ? $"{h}h{m:D2}m" : $"{m}m";
    }

    // A remaining span -> "H:MM:SS" for the live status column (ticks every second).
    public static string FormatDuration(TimeSpan span)
    {
        if (span < TimeSpan.Zero) span = TimeSpan.Zero;
        int total = (int)span.TotalSeconds;
        return $"{total / 3600}:{(total / 60) % 60:D2}:{total % 60:D2}";
    }

    // The first daily cleanup instant strictly after killedAt, given the cleanup
    // wall-clock time-of-day in tz. A cleanup-only boss killed before this fires
    // reads DEAD until it, then ALIVE. DST-safe (offset resolved at the candidate
    // local time).
    public static DateTimeOffset NextCleanup(DateTimeOffset killedAt, TimeSpan timeOfDay, TimeZoneInfo tz)
    {
        DateTimeOffset killInTz = TimeZoneInfo.ConvertTime(killedAt, tz);
        DateTime candidateLocal = killInTz.Date + timeOfDay;               // same day at cleanup time
        DateTimeOffset candidate = new(candidateLocal, tz.GetUtcOffset(candidateLocal));
        if (candidate <= killedAt)
        {
            candidateLocal = candidateLocal.AddDays(1);
            candidate = new DateTimeOffset(candidateLocal, tz.GetUtcOffset(candidateLocal));
        }
        return candidate;
    }

    // Whole number without a trailing ".0"; one decimal otherwise (so 20 -> "20",
    // 87.5 -> "87.5").
    private static string Trim(double pct) =>
        Math.Abs(pct - Math.Round(pct)) < 0.01
            ? ((int)Math.Round(pct)).ToString()
            : pct.ToString("0.#");
}
