namespace MudPlay.Game.Quests.Runner;

// A step of a quest that the game lets a character do in more than one way with
// different results: Blood Champ's chalice goes to the bishop for white satin gloves or,
// for an evil character, to the greasy thief for a black potion. Which way is the
// player's to say, once, before the run starts: a run never picks a reward. Value is the
// flag value the step sets (how a pick is kept), Options the ways, each with what it is
// and what it hands over, and Picked the key of the one chosen, null while none is.
public sealed record QuestRunChoice(int Value, IReadOnlyList<QuestRunChoiceOption> Options, string? Picked);
