namespace MudPlay.Game.Quests.Runner;

// Where a quest run stands, as the journal shows it. What it is doing inside Running is
// its QuestRunPhase.
public enum QuestRunState
{
    Idle,
    // Start pressed: the first fresh flag read and the plan are under way.
    Starting,
    Running,
    // Held with a reason. Resume revalidates and carries on; Stop ends it.
    Paused,
    // The server's flag reached the quest's complete value.
    Completed,
    // Ended by the player, a death, or a character / realm change.
    Stopped,
    // Ended because the run could not go on: no trusted reading, a contradiction, or a
    // step tried as often as it may be.
    Failed,
}
