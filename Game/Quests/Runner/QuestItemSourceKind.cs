namespace MudPlay.Game.Quests.Runner;

// How the quest's own script hands over an item a step needs.
public enum QuestItemSourceKind
{
    // A line of the quest's own script that hands the item over while the flag stands
    // where it does (QuestStep.Gathers with a command and a room).
    QuestGive,
    // A monster whose death runs a line of the quest's own script that hands the item over
    // (QuestStep.Gathers with no command, its kill told by QuestDeathSpells.KilledAt): Markus's
    // head and box in Anomaly's Evil 1st Alignment Quest. Its terms are QuestItemSource.Kill.
    Kill,
}
