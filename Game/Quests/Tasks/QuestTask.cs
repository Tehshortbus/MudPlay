using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Tasks;

// One daily or weekly task as its giver's note in the game data describes it. Number is
// its place in the giver's list, the number `accept` takes; TurnIn is the giver's room
// the note sends you back to.
public sealed record QuestTask(
    string Name,
    QuestTaskKind Kind,
    string Giver,
    int LevelFrom,
    int LevelTo,
    int Number,
    IReadOnlyList<QuestTaskGoalNote> Goals,
    RoomKey? TurnIn,
    string Reward);
