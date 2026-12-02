using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// What a quest run's walk is laid out with on top of what holds now. Teleports are the
// ones the player allowed this run, as (room, landing) pairs; a preview adds each one it
// lists for the player to allow, so the walks after it are still laid out. Items are
// taken as carried, and are a preview's alone: the door key it plans to hunt before the
// walk that needs it. A run's own walks go by the pack as it is.
public sealed record QuestRunWalkTerms(
    IReadOnlyCollection<(RoomKey From, RoomKey To)> Teleports,
    IReadOnlyCollection<int> Items);
