using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// How a quest run farms with the client's own engines. For an item only monsters drop
// (Item, Count copies): the library loop named for it (Loop, run by the loop engine),
// else Auto-Lair over the lairs its droppers spawn in (Lairs). For a run of kill steps
// whose monsters roam hundreds of rooms: a loop the run lays out through the nearest of
// those rooms (Circuit), farmed until the flag reaches UntilStage, Monsters being the
// ones whose deaths count. Label names the run for the engine's own log.
public sealed record QuestRunHunt(int Item, int Count, string? Loop, IReadOnlyList<RoomKey> Lairs, string Label)
{
    public IReadOnlyList<RoomKey>? Circuit { get; init; }
    public int? UntilStage { get; init; }
    public IReadOnlyList<int> Monsters { get; init; } = Array.Empty<int>();
}
