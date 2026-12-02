using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.Game.Quests.Runner;

// A door key a quest run's walk needs and can't come by on its own: nothing certain
// supplies it (no shop, no hand-over, no guaranteed summon), only monsters drop it, at
// a chance (QuestKeyHuntPlanner). Droppers are those monsters with their chance;
// Spawns are their spawn rooms reachable from where the walk starts without crossing
// that door (the key isn't held, so the movement filter keeps it shut), nearest first
// with the steps there. Spawns is empty when none is: the hunt has nowhere to go.
public sealed record QuestKeyHunt(
    int KeyItemId,
    IReadOnlyList<MonsterDropIndex.MonsterDrop> Droppers,
    IReadOnlyList<(MonsterDropSpawn Spawn, int Steps)> Spawns);
