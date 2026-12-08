namespace MudPlay.Game.Quests.Crafts;

// One step of a RoomKeyRecipe: the item the room's script takes, and what is typed for it.
public sealed record RoomKeyRecipeStep(int Item, string Command);
