namespace MudPlay.Game.Quests.Runner;

// The step a fresh flag value leaves next, or why there is none to run: Step is null
// exactly when Problem says why.
public readonly record struct QuestRunNext(QuestRunStep? Step, string? Problem);
