using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;
using MudPlay.Game.Quests;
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
    private readonly Func<long> _levelSpan;
    // The names of the game data's loops, for a task's steps picker; none when not given.
    private readonly Func<IReadOnlyList<string>> _loopNames;
    private readonly List<QuestTaskCardViewModel> _all = new();
    private IDisposable? _tick;
    private bool _disposed;
    private string _search = string.Empty;

    public QuestTasksViewModel(QuestTaskTracker tracker, Func<int> level, Func<RoomKey, Task>? walk = null,
        Func<TimeSpan, Action, IDisposable>? schedule = null, QuestTaskRunner? runner = null, Func<long>? levelSpan = null,
        Func<IReadOnlyList<string>>? loopNames = null)
    {
        _loopNames = loopNames ?? (static () => Array.Empty<string>());
        _levelSpan = levelSpan ?? (static () => 0);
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

    // The task cards Quest Status lists beside its quests: none while Listed is off, else
    // the Kind picked (both kinds with none), narrowed to the Shelf picked and the search.
    public ObservableCollection<QuestTaskCardViewModel> Cards { get; } = new();

    // Cards was filled again.
    public event Action? Filtered;

    [ObservableProperty] private bool _hasTasks;
    [ObservableProperty] private int _dailyCount;
    [ObservableProperty] private int _weeklyCount;

    // The header tile: the dailies and the weekly left, each red with none left, and the
    // time to each reset.
    [ObservableProperty] private string _dailiesLeftText = string.Empty;
    [ObservableProperty] private bool _noDailiesLeft;
    [ObservableProperty] private string _weeklyLeftText = string.Empty;
    [ObservableProperty] private bool _noWeeklyLeft;
    [ObservableProperty] private string _resetsText = string.Empty;

    // The task chip picked (Daily or Weekly), which the header counts; null with none.
    [ObservableProperty] private QuestTaskKind? _kind;

    // Whether tasks are listed at all: off under the Standard chip, which lists the
    // one-time quests alone.
    [ObservableProperty] private bool _listed = true;

    // The shelf the list is narrowed to; null for every shelf.
    [ObservableProperty] private QuestShelf? _shelf;

    partial void OnListedChanged(bool value) => Filter();

    partial void OnShelfChanged(QuestShelf? value) => Filter();

    // Off: only the tasks of the character's level band (every task while the level
    // isn't known). On: every giver's.
    [ObservableProperty] private bool _showAllGivers;

    [ObservableProperty]
    private QuestTaskCardViewModel? _selected;

    // How many tasks a shelf (null: every shelf) holds of those listed, the search aside:
    // the count on the shelf's chip.
    public int CountOn(QuestShelf? shelf) =>
        Listed ? _all.Count(c => (Kind is not { } kind || c.Task.Kind == kind) && (shelf is null || c.Shelf == shelf)) : 0;

    partial void OnKindChanged(QuestTaskKind? value)
    {
        Filter();
        Tally(_tracker.Ledger());
    }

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

    // ----- The header, under a task chip ------------------------------------------------

    // The picked kind's tasks by where they stand, as the header's bar counts them.
    [ObservableProperty] private int _openCount;
    [ObservableProperty] private int _underWayCount;
    [ObservableProperty] private int _givenUpCount;
    [ObservableProperty] private int _doneCount;

    // The ring: the day's (or week's) slots spent, of how many there are.
    [ObservableProperty] private int _slotsUsed;
    [ObservableProperty] private int _slotsTotal;

    // The experience the slots left pay: each task pays a share of the exp of the
    // character's current level (GAME_MECHANICS "Anomaly daily and weekly tasks"), the
    // dailies once a slot. Null while the level's exp isn't known.
    [ObservableProperty] private long? _expLeft;

    private void Tally(QuestTaskLedger? ledger)
    {
        List<QuestTaskCardViewModel> kind = Kind is { } k ? _all.Where(c => c.Task.Kind == k).ToList() : new();
        OpenCount = kind.Count(c => c.IsOpen || c.IsSpent);
        UnderWayCount = kind.Count(c => c.IsUnderWay);
        GivenUpCount = kind.Count(c => c.IsGivenUp && !c.IsUnderWay);
        DoneCount = kind.Count(c => c.IsDone && !c.IsUnderWay && !c.IsGivenUp);
        bool daily = Kind == QuestTaskKind.Daily;
        int left = daily
            ? ledger?.DailiesLeft ?? QuestTaskTracker.DailiesPerDay
            : (ledger?.WeeklyDone ?? ledger?.WeeklyAbandoned) is null ? 1 : 0;
        SlotsTotal = daily ? QuestTaskTracker.DailiesPerDay : 1;
        SlotsUsed = SlotsTotal - Math.Min(left, SlotsTotal);
        long span = _levelSpan();
        int percent = kind.Where(c => c.IsYourBand).Select(c => c.ExpPercent).DefaultIfEmpty(0).Max();
        ExpLeft = span <= 0 || Kind is null ? null : span * percent / 100 * left;
    }

    // ----- The run ------------------------------------------------------------------

    // The task run as the strip shows it: "Currently running: <task>" (or how it stands),
    // "Current action: <what it is doing>", and why it holds, ended or didn't start.
    [ObservableProperty] private string _runLabel = string.Empty;
    [ObservableProperty] private string _runName = string.Empty;
    [ObservableProperty] private string _runAction = string.Empty;
    [ObservableProperty] private string _runReason = string.Empty;

    // The task the run is for, so the tab can pick its card.
    public QuestTaskKind? RunKind { get; private set; }

    public bool HasRunAction => RunAction.Length > 0;

    partial void OnRunActionChanged(string value) => OnPropertyChanged(nameof(HasRunAction));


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

    // A daily turned in while the day has slots left: the strip offers to run it again
    // (the same daily may fill every slot; GAME_MECHANICS "Anomaly daily and weekly tasks").
    [ObservableProperty] private bool _canRunAgain;

    [RelayCommand]
    private void RunAgain()
    {
        if (CanRunAgain && _runner?.Task is { } task) StartRun(task, _runner.Party);
    }

    // Why the last Auto-run pressed didn't start, shown until the run's state moves.
    private (QuestTask Task, string Why)? _refusal;

    private void StartRun(QuestTask task, bool party)
    {
        if (_runner is null) return;
        if (_runner.Start(task, party) is not { } refused)
        {
            Guides.GuideActions.Report(Guides.GuideActions.TaskRunStarted);
            return;
        }
        _refusal = (task, refused);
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
            RunLabel = "Not started:";
            RunName = refusal.Task.Name;
            RunKind = refusal.Task.Kind;
            RunAction = string.Empty;
            RunReason = refusal.Why;
            CanRunAgain = false;
            return;
        }
        if (status.State == QuestTaskRunState.Idle) return;
        HasRun = true;
        RunLabel = status.State switch
        {
            QuestTaskRunState.Running => _runner.Party ? "Currently running for the party:" : "Currently running:",
            QuestTaskRunState.Paused => _runner.Party ? "Paused party run:" : "Paused:",
            QuestTaskRunState.Done => "Turned in:",
            QuestTaskRunState.Stopped => "Stopped:",
            _ => "Couldn't run:",
        };
        RunName = status.Task;
        RunKind = _runner.Task?.Kind ?? RunKind;
        RunAction = status.State is QuestTaskRunState.Running or QuestTaskRunState.Paused ? status.Doing : string.Empty;
        RunReason = status.Reason ?? string.Empty;
        CanRunAgain = status.State == QuestTaskRunState.Done && !_runner.Active
            && _runner.Task?.Kind == QuestTaskKind.Daily && _tracker.Ledger()?.DailiesLeft is > 0;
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
        bool dailiesSpent = ledger?.DailiesLeft == 0;
        bool weeklySpent = (ledger?.WeeklyDone ?? ledger?.WeeklyAbandoned) is not null;
        IReadOnlyList<string> loops = _loopNames();
        _all.Clear();
        foreach (QuestTaskGiver giver in givers)
        {
            bool yours = level <= 0 || giver.IsFor(level);
            if (!ShowAllGivers && !yours) continue;
            IRelayCommand? walk = (giver.Room ?? giver.Dailies.FirstOrDefault()?.TurnIn) is { } room && _walk is { } go
                ? new AsyncRelayCommand(() => go(room)) : null;
            IEnumerable<QuestTask> tasks = giver.Weekly is { } weekly ? giver.Dailies.Append(weekly) : giver.Dailies;
            foreach (QuestTask task in tasks)
            {
                bool spent = task.Kind == QuestTaskKind.Daily ? dailiesSpent : weeklySpent;
                _all.Add(new QuestTaskCardViewModel(task, giver, yours, ledger,
                    spent ? null : RunFor(task, party: false), spent ? null : RunFor(task, party: true), walk, spent,
                    _tracker.LoopFor(task), loops, _tracker.SetLoop));
            }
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
        Tally(ledger);
        ShowRun();
    }

    private static int Rank(QuestTaskCardViewModel card) => card.IsUnderWay ? 0 : card.IsOpen ? 1 : 2;

    private IRelayCommand? RunFor(QuestTask task, bool party) =>
        _runner is null || _runner.Active ? null : new RelayCommand(() => StartRun(task, party));

    private void Filter()
    {
        (string Name, QuestTaskKind Kind)? picked = Selected is { } sel ? (sel.Name, sel.Task.Kind) : null;
        Cards.Clear();
        if (Listed)
            foreach (QuestTaskCardViewModel card in _all)
                if ((Kind is not { } kind || card.Task.Kind == kind)
                    && (Shelf is not { } shelf || card.Shelf == shelf)
                    && (_search.Length == 0 || card.Name.Contains(_search, StringComparison.CurrentCultureIgnoreCase)))
                    Cards.Add(card);
        Selected = Cards.FirstOrDefault(c => picked == (c.Name, c.Task.Kind)) ?? Cards.FirstOrDefault();
        Filtered?.Invoke();
    }

    private void ShowLedger(QuestTaskLedger? ledger)
    {
        if (ledger is null)
        {
            DailiesLeftText = "not read yet";
            WeeklyLeftText = string.Empty;
            NoDailiesLeft = NoWeeklyLeft = false;
            ResetsText = "read on entering the game, or type quest";
            return;
        }
        DateTimeOffset now = DateTimeOffset.Now;
        DailiesLeftText = ledger.DailiesLeft is int n
            ? string.Create(CultureInfo.InvariantCulture, $"{n} of {QuestTaskTracker.DailiesPerDay} dailies left")
            : "dailies left not known";
        NoDailiesLeft = ledger.DailiesLeft == 0;
        NoWeeklyLeft = (ledger.WeeklyDone ?? ledger.WeeklyAbandoned) is not null;
        WeeklyLeftText = NoWeeklyLeft ? "0 of 1 weekly left" : "1 of 1 weekly left";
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
