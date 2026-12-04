namespace MudPlay.Game.Quests.Runner;

// One way between two rooms when none is open as things stand: the items its gates want
// (QuestRunGates.Of), and the gate items it goes round, which a walk along it keeps
// shut so that it takes this way and no shorter one.
public sealed record QuestRunWay(IReadOnlyList<int> Items, IReadOnlyList<int> GoesRound);
