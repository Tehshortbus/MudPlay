using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Tasks;

// A task giver: its name, the room its tasks are turned in at, the level band its tasks
// are for, its five dailies in the order it lists them and its weekly (null when the
// data has none).
public sealed record QuestTaskGiver(
    string Name,
    RoomKey? Room,
    int LevelFrom,
    int LevelTo,
    IReadOnlyList<QuestTask> Dailies,
    QuestTask? Weekly)
{
    public bool IsFor(int level) => level >= LevelFrom && level <= LevelTo;
}
