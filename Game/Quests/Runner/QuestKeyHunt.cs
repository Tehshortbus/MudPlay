using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.Game.Quests.Runner;

// A door key a quest run's walk needs and can't come by on its own: nothing certain
// supplies it (no shop, no hand-over, no guaranteed summon), only monsters drop it, at
// a chance (QuestKeyHuntPlanner). Droppers are those monsters with their chance. Door
// is the room the walk first needs the key in. Lairs is the ground the run patrols:
// the droppers' lairs nearest that door that can be walked to without the key, nearest
// first. Empty when none can: the hunt has nowhere to go.
public sealed record QuestKeyHunt(
    int KeyItemId,
    IReadOnlyList<MonsterDropIndex.MonsterDrop> Droppers,
    RoomKey Door,
    IReadOnlyList<QuestHuntLair> Lairs)
{
    // The droppers a round of every lair meets when all are full, on average.
    public double DroppersARound => Lairs.Sum(l => l.Droppers);

    public int BestDropPercent => Droppers.Count == 0 ? 0 : Droppers.Max(d => d.DropPercent);
}
