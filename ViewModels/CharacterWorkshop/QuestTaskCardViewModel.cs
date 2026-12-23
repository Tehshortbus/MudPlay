using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;
using MudPlay.Game.Quests;
using MudPlay.Game.Quests.Tasks;
using MudPlay.Models.Profile;

namespace MudPlay.ViewModels.CharacterWorkshop;

// One daily or weekly task in Quest Status, shown as a quest is: a card in the list
// under the Daily or Weekly chip, and in full in the detail pane. Where it stands for
// this character comes from the server's ledger (done since the reset, given up, under
// way with its counts, or open). Run is its Auto-run Solo and PartyRun its Auto-run Party,
// null while one can't be offered (no runner, a run under way, or no slot of its kind
// left); Walk takes the character to its giver. spent: no slot of its kind is left (five
// dailies today, this week's weekly). loop: the loop this character runs for it in place
// of the run's own steps, null for those; loops: the game data's library to pick from;
// setLoop: saves a pick, null for the run's own steps.
public sealed partial class QuestTaskCardViewModel : ObservableObject
{
    public QuestTaskCardViewModel(QuestTask task, QuestTaskGiver giver, bool yourBand, QuestTaskLedger? ledger,
        IRelayCommand? run, IRelayCommand? partyRun, IRelayCommand? walk, bool spent = false,
        string? loop = null, IReadOnlyList<string>? loops = null, Action<QuestTask, string?>? setLoop = null)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(giver);
        Task = task;
        IsYourBand = yourBand;
        RunCommand = run;
        _setLoop = setLoop;
        List<string> choices = new() { OwnSteps };
        foreach (string name in loops ?? Array.Empty<string>())
            if (!choices.Contains(name, StringComparer.OrdinalIgnoreCase)) choices.Add(name);
        // A pick whose loop is gone from the library still shows: the run says it can't start it.
        if (loop is not null && !choices.Contains(loop, StringComparer.OrdinalIgnoreCase)) choices.Add(loop);
        StepChoices = choices;
        _stepChoice = loop is null ? OwnSteps : choices.First(c => c.Equals(loop, StringComparison.OrdinalIgnoreCase));
        PartyRunCommand = partyRun;
        WalkCommand = walk;
        Room = giver.Room ?? task.TurnIn;
        Levels = task.LevelTo >= 9999
            ? string.Create(CultureInfo.InvariantCulture, $"levels {task.LevelFrom}+")
            : string.Create(CultureInfo.InvariantCulture, $"levels {task.LevelFrom}–{task.LevelTo}");

        bool daily = task.Kind == QuestTaskKind.Daily;
        QuestTaskProgress? active = daily ? ledger?.Daily : ledger?.Weekly;
        IsUnderWay = active is not null && active.Name.Equals(task.Name, StringComparison.OrdinalIgnoreCase)
                     && active.Giver.Equals(task.Giver, StringComparison.OrdinalIgnoreCase);
        IsDone = daily
            ? ledger?.DoneToday.Contains(task.Name, StringComparer.OrdinalIgnoreCase) == true
            : string.Equals(ledger?.WeeklyDone, task.Name, StringComparison.OrdinalIgnoreCase);
        IsGivenUp = daily
            ? ledger?.AbandonedToday.Contains(task.Name, StringComparer.OrdinalIgnoreCase) == true
            : string.Equals(ledger?.WeeklyAbandoned, task.Name, StringComparison.OrdinalIgnoreCase);
        // An open task with no slot of its kind left can be looked at but not run (user,
        // 2026-12-04).
        IsSpent = spent && !IsUnderWay;
        // A daily may be taken again the same day (user, 2026-12-04): under way wins.
        Status = IsUnderWay ? "Under way"
            : IsDone ? (daily ? "Done today" : "Done this week")
            : IsGivenUp ? (daily ? "Given up today" : "Given up this week")
            : !yourBand ? "Other level"
            : IsSpent ? (daily ? "✕ No dailies left" : "✕ Weekly spent")
            : "Open";
        // Where it stands on Quest Status's shelves, beside the quests: taken or open to
        // take is Available, another band Not yet, and Done once its kind's slots are spent
        // (the day's five dailies, the week's one weekly) or it was given up. A daily done
        // today is still Available while a slot is left: the same daily can fill every one
        // of the five (user, 2026-12-04).
        Shelf = IsUnderWay ? QuestShelf.Available
            : !yourBand ? QuestShelf.NotYet
            : IsSpent || IsGivenUp ? QuestShelf.Done
            : IsDone && !daily ? QuestShelf.Done
            : QuestShelf.Available;

