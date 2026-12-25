namespace MudPlay.Models.Profile;

// One debuff of a boss's setup: the spell's cast code and whether the cycle uses it.
// Whether it is aimed at the boss or cast at the room is the spell's own (its
// Spells.Targets scope), never stored.
public sealed class BossDebuffSlot
{
    public string Spell { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
}
