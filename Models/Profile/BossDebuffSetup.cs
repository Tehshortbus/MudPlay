namespace MudPlay.Models.Profile;

// One boss's Debuff Watchdog setup, set once per character: the debuffs the cycle puts
// on it from the next room, in the order they were added (the cycle casts the
// longest-lasting first, whatever the order), and whether they are kept up while the
// boss is fought. Keyed by the boss's Monsters record; the name is kept for a set
// whose record is gone.
public sealed class BossDebuffSetup
{
    public int MonsterNumber { get; set; }
    public string BossName { get; set; } = string.Empty;
    public List<BossDebuffSlot> Debuffs { get; set; } = new();
    public bool KeepUpInFight { get; set; } = true;
}
