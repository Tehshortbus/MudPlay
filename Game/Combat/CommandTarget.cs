namespace MudPlay.Game.Combat;

// The word a command names a monster by. Some realms' bosses carry a comma in
// their name ("Hraldir, the First Stormking"); the game is given the part before
// the comma, the start of the name, rather than a target with a comma in it
// (GAME_MECHANICS "Monster names with a comma").
public static class CommandTarget
{
    public static string Of(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        int comma = name.IndexOf(',');
        return (comma > 0 ? name[..comma] : name).Trim();
    }
}
