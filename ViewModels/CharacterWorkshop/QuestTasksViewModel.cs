using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;
using MudPlay.Game.Quests.Tasks;
using MudPlay.Models.Profile;
using MudPlay.Services;

namespace MudPlay.ViewModels.CharacterWorkshop;

// Quest Status's daily and weekly tasks (Anomaly): the givers and their tasks from the
// game data, and this character's ledger from the server's `quest` reply
// (QuestTaskTracker): what is under way with its counts, what was done since the
// resets, the dailies left and the time to each reset. The giver of the character's
// level band leads; the others show on request. With a runner, each task offers Auto-run
// (QuestTaskRunner) and the run's state shows above the givers.
public sealed partial class QuestTasksViewModel : ObservableObject, IDisposable
{
    private readonly QuestTaskTracker _tracker;
    private readonly Func<int> _level;
    private readonly Func<RoomKey, Task>? _walk;
    private readonly Func<TimeSpan, Action, IDisposable> _schedule;
    private readonly QuestTaskRunner? _runner;
    private IDisposable? _tick;
    private bool _disposed;

    public QuestTasksViewModel(QuestTaskTracker tracker, Func<int> level, Func<RoomKey, Task>? walk = null,
        Func<TimeSpan, Action, IDisposable>? schedule = null, QuestTaskRunner? runner = null)
    {
        _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        _level = level ?? throw new ArgumentNullException(nameof(level));
        _walk = walk;
        _schedule = schedule ?? DispatcherTicks.Once;
        _runner = runner;
        _tracker.Changed += OnChanged;
        if (_runner is not null) _runner.StatusChanged += OnRunChanged;
        Rebuild();
        Tick();
    }

    public ObservableCollection<QuestTaskGiverViewModel> Givers { get; } = new();

    [ObservableProperty] private bool _hasTasks;
    [ObservableProperty] private string _summary = string.Empty;
    [ObservableProperty] private string _underWay = string.Empty;

    // Off: only the giver of the character's level band (all of them while the level
    // isn't known). On: every giver.
    [ObservableProperty] private bool _showAllGivers;

    public bool HasUnderWay => UnderWay.Length > 0;

    // The task run: its state line, why it holds or ended, and why a start was refused.
    [ObservableProperty] private string _runLine = string.Empty;
    [ObservableProperty] private string _runReason = string.Empty;
    [ObservableProperty] private bool _hasRun;
    [ObservableProperty] private bool _runPaused;
    [ObservableProperty] private bool _runActive;

    public bool HasRunReason => RunReason.Length > 0;

    partial void OnRunReasonChanged(string value) => OnPropertyChanged(nameof(HasRunReason));

    [RelayCommand]
    private void PauseRun() => _runner?.Pause();

    [RelayCommand]
    private void ResumeRun() => _runner?.Resume();

    [RelayCommand]
    private void StopRun() => _runner?.Stop();

    // Why the last Auto-run pressed didn't start, shown until the run's state moves.
    private (string Task, string Why)? _refusal;

    private void StartRun(QuestTask task)
    {
        if (_runner?.Start(task) is not { } refused) return;
        _refusal = (task.Name, refused);
        ShowRun();
    }

    // The run's state line moves every few seconds; the rows, which offer Auto-run only
    // while no run is active, are rebuilt only when that changes.
    private void OnRunChanged()
    {
        if (_disposed) return;
        _refusal = null;
        bool was = RunActive;
        ShowRun();
        if (was != RunActive) Rebuild();
    }

    partial void OnUnderWayChanged(string value) => OnPropertyChanged(nameof(HasUnderWay));

    partial void OnShowAllGiversChanged(bool value) => Rebuild();

    [RelayCommand]
    private void Read() => _tracker.Refresh("Quest Status asked");

    private void OnChanged()
    {
        if (!_disposed) Rebuild();
    }

    public void Rebuild()
    {
        IReadOnlyList<QuestTaskGiver> givers = _tracker.Givers;
        HasTasks = givers.Count > 0;
        QuestTaskLedger? ledger = _tracker.Ledger();
        int level = _level();
        Givers.Clear();
        foreach (QuestTaskGiver giver in givers)
        {
            bool yours = level > 0 && giver.IsFor(level);
            if (!ShowAllGivers && level > 0 && !yours) continue;
            List<QuestTaskRowViewModel> rows = giver.Dailies.Select(t => Row(t, ledger, RunFor(t))).ToList();
            if (giver.Weekly is { } weekly) rows.Add(Row(weekly, ledger, RunFor(weekly)));
            IRelayCommand? walk = giver.Room is { } room && _walk is { } go ? new AsyncRelayCommand(() => go(room)) : null;
            Givers.Add(new QuestTaskGiverViewModel(giver, yours, rows, walk));
        }
        UnderWay = ledger is null ? string.Empty
            : string.Join("\n", new[] { ledger.Daily, ledger.Weekly }.OfType<QuestTaskProgress>()
                .Select(t => $"{t.Name} ({t.Giver}): {string.Join(", ", t.Goals.Select(g => $"{g.Label} {g.Done} of {g.Wanted}"))}"));
        Summary = SummaryOf(ledger);
        ShowRun();
    }

