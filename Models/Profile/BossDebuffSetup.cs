namespace MudPlay.Models.Profile;

// One boss's Debuff Watchdog setup, set once per character: the debuffs the user ticked
// or unticked for it, and whether they are kept up while the boss is fought. Every
// debuff in the spell book is listed for every boss, and one this doesn't mention is
// used (BossDebuffOption). Keyed by the boss's Monsters record; the name is kept for a
// set whose record is gone.
public sealed class BossDebuffSetup
{
    public int MonsterNumber { get; set; }
    public string BossName { get; set; } = string.Empty;
    public List<BossDebuffSlot> Debuffs { get; set; } = new();
    public bool KeepUpInFight { get; set; } = true;
}
