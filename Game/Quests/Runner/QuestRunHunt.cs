using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// How a quest run farms with the client's loop engine. For an item only monsters drop
// (Item, Count copies): the library loop named for it (Loop), else a loop the run lays
// out through the lairs its droppers spawn in (Circuit). For a run of kill steps whose
// monsters roam hundreds of rooms: a loop through their lairs (ThroughLairs), else the
// nearest of those rooms (Circuit), farmed until the flag reaches UntilStage. Monsters are the farm's prey: an item's
// droppers, or the monsters whose deaths count. Label names the run for the engine's
// own log.
public sealed record QuestRunHunt(int Item, int Count, string? Loop, string Label)
{
    public IReadOnlyList<RoomKey>? Circuit { get; init; }
    public int? UntilStage { get; init; }
    public IReadOnlyList<int> Monsters { get; init; } = Array.Empty<int>();
    // The kill farm's Circuit is a lap through the monsters' lairs, not their nearest rooms.
    public bool ThroughLairs { get; init; }

    // The combat engine fights the prey while the farm lasts even where the player keeps
    // it out of fights, as a Friend or a Neutral (the woodelves of the evil 2nd Alignment
    // Quest ship as Friends). Set for a quest run's farms, whose plan names such prey
    // before Start; a task run's hunt leaves the player's relationships as they are.
    public bool FightsPreyKeptOut { get; init; }
}
