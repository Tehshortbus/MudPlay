namespace MudPlay.Game.Quests;

// What a reading of a quest flag says.
public enum QuestFlagReadKind
{
    // Nothing current to go on: no answer came, the ability package isn't the
    // client's to read (Off or Shadow), the connection or session is gone. Never
    // to be taken for 0.
    Unknown,
    // A source grants the flag at Value. A grant of 0 is a value: a flag given at 0
    // is held.
    Granted,
    // The server's current data has no granted value for the flag: it lists what
    // the character carries and leaves this one out, or only an item or a spell
    // carries it. The game's own checks read 0, though nothing was read as 0.
    NotGranted,
}
