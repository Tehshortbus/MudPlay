namespace MudPlay.Game.Spells;

// A debuff as the Debuff Watchdog casts it: the cast code, the spell's name, whether it
// is cast at the room (an area scope) rather than at the boss, how long it lasts at this
// character's level, and its success line (empty when the set has none).
public readonly record struct BossDebuffSpell(
    string Code,
    string Name,
    bool AtRoom,
    TimeSpan Lasts,
    string CasterMessage);
