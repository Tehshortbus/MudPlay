using MudPlay.Game.Map;
using MudPlay.Game.Quests.Crafts;

namespace MudPlay.Services;

// The card that gets the key a walk stops for (AppServices.PlanKeyCraft): the recipe, the
// walk to the room it is made in (or to the room before its door, for a key that only
// drops), and what the pack is short of, by item. RoomLabel names that room for the card
// ("Dragon Statue Room (3/606)"). Droppers names what drops a dropped key, with its
// chance, best first. OnFoot: the run's walks take no teleport, as the card's walk to the
// door took none.
public sealed record KeyCraftCard(KeyRecipe Recipe, IReadOnlyList<RoomKey> Path, IReadOnlyDictionary<int, int> Short, string RoomLabel,
    IReadOnlyList<KeyDropper> Droppers, bool OnFoot)
{
    public int StepCount => Math.Max(0, Path.Count - 1);
}

public sealed record KeyDropper(string Name, int Percent);
