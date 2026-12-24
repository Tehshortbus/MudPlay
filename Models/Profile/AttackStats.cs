namespace MudPlay.Models.Profile;

// One attack a combatant used in an encounter (DamageAttackLabel's words for it), and
// the damage its lines printed.
public sealed class AttackStats
{
    public string Attack { get; set; } = string.Empty;
    public int Hits { get; set; }
    public int Min { get; set; }
    public int Max { get; set; }
    public long Total { get; set; }

    public void Add(int amount)
    {
        Min = Hits == 0 ? amount : Math.Min(Min, amount);
        Max = Math.Max(Max, amount);
        Total += amount;
        Hits++;
    }
}
