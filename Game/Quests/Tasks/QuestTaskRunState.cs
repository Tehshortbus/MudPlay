namespace MudPlay.Game.Quests.Tasks;

// Where a task run stands (QuestTaskRunner).
public enum QuestTaskRunState
{
    Idle,
    Running,
    // Held with a reason. Resume reads the ledger again and carries on; Stop ends it.
    Paused,
    // The task was turned in.
    Done,
    // Ended by the player, or by a character or game-data change.
    Stopped,
    // Couldn't run: the slot is spent, another task is under way, the data gives no room.
    Failed,
}
