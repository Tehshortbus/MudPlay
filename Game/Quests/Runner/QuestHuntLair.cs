using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// One lair of a key hunt's ground. Slots is the room's (Max N); Droppers is how many of
// the key's droppers it holds when full, on average: each slot is drawn from the lair's
// own monster list, so a one-slot lair that lists eight monsters, one of them a dropper,
// counts 0.125. Steps is how far it lies from the door the key opens (from where the walk
// starts, when that door can't be walked to as things stand).
//
// Placed is true for a room a dropper stands in by itself (the room's own monster, a
// boss) rather than a lair: one comes back only on its own long timer, so a hunt with
// nothing but such rooms doesn't wait about for it. Summon is a room command that brings
// the dropper when it isn't there (`rub altar` for the dark naga).
//
// DropPercent is the best chance of the item among the droppers this room holds: a hunt's
// bounds go by what its ground can drop, not by a dropper that stands somewhere else.
public sealed record QuestHuntLair(RoomKey Room, int Slots, double Droppers, int Steps)
{
    public bool Placed { get; init; }
    public string? Summon { get; init; }
    public int DropPercent { get; init; }
}
