namespace MudPlay.Game.Quests.Runner;

// The step a fresh flag value leaves next, or why there is none to run: Step is null
// exactly when Problem says why. Blocked is then the step the plan can't run, when there
// is one, so a preview can go on from the value it would set.
public readonly record struct QuestRunNext(QuestRunStep? Step, string? Problem, QuestRunStep? Blocked = null);