        List<QuestTaskGoalRow> goals = new();
        int done = 0, wanted = 0;
        foreach (QuestTaskGoalNote note in task.Goals)
        {
            QuestTaskGoal? counted = IsUnderWay
                ? active!.Goals.FirstOrDefault(g => g.Label.Equals(note.Label, StringComparison.OrdinalIgnoreCase))
                : null;
            int have = counted?.Done ?? 0, want = counted?.Wanted ?? note.Count;
            done += Math.Min(have, want);
            wanted += want;
            goals.Add(new QuestTaskGoalRow(note.Label,
                counted is not null
                    ? string.Create(CultureInfo.InvariantCulture, $"{have} of {want}")
                    : note.Count > 1 ? string.Create(CultureInfo.InvariantCulture, $"{note.Count}") : string.Empty,
                note.How, counted is not null && have >= want));
        }
        Goals = goals;
        ProgressFraction = wanted == 0 ? 0 : (double)done / wanted;
        ProgressText = string.Create(CultureInfo.InvariantCulture, $"{done}/{wanted}");
        NextGoalText = goals.FirstOrDefault(g => !g.IsDone) is { } next
            ? (next.CountText.Length > 0 && IsUnderWay ? $"{next.Label}: {next.CountText}" : next.Label)
            : string.Empty;
    }

    public QuestTask Task { get; }

    public string Name => Task.Name;

    // Its number in the giver's list, the one `accept` takes.
    public int Number => Task.Number;

    public string KindText => Task.Kind == QuestTaskKind.Daily ? "Daily" : "Weekly";

    public bool IsDaily => Task.Kind == QuestTaskKind.Daily;

    public bool IsWeekly => Task.Kind == QuestTaskKind.Weekly;

    public QuestShelf Shelf { get; }

    // No slot of its kind is left: Auto-run is crossed out.
    public bool IsSpent { get; }

    // Open but for the slot: the card's status is crossed out too.
    public bool IsLockedOut => IsSpent && IsYourBand && !IsDone && !IsGivenUp;

    public string Giver => Task.Giver;

    public string Levels { get; }

    public bool IsYourBand { get; }

    public string Reward => Task.Reward;

    public bool HasReward => Reward.Length > 0;

    // The share of a level's exp the task pays ("20% of a level in experience"), 0 when
    // its reward names none.
    public int ExpPercent => ExpShare().Match(Reward) is { Success: true } m
        ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0;

    [System.Text.RegularExpressions.GeneratedRegex(@"(\d{1,3})% of a level in experience")]
    private static partial System.Text.RegularExpressions.Regex ExpShare();

    public string Status { get; }

    public bool IsUnderWay { get; }

    public bool IsDone { get; }

    public bool IsGivenUp { get; }

    public bool IsOpen => !IsUnderWay && !IsDone && !IsGivenUp && !IsSpent;

    public IReadOnlyList<QuestTaskGoalRow> Goals { get; }

    // How far the goals are counted, while under way.
    public double ProgressFraction { get; }

    public string ProgressText { get; }

    public string NextGoalText { get; }

    public bool HasNextGoal => NextGoalText.Length > 0;

    public RoomKey? Room { get; }

    public string RoomText => Room is { } r ? $"{r.Map}/{r.Room}" : string.Empty;

    public IRelayCommand? WalkCommand { get; }

    public bool CanWalk => Room is not null && WalkCommand is not null;

    public IRelayCommand? RunCommand { get; }

    public bool CanRun => RunCommand is not null;

    public IRelayCommand? PartyRunCommand { get; }

    [ObservableProperty] private bool _isSelected;

    // ----- How it is run ---------------------------------------------------------------
    // The run's own steps, or a loop of the library the player picked in their place
    // (user, 2026-12-23): taking the task, its progress and the turn-in stay the run's.
    public const string OwnSteps = "The run's own steps";

    private readonly Action<QuestTask, string?>? _setLoop;

    public IReadOnlyList<string> StepChoices { get; }

    public bool CanPickSteps => _setLoop is not null;

    [ObservableProperty] private string _stepChoice;

    partial void OnStepChoiceChanged(string value) =>
        _setLoop?.Invoke(Task, string.IsNullOrEmpty(value) || value == OwnSteps ? null : value);
}
