namespace MudPlay.Game.Quests;

// What a reading of a quest flag says.
public enum QuestFlagReadKind
{
    // Nothing current to go on: no answer came, the flag can't be read on this realm
    // as things stand, or the connection or character changed. Never to be taken for 0.
    Unknown,
    // A source grants the flag at Value. A grant of 0 is a value: a flag given at 0
    // is held.
    Granted,
    // The server listed what the character holds and left this flag out (Stock's god
    // dump). The game's own checks read 0, though nothing was read as 0.
    NotGranted,
}
