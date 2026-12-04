namespace MudPlay.Game.Quests.Tasks;

// A task run's state line for Quest Status: the task, what the run is doing this moment
// ("walking to Noble Paladin Winterhawk (1/254)", "hunting giant rats killed (19 of 25)")
// and, paused or ended, why.
public sealed record QuestTaskRunStatus(QuestTaskRunState State, string Task, string Doing, string? Reason)
{
    public static QuestTaskRunStatus Idle { get; } = new(QuestTaskRunState.Idle, string.Empty, string.Empty, null);
}
