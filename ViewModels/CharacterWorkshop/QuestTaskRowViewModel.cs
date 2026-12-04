using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Quests.Tasks;

namespace MudPlay.ViewModels.CharacterWorkshop;

// One daily or weekly task in Quest Status: what it asks, what it pays, and where it
// stands for this character (done since the reset, under way with its counts, or open),
// and its Auto-run, null while it can't be offered (no runner, or a run under way).
public sealed class QuestTaskRowViewModel
{
    public QuestTaskRowViewModel(QuestTask task, string status, string goals, IRelayCommand? run = null)
    {
        ArgumentNullException.ThrowIfNull(task);
        Name = task.Name;
        Number = task.Number;
        Kind = task.Kind == QuestTaskKind.Daily ? "daily" : "weekly";
        Reward = task.Reward;
        Status = status;
        Goals = goals;
        RunCommand = run;
        Directions = string.Join("\n", task.Goals.Where(g => g.How.Length > 0).Select(g => $"{g.Label}: {g.How}"));
    }

    public string Name { get; }

    // Its number in the giver's list, the one `accept` takes.
    public int Number { get; }

    public string Kind { get; }

    public string Reward { get; }

    public string Status { get; }

    public bool HasStatus => Status.Length > 0;

    // The goals, one a line, with the server's counts when the task is under way.
    public string Goals { get; }

    public IRelayCommand? RunCommand { get; }

    public bool CanRun => RunCommand is not null;

    // Where and how for each goal, from the task's note: the goals' tooltip.
    public string Directions { get; }
}
