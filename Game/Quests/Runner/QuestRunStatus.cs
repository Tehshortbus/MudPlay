namespace MudPlay.Game.Quests.Runner;

// A quest run's state line for the journal. Objective is the step being worked with its
// flag move ("`ask annora quest` (126: 2 → 3)"); Action what the run is doing this
// moment ("walking to 12/345", "reading flag 126"); Progress the last confirmed server
// value ("126 = 2") and ProgressSource where it came from. Reason says why the run is
// paused, stopped or failed, null while it runs. Phase is what a running run is doing.
public sealed record QuestRunStatus(
    QuestRunState State,
    int Flag,
    int Step,
    string QuestName,
    string Objective,
    string Action,
    string Progress,
    string ProgressSource,
    string? Reason,
    QuestRunPhase Phase = QuestRunPhase.None)
{
    public static QuestRunStatus Idle { get; } = new(
        QuestRunState.Idle, 0, 0, string.Empty, string.Empty, string.Empty, string.Empty, "none", null);
}
