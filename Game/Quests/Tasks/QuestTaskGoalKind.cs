namespace MudPlay.Game.Quests.Tasks;

// How a task's goal is done, as its note's directions say (QuestTaskGoalPlanner).
public enum QuestTaskGoalKind
{
    // Kill some of the named monsters, anywhere or in an area's rooms.
    Kill,
    // Go to a room, call the boss if it isn't there, and defeat it.
    Boss,
    // Type a command in some rooms (search crates, scrape fungus), each counting once.
    Interact,
    // Nothing a run can do from the directions (buy a ladder, pick apples): the player's.
    Unsupported,
}
