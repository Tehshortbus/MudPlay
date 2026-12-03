namespace MudPlay.Game.Quests;

// Where a quest sits in the Quest Status tab: one the character can take on now,
// one it can't yet (a level, an item it needs to start), one it never can (it
// started a quest whose path shuts this one), and one it has finished.
public enum QuestShelf
{
    Available,
    NotYet,
    LockedOut,
    Done,
}
