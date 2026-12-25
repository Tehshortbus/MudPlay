namespace MudPlay.Models.Profile;

// One fight the Combat Round Meter recorded: from its first round until the room was
// clear of hostiles. Kept on the character's profile, newest first (CharacterProfile
// .CombatEncounters), so the meter's history outlives a restart.
public sealed class CombatEncounter
{
    // The boss fought, else the monster that took the most damage.
    public string Target { get; set; } = string.Empty;
    public bool Boss { get; set; }
    public DateTimeOffset StartedUtc { get; set; }
    public DateTimeOffset EndedUtc { get; set; }
    public int Rounds { get; set; }

    // Same-named monsters share a row here; EachMonster splits them per monster.
    public List<CombatEncounterRow> Rows { get; set; } = new();
    public List<CombatEncounterRow> EachMonster { get; set; } = new();

    // The lines behind the Unknown row, the first UnknownLineLimit of them, and how
    // many more there were.
    public List<string> UnknownLines { get; set; } = new();
    public int UnknownLinesDropped { get; set; }
}
