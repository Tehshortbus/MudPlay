using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Crafts;

// How a key a walk stops for is come by, for the run that gets it (KeyCraftRunner).
// With steps, the game makes it in Room from items put in there in order (GAME_MECHANICS
// "The dragon key — five fangs in order at the Unholy Temple door"): Key comes out once
// each step's item has gone in, in Steps' order, and RoomMustBeClear says a step is
// refused while a monster stands in the room. With none (Dropped), the key itself drops
// from monsters, and Room is the room before its door, which the farm is laid out from.
public sealed record KeyRecipe(int Key, RoomKey Room, IReadOnlyList<KeyRecipeStep> Steps, bool RoomMustBeClear)
{
    public static KeyRecipe Dropped(int key, RoomKey door) => new(key, door, Array.Empty<KeyRecipeStep>(), false);

    public bool IsDropped => Steps.Count == 0;

    // How many of each item the run has to have: what the steps use up, or the key itself.
    public IReadOnlyDictionary<int, int> Needs => IsDropped
        ? new Dictionary<int, int> { [Key] = 1 }
        : Steps.GroupBy(s => s.Item).ToDictionary(g => g.Key, g => g.Count());
}
