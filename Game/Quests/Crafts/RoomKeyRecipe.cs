using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Crafts;

// A key the game makes in a room from items put in there in order (GAME_MECHANICS "The
// dragon key — five fangs in order at the Unholy Temple door"): Key comes out of Room
// once each step's item has gone in, in Steps' order. RoomMustBeClear: a step is refused
// while a monster stands in the room.
public sealed record RoomKeyRecipe(int Key, RoomKey Room, IReadOnlyList<RoomKeyRecipeStep> Steps, bool RoomMustBeClear)
{
    // How many of each item the steps use up, by item.
    public IReadOnlyDictionary<int, int> Needs => Steps.GroupBy(s => s.Item).ToDictionary(g => g.Key, g => g.Count());
}
