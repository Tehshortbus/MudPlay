using MudPlay.Game;
using MudPlay.Game.Combat;
using MudPlay.Game.Spells;
using MudPlay.Services;

namespace MudPlay.ViewModels;

// What the Party & Healing window works with beyond the party itself: the casting
// director its clicks queue on, the combat profiles its Healing tab edits, our own
// vitals for the self row's lines, and the log, Simulate switch, look and round tick.
// Any may be missing (a test, or before a character loads); the window then shows
// the frames without that part.
public sealed record PartyHealingServices(
    CastingDirector? Cast,
    CombatProfileManager? Profiles,
    PlayerState? Player,
    SpellbookState? Spellbook,
    LogService? Log,
    LogDiagnosticState? Diagnostics,
    SettingsService? Settings,
    TickEngine? Tick,
    Func<TimeSpan, Action, IDisposable> Arm,
    Func<(int Max, bool FromDefaultSet)>? PreviewHp = null,
    Func<(int Max, bool FromDefaultSet)>? PreviewMa = null);
