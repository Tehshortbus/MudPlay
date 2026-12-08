using MudPlay.Game.Map;
using MudPlay.Game.Quests.Crafts;

namespace MudPlay.Services;

// The card that makes the key a walk stops for (AppServices.PlanKeyCraft): the recipe,
// the walk to the room it is made in, and what the pack is short of, by item. RoomLabel
// names that room for the card ("Dragon Statue Room (3/606)").
public sealed record KeyCraftCard(RoomKeyRecipe Recipe, IReadOnlyList<RoomKey> Path, IReadOnlyDictionary<int, int> Short, string RoomLabel)
{
    public int StepCount => Math.Max(0, Path.Count - 1);
}
