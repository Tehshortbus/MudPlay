using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// One lair of a key hunt's ground. Slots is the room's (Max N); Droppers is how many of
// the key's droppers it holds when full, on average: each slot is drawn from the lair's
// own monster list, so a one-slot lair that lists eight monsters, one of them a dropper,
// counts 0.125. Steps is how far it lies from the door the key opens (from where the walk
// starts, when that door can't be walked to as things stand).
public sealed record QuestHuntLair(RoomKey Room, int Slots, double Droppers, int Steps);
