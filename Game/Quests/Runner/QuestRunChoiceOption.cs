namespace MudPlay.Game.Quests.Runner;

// One way to do a step that is the player's choice. Key names it for the pick
// (QuestRunStep.ChoiceKey); Label says it in plain words.
public sealed record QuestRunChoiceOption(string Key, string Label);
