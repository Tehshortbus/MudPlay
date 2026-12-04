using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Tasks;

// What a run does for one goal of a task. Monsters are the ones whose deaths count (a
// kill) or the boss; Rooms where it is done (a boss's room, the rooms a command counts
// in, an area's rooms, or empty for "anywhere": the monsters' own rooms); Call the words
// that bring a boss that isn't there; Command the words a goal types in each room; Carry
// the items, any one of them, a gather needs in the pack (the ladder an apple climb asks for).
public sealed record QuestTaskGoalPlan(
    QuestTaskGoalNote Goal,
    QuestTaskGoalKind Kind,
    IReadOnlyList<int> Monsters,
    IReadOnlyList<RoomKey> Rooms,
    string? Call,
    string? Command)
{
    public IReadOnlyList<int> Carry { get; init; } = Array.Empty<int>();
}
