namespace MudPlay.Game.Quests.Runner;

// The quest a run was asked for, as the journal knows it: the crawl's entry for the
// character's class, the name it is shown under, and the flag value it reads complete
// at (the Quest editor's override when one is set, else the crawl's).
public sealed record QuestRunTarget(CrawledQuest Quest, string Name, int? CompleteValue);
