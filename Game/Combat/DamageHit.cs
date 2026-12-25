namespace MudPlay.Game.Combat;

// One damage line a round credited to its dealer: who (the round's row name), what
// they did (DamageAttackLabel), and the damage the line printed.
public readonly record struct DamageHit(string Dealer, string Attack, int Amount);
