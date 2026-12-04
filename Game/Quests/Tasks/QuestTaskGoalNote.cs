namespace MudPlay.Game.Quests.Tasks;

// One goal of a task as its note in the game data writes it: the label the server's
// `quest` reply counts it under ("giant rats killed"), how many (1 for a goal with no
// count), and what to do.
public sealed record QuestTaskGoalNote(string Label, int Count, string How);
