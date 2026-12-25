namespace MudPlay.Game.Spells;

// A debuff as the Debuff Watchdog casts it: the cast code, the spell's name, whether it
// is cast at the room (an area scope) rather than at the boss, how long it lasts at this
// character's level, its success line (empty when the set has none), and the level it
// is learned at (the Spells table's ReqLevel).
public readonly record struct BossDebuffSpell(
    string Code,
    string Name,
    bool AtRoom,
    TimeSpan Lasts,
    string CasterMessage,
    int ReqLevel = 0)
{
    // Why the spell can't land on a monster of this spell immunity (ability 139), or
    // null when it can. A single-target spell learned below the immunity has no effect;
    // a room spell lands whatever it is (GAME_MECHANICS "Why an attack spell fails to
    // damage — three independent mechanics").
    public string? WhyItCantLand(int spellImmunity) =>
        AtRoom || spellImmunity <= 0 || ReqLevel >= spellImmunity
            ? null
            : $"spell-immune below level {spellImmunity}; this spell is learned at level {ReqLevel}";
}
