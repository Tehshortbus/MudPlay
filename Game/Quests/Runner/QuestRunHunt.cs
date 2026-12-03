using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// How a quest run farms an item only monsters drop, with the client's own engines: the
// library loop named for it (Loop, run by the loop engine), else Auto-Lair over the lairs
// its droppers spawn in (Lairs). Count is the copies wanted; Label names the run for the
// engine's own log.
public sealed record QuestRunHunt(int Item, int Count, string? Loop, IReadOnlyList<RoomKey> Lairs, string Label);
