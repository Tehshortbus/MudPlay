namespace MudPlay.Game.Combat;

// The charge part of a `spawns` listing, as read at ReadAt (GAME_MECHANICS "Personal
// boss spawns, marks and lootboxes"). A realm without summon charges prints none, and
// is read as Offered false. Each row is present only when the realm uses it, so any
// of the rest may be missing.
public sealed record SummonCharges(
    bool Offered,
    DateTimeOffset ReadAt,
    int? Banked = null,
    int? BankSize = null,
    int? Available = null,
    int? AvailableMax = null,
    bool TimedRow = false,
    TimeSpan? NextTimed = null,
    string NextTimedNote = "");
