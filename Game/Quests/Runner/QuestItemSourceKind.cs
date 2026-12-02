namespace MudPlay.Game.Quests.Runner;

// How a quest run may come by an item a step needs.
public enum QuestItemSourceKind
{
    // A line of the quest's own script that hands the item over while the flag stands
    // where it does (QuestStep.Gathers with a command and a room).
    QuestGive,
    // A shop that stocks it.
    Buy,
}