    private IRelayCommand? RunFor(QuestTask task) =>
        _runner is null || _runner.Active ? null : new RelayCommand(() => StartRun(task));

    private void ShowRun()
    {
        if (_runner is null) return;
        QuestTaskRunStatus status = _runner.Status;
        RunActive = _runner.Active;
        RunPaused = status.State == QuestTaskRunState.Paused;
        if (_refusal is { } refusal)
        {
            HasRun = true;
            RunLine = $"Auto-run {refusal.Task}: not started";
            RunReason = refusal.Why;
            return;
        }
        if (status.State == QuestTaskRunState.Idle) return;
        HasRun = true;
        string state = status.State switch
        {
            QuestTaskRunState.Running => "running",
            QuestTaskRunState.Paused => "paused",
            QuestTaskRunState.Done => "done",
            QuestTaskRunState.Stopped => "stopped",
            _ => "couldn't run",
        };
        RunLine = status.Doing.Length > 0 ? $"Auto-run {status.Task}: {state} · {status.Doing}" : $"Auto-run {status.Task}: {state}";
        RunReason = status.Reason ?? string.Empty;
    }

    private static QuestTaskRowViewModel Row(QuestTask task, QuestTaskLedger? ledger, IRelayCommand? run)
    {
        QuestTaskProgress? active = task.Kind == QuestTaskKind.Daily ? ledger?.Daily : ledger?.Weekly;
        bool underWay = active is not null && active.Name.Equals(task.Name, StringComparison.OrdinalIgnoreCase)
                        && active.Giver.Equals(task.Giver, StringComparison.OrdinalIgnoreCase);
        bool daily = task.Kind == QuestTaskKind.Daily;
        bool done = daily
            ? ledger?.DoneToday.Contains(task.Name, StringComparer.OrdinalIgnoreCase) == true
            : string.Equals(ledger?.WeeklyDone, task.Name, StringComparison.OrdinalIgnoreCase);
        bool gaveUp = daily
            ? ledger?.AbandonedToday.Contains(task.Name, StringComparer.OrdinalIgnoreCase) == true
            : string.Equals(ledger?.WeeklyAbandoned, task.Name, StringComparison.OrdinalIgnoreCase);
        string status = done ? (daily ? "done today" : "done this week")
            : gaveUp ? (daily ? "given up today" : "given up this week")
            : underWay ? "under way" : string.Empty;
        string goals = string.Join("\n", task.Goals.Select(g =>
        {
            QuestTaskGoal? counted = underWay ? active!.Goals.FirstOrDefault(c => c.Label.Equals(g.Label, StringComparison.OrdinalIgnoreCase)) : null;
            string count = counted is not null ? $" ({counted.Done} of {counted.Wanted})"
                : g.Count > 1 ? string.Create(CultureInfo.InvariantCulture, $" ({g.Count})") : string.Empty;
            return $"• {g.Label}{count}";
        }));
        return new QuestTaskRowViewModel(task, status, goals, run);
    }

    private string SummaryOf(QuestTaskLedger? ledger)
    {
        if (ledger is null) return "Not read yet: press Read, or type `quest` in the game.";
        DateTimeOffset now = DateTimeOffset.Now;
        string left = ledger.DailiesLeft is int n
            ? string.Create(CultureInfo.InvariantCulture, $"{n} of {QuestTaskTracker.DailiesPerDay} dailies left today")
            : "dailies left not known";
        string daily = ledger.DailyResetAt is { } d ? $"dailies reset in {Until(d - now)}" : string.Empty;
        string weekly = ledger.WeeklyResetAt is { } w ? $"weekly in {Until(w - now)}" : string.Empty;
        return string.Join(" · ", new[] { left, daily, weekly }.Where(p => p.Length > 0));
    }

    // "5h 17m", "5d 5h": the way the server counts down, to the minute.
    private static string Until(TimeSpan span)
    {
        if (span <= TimeSpan.Zero) return "a moment";
        return span.TotalDays >= 1
            ? string.Create(CultureInfo.InvariantCulture, $"{(int)span.TotalDays}d {span.Hours}h")
            : string.Create(CultureInfo.InvariantCulture, $"{(int)span.TotalHours}h {span.Minutes}m");
    }

    // The countdowns move on a minute at a time, and a reset that comes is applied.
    private void Tick()
    {
        if (_disposed) return;
        _tick = _schedule(TimeSpan.FromMinutes(1), () =>
        {
            if (_disposed) return;
            Rebuild();
            Tick();
        });
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _tracker.Changed -= OnChanged;
        if (_runner is not null) _runner.StatusChanged -= OnRunChanged;
        _tick?.Dispose();
    }
}
