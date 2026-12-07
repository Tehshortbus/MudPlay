namespace MudPlay.Game;

// The exp a kill pays on a Paradigm realm ticked Experimental (GAME_MECHANICS
// "Personal boss spawns, marks and lootboxes"): the realm's +10% on every kill, and a
// boss pays 45% of its normal exp before that, about half. A boss here is the
// client's own (BossCatalog.IsBoss) with a regen time.
public static class ExperimentExp
{
    // The engine's rounding isn't known. Rounding up keeps the worth from falling
    // under what a kill really paid, so a "could this kill have paid that" check never
    // rules a real one out. Whole-number maths: a double's 1.1 rounds 100 up to 111.
    public static long Kill(long exp, bool boss) => exp <= 0
        ? exp
        : boss ? (exp * 495 + 999) / 1000 : (exp * 110 + 99) / 100;
}
