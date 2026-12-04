namespace MudPlay.Game.Quests.Runner;

// What hits a monster that asks for a weapon made for it (QuestKillWeapons): the names
// of those weapons, and the monster's spell immunity, 0 when it names none. Which spells
// get past it differs by realm (GAME_MECHANICS "Attack announce lines and round
// commits"), so the text names the immunity and leaves the spell to the player.
public sealed record QuestKillWeaponNeed(IReadOnlyList<string> Weapons, int SpellImmunity)
{
    public bool MetBy(string? wielded) =>
        wielded is { Length: > 0 } && Weapons.Contains(wielded.Trim(), StringComparer.OrdinalIgnoreCase);

    // "red iron axe, red iron hammer or red iron dagger (or an attack spell that gets past its spell immunity of 15)"
    public string Text()
    {
        string weapons = Weapons.Count switch
        {
            0 => "a weapon made to hit it (the game data lists none)",
            1 => Weapons[0],
            _ => string.Join(", ", Weapons.Take(Weapons.Count - 1)) + " or " + Weapons[^1],
        };
        return SpellImmunity > 0
            ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{weapons} (or an attack spell that gets past its spell immunity of {SpellImmunity})")
            : weapons;
    }
}
