namespace MudPlay.Game.Quests.Crafts;

// One step of a KeyRecipe: the item the room's script takes, and what is typed for it.
public sealed record KeyRecipeStep(int Item, string Command);
