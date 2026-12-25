namespace MudPlay.Models.Profile;

// What the Combat Round Meter shows and keeps, set from the window itself and kept
// apart from the terminal's round table (Settings → Combat → Display): which kinds of
// row, and whether same-named monsters share a row or get one each. Char-tier.
public sealed class RoundTotalsWindowSettings
{
    // The key under CharacterProfile.Settings.
    public const string SectionKey = "RoundTotalsWindow";

    public bool ShowSelf { get; set; } = true;
    public bool ShowParty { get; set; } = true;
    public bool ShowPlayers { get; set; } = true;
    public bool ShowMonsters { get; set; } = true;

    // False stacks same-named monsters on one row ("muckworm x3"); true gives each
    // its own ("muckworm #1", "#2"…).
    public bool EachMonster { get; set; }

    // Count a monster's damage taken, and its dealer's damage dealt, only up to the
    // HP it had left. The window's own choice: the terminal table and Session Stats
    // follow Settings → Combat "Cap at monster HP".
    public bool CapAtMonsterHp { get; set; }

    // The bars show damage taken instead of damage dealt.
    public bool ShowTaken { get; set; }

    // Keep only fights against a boss on the Player Workshop boss list in the history;
    // the fight in progress shows either way.
    public bool BossEncountersOnly { get; set; }

    // The Total and Monsters lines under the bars.
    public bool ShowTotals { get; set; } = true;
}
