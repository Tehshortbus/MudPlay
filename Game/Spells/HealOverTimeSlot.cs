namespace MudPlay.Game.Spells;

// The Healing tab's six heal over time slots. Each has its own line and recast cooldown,
// and its cooldown runs from when that slot's cast is seen to land.
public enum HealOverTimeSlot
{
    MinorSelf,
    MajorSelf,
    MinorSingle,
    MinorAoe,
    MajorSingle,
    MajorAoe,
}
