using MudPlay.Game.Combat;

namespace MudPlay.Models.Profile;

// One combatant's share of an encounter. Kind is null for the Unknown row. Each tally
// is kept as counted with "Cap at monster HP" off and on, so the meter's cap choice
// applies to past fights too. Rounds counts the rounds the combatant was in the room.
public sealed class CombatEncounterRow
{
    public string Name { get; set; } = string.Empty;
    public CombatantKind? Kind { get; set; }
    public bool Boss { get; set; }
    // The most of this name in the room at once.
    public int Count { get; set; } = 1;
    public int Rounds { get; set; }
    public int Dealt { get; set; }
    public int Taken { get; set; }
    public int DealtCapped { get; set; }
    public int TakenCapped { get; set; }
    public List<AttackStats> Attacks { get; set; } = new();
}
