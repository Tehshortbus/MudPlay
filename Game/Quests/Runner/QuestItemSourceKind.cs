namespace MudPlay.Game.Quests.Runner;

// How a quest run may come by an item a step needs.
public enum QuestItemSourceKind
{
    // A line of the quest's own script that hands the item over while the flag stands
    // where it does (QuestStep.Gathers with a command and a room).
    QuestGive,
    // A shop that stocks it.
    Buy,
    // A monster whose death runs a line of the quest's own script that hands the item over
    // (QuestStep.Gathers with no command, its kill told by QuestKillTargets): Markus's
    // head and box in Anomaly's Evil 1st Alignment Quest. Its terms are QuestItemSource.Kill.
    Kill,
}
