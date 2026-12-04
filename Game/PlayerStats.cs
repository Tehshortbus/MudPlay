using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Services;

namespace MudPlay.Game;

// Snapshot of the in-game stat screen. Updated by StatParser; consumed by
// feature engines that need data the live statline prompt doesn't carry —
// most prominently RemoteCommandManager.LivesProvider (drives the @suicide
// hard-block) and the Character Workshop.
//
// Distinct from PlayerState: PlayerState tracks the LIVE values that flow
// through every prompt (HP / MA / status); PlayerStats is the periodic
// snapshot the user gets by typing stat. HP / Mana overlap between the two
// but with different freshness — PromptParser updates per-prompt, StatParser
// updates per-stat-screen.
//
// Single-writer invariant: every field is tagged with StatParser as the
// owner. Consumers subscribe to PropertyChanged or read directly; never write.
public sealed partial class PlayerStats : ObservableObject
{
    // ----- Identity ------------------------------------------------------
    [ObservableProperty] [field: Owner(typeof(StatParser))] private string _name = string.Empty;
    [ObservableProperty] [field: Owner(typeof(StatParser))] private string _race = string.Empty;
    [ObservableProperty] [field: Owner(typeof(StatParser))] private string _class = string.Empty;

    // ----- Progression ---------------------------------------------------
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _level;
    // Total experience — long, not int: Paradigm characters pass int32 (2.1B)
    // and reach hundreds of billions, so an int silently overflowed / rejected
    // the parse and the total drifted off gain-line accrual.
    [ObservableProperty] [field: Owner(typeof(StatParser))] private long _exp;
    // Lives remaining — half of the Lives/CP: N/M field.
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _lives;
    // Character points available to spend — the other half of Lives/CP: N/M.
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _cp;
    // The level whose training CP is already counted in Cp: the level on the `stat`
    // screen that read Cp, or the level a train's CP-gain line was added at. A `train`
    // moves Level on its success line, but its CP reaches Cp only on its own line
    // (Paradigm) or on the next `stat` (Stock), so the two can stand a level apart.
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _cpThroughLevel;

    // Exp still needed to hit the next level — the first N in the exp
    // command's output line ("Exp needed for next level: N (M) [P%]").
    // Shrinks as XP comes in; clamped to 0 server-side when the character
    // already has enough exp to level (won't go negative even if they've
    // accumulated way past the threshold).
    [ObservableProperty] [field: Owner(typeof(StatParser))] private long _expToNext;
    // The next level's total exp — the parenthesized (M) in the exp line, the
    // cumulative threshold (Exp + ExpToNext), not the span of the current level.
    // Constant for the current level.
    [ObservableProperty] [field: Owner(typeof(StatParser))] private long _levelExpSpan;
    // Progress through the current level as a percent (0–100) — the [P%] on
    // the exp line. Computed server-side as
    // (LevelExpSpan - ExpToNext) / LevelExpSpan × 100.
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _levelPercent;

    // ----- Vitals (snapshot, not live) -----------------------------------
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _hits;
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _maxHits;
    // Mana — present for caster classes. Mutually exclusive with Kai; both
    // stay 0 for Warriors.
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _mana;
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _maxMana;
    // Kai — present for Mystic / Monk-family classes. Mutually exclusive with Mana.
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _kai;
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _maxKai;
    // The stat screen's Armour Class: AC/DR pair. MaxArmourClass is the legacy
    // property name for the right-hand damage-resistance value.
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _armourClass;
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _maxArmourClass;

    // ----- Primary stats -------------------------------------------------
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _strength;
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _intellect;
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _willpower;
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _agility;
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _health;
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _charm;

    // Which of the six the last `stat` screen marked as modified (bright red, and on
    // Stock a leading `*`): the value shown is not the trained one. Only meaningful
    // while ModifiedMarksRead is true.
    [ObservableProperty] [field: Owner(typeof(StatParser))] private StatSet _modifiedStats;
    // The last `stat` screen was read whole and every one of the six carried a
    // readable mark. False while a screen is still printing, for a screen with no
    // colour to read, and from a saved snapshot that predates the marks being kept.
    [ObservableProperty] [field: Owner(typeof(StatParser))] private bool _modifiedMarksRead;
    // The active effects that same screen listed under the stats.
    [ObservableProperty] [field: Owner(typeof(StatParser))]
    private IReadOnlyList<StatusEffectLine> _activeEffects = Array.Empty<StatusEffectLine>();

    // ----- Secondary skills ---------------------------------------------
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _perception;
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _stealth;
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _thievery;
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _traps;
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _picklocks;
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _tracking;
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _martialArts;
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _magicRes;
    // Spellcasting — present only on caster classes; 0 for warriors / thieves.
    [ObservableProperty] [field: Owner(typeof(StatParser))] private int _spellcasting;
}
