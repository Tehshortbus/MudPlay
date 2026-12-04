namespace MudPlay.Game.Quests.Runner;

// What a running quest run is doing right now.
public enum QuestRunPhase
{
    None,
    // Reading the flag fresh and choosing the next step.
    Planning,
    // Walking to, and getting, an item the next step needs.
    Gathering,
    // Walking to the step's room.
    Traveling,
    // Setting the step off: the command sent, or the fight under way.
    Acting,
    // Reading the flag after the step to see whether it moved.
    Confirming,
    // Holding off the next step for as long as the quest's guide says to wait.
    Waiting,
}
