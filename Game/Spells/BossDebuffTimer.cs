namespace MudPlay.Game.Spells;

// One debuff the Debuff Watchdog knows of on a boss: up until Until (null when it isn't),
// and whether the last cast of it showed no success line.
public readonly record struct BossDebuffTimer(string Spell, DateTimeOffset? Until, bool LastCastFailed);
