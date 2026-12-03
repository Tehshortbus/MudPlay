using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.Game.Quests.Runner;

// An item a quest run hunts off the monsters that drop it. First made for a door key a
// run's walk needs and can't come by on its own: nothing certain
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
    // How many copies the hunt is out for: one for a door's key, as many as a hand-in
    // takes for an item a step needs.
    public int Count { get; init; } = 1;

    // True for an item a step needs (QuestKeyHuntPlanner.PlanItem) rather than a door's
    // key: Door is then where the hunt was planned from.
    public bool ForItem { get; init; }

    // With no ground a walk can reach as things stand (Lairs empty): the rooms the item's
    // droppers stand or lair in all the same, surest first, for the run to find a way to
    // (a teleport to allow, a gate to open) before it plans the hunt again from there.
    public IReadOnlyList<RoomKey> Beyond { get; init; } = Array.Empty<RoomKey>();

    // The monsters among Droppers that drop nothing of the hunt's themselves: their death
    // brings a dropper that stands nowhere until then (the Mayor of Arlysia and the
    // arachnigoth), so the hunt fights them where they stand, then what comes.
    public IReadOnlyCollection<int> Bringers { get; init; } = Array.Empty<int>();

    // The droppers a round of every lair meets when all are full, on average.
    public double DroppersARound => Lairs.Sum(l => l.Droppers);

    public int BestDropPercent => Droppers.Count == 0 ? 0 : Droppers.Max(d => d.DropPercent);

    // The best chance among the droppers the ground itself holds: the darkwood ring falls
    // from the high druid at 25%, but he stands past the arch the ring opens, and the
    // dark druids of the grove drop it at 5%.
    public int GroundDropPercent => Lairs.Where(l => l.DropPercent > 0).Select(l => l.DropPercent).DefaultIfEmpty(BestDropPercent).Max();
}
