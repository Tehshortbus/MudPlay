namespace MudPlay.Game.Quests.Crafts;

// Where a key-making run stands (KeyCraftRunner).
public enum KeyCraftState
{
    Idle,
    Running,
    // The key was made and the walk on is under way.
    Done,
    // Ended by the player, a death, a dropped connection, or a character change.
    Stopped,
    // Couldn't go on: no lairs to farm, a step the room refused, no key at the end.
    Failed,
}
