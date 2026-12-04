using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;
using MudPlay.Game.Quests.Tasks;
using MudPlay.Models.Profile;
using MudPlay.Services;

namespace MudPlay.ViewModels.CharacterWorkshop;

// Quest Status's daily and weekly tasks (Anomaly), listed the way its quests are: the
// Daily and Weekly chips put the tasks' cards in the list (Kind), the search box
// narrows them, and the picked one fills the detail pane. The cards come from the
// givers in the game data and this character's ledger from the server's `quest` reply
// (QuestTaskTracker); the header's tile shows the dailies left and the time to each
// reset. Tasks of the character's level band are listed; ShowAllGivers adds the rest.
// With a runner, each task offers Auto-run (QuestTaskRunner), whose state shows in the
// tab's Automatic quest strip.
public sealed partial class QuestTasksViewModel : ObservableObject, IDisposable
{
    private readonly QuestTaskTracker _tracker;
    private readonly Func<int> _level;
    private readonly Func<RoomKey, Task>? _walk;
    private readonly Func<TimeSpan, Action, IDisposable> _schedule;
    private readonly QuestTaskRunner? _runner;
    private readonly List<QuestTaskCardViewModel> _all = new();
    private IDisposable? _tick;
    private bool _disposed;
    private string _search = string.Empty;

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

    // The cards the list shows: the Kind picked, narrowed by the search.
    public ObservableCollection<QuestTaskCardViewModel> Cards { get; } = new();

    [ObservableProperty] private bool _hasTasks;
    [ObservableProperty] private int _dailyCount;
    [ObservableProperty] private int _weeklyCount;

    // The header tile: the dailies left today, and the time to each reset.
    [ObservableProperty] private string _dailiesLeftText = string.Empty;
    [ObservableProperty] private string _resetsText = string.Empty;

    // Which tasks the list shows; null while the list shows quests.
    [ObservableProperty] private QuestTaskKind? _kind;

    // Off: only the tasks of the character's level band (every task while the level
    // isn't known). On: every giver's.
    [ObservableProperty] private bool _showAllGivers;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    private QuestTaskCardViewModel? _selected;

    public bool HasSelection => Selected is not null;

    public bool HasNoMatches => Kind is not null && Cards.Count == 0;

    partial void OnKindChanged(QuestTaskKind? value) => Filter();

    partial void OnShowAllGiversChanged(bool value) => Rebuild();

    partial void OnSelectedChanged(QuestTaskCardViewModel? oldValue, QuestTaskCardViewModel? newValue)
    {
        if (oldValue is not null) oldValue.IsSelected = false;
        if (newValue is not null) newValue.IsSelected = true;
    }

    // The tab's search box, which narrows the tasks by name as it does the quests.
    public void Search(string text)
    {
        _search = (text ?? string.Empty).Trim();
        Filter();
    }

    [RelayCommand]
    private void Select(QuestTaskCardViewModel? card)
    {
        if (card is not null) Selected = card;
    }

    [RelayCommand]
    private void Read() => _tracker.Refresh("Quest Status asked");

    // ----- The run ------------------------------------------------------------------

    // The task run's state line, why it holds or ended, and why a start was refused.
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

    // The run's state line moves every few seconds; the cards, which offer Auto-run only
    // while no run is active, are rebuilt only when that changes.
    private void OnRunChanged()
    {
        if (_disposed) return;
        _refusal = null;
        bool was = RunActive;
        ShowRun();
        if (was != RunActive) Rebuild();
    }

    private void ShowRun()
    {
        if (_runner is null) return;
        QuestTaskRunStatus status = _runner.Status;
        RunActive = _runner.Active;
        RunPaused = status.State == QuestTaskRunState.Paused;
        if (_refusal is { } refusal)
        {
            HasRun = true;
            RunLine = $"{refusal.Task}: not started";
            RunReason = refusal.Why;
            return;
        }
        if (status.State == QuestTaskRunState.Idle) return;
        HasRun = true;
        string state = status.State switch
        {
            QuestTaskRunState.Running => "running",
            QuestTaskRunState.Paused => "paused",
            QuestTaskRunState.Done => "turned in",
            QuestTaskRunState.Stopped => "stopped",
            _ => "couldn't run",
        };
        RunLine = status.Doing.Length > 0 && status.State != QuestTaskRunState.Done
            ? $"{status.Task}: {state} · {status.Doing}"
            : $"{status.Task}: {state}";
        RunReason = status.Reason ?? string.Empty;
    }

    // ----- Building ------------------------------------------------------------------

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
        _all.Clear();
        foreach (QuestTaskGiver giver in givers)
        {
            bool yours = level <= 0 || giver.IsFor(level);
            if (!ShowAllGivers && !yours) continue;
            IRelayCommand? walk = (giver.Room ?? giver.Dailies.FirstOrDefault()?.TurnIn) is { } room && _walk is { } go
                ? new AsyncRelayCommand(() => go(room)) : null;
            IEnumerable<QuestTask> tasks = giver.Weekly is { } weekly ? giver.Dailies.Append(weekly) : giver.Dailies;
            foreach (QuestTask task in tasks)
                _all.Add(new QuestTaskCardViewModel(task, giver, yours, ledger, RunFor(task), walk));
        }
        // Under way first, then open, then done or given up; within that, by level band
        // and the giver's own order.
        _all.Sort((a, b) =>
        {
            int c = Rank(a).CompareTo(Rank(b));
            if (c != 0) return c;
            c = a.Task.LevelFrom.CompareTo(b.Task.LevelFrom);
            return c != 0 ? c : a.Number.CompareTo(b.Number);
        });
        DailyCount = _all.Count(c => c.Task.Kind == QuestTaskKind.Daily);
        WeeklyCount = _all.Count(c => c.Task.Kind == QuestTaskKind.Weekly);
        ShowLedger(ledger);
        Filter();
        ShowRun();
    }

    private static int Rank(QuestTaskCardViewModel card) => card.IsUnderWay ? 0 : card.IsOpen ? 1 : 2;

    private IRelayCommand? RunFor(QuestTask task) =>
        _runner is null || _runner.Active ? null : new RelayCommand(() => StartRun(task));

    private void Filter()
    {
        (string Name, QuestTaskKind Kind)? picked = Selected is { } sel ? (sel.Name, sel.Task.Kind) : null;
        Cards.Clear();
        if (Kind is { } kind)
            foreach (QuestTaskCardViewModel card in _all)
                if (card.Task.Kind == kind
                    && (_search.Length == 0 || card.Name.Contains(_search, StringComparison.CurrentCultureIgnoreCase)))
                    Cards.Add(card);
        Selected = Cards.FirstOrDefault(c => picked == (c.Name, c.Task.Kind)) ?? Cards.FirstOrDefault();
        OnPropertyChanged(nameof(HasNoMatches));
    }

    private void ShowLedger(QuestTaskLedger? ledger)
    {
        if (ledger is null)
        {
            DailiesLeftText = "not read yet";
            ResetsText = "press Read, or type quest in the game";
            return;
        }
        DateTimeOffset now = DateTimeOffset.Now;
        DailiesLeftText = ledger.DailiesLeft is int n
            ? string.Create(CultureInfo.InvariantCulture, $"{n} of {QuestTaskTracker.DailiesPerDay} dailies left")
            : "dailies left not known";
        ResetsText = string.Join(" · ", new[]
        {
            ledger.DailyResetAt is { } d ? $"dailies reset in {Until(d - now)}" : string.Empty,
            ledger.WeeklyResetAt is { } w ? $"weekly in {Until(w - now)}" : string.Empty,
        }.Where(p => p.Length > 0));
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
