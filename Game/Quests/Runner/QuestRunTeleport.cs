using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// A teleport a quest run's walk needs and an automatic walk may not use (Settings →
// Teleports). Title is the spot's line on that tab ("Dragon's Teeth Hills (2/487) ⇄
// Stone Tunnel, Hole Up (2/1306)"); Exits are the (room, landing) pairs the player's
// word for it covers, both ways for a two-way spot. For says which of the run's walks
// wants it.
public sealed record QuestRunTeleport(
    string Title, IReadOnlyList<(RoomKey From, RoomKey To)> Exits, string For = "");
