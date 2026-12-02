namespace MudPlay.Game.Quests.Runner;

// What a run of one quest would do from the flag's fresh value, shown before Start: the
// steps in order, every item a step takes, every purchase (item, shop, price) and each
// step it would pause at with the reason. A run hands over and buys only what this
// disclosed.
public sealed record QuestRunPreview(
    int Flag,
    int Step,
    string QuestName,
    bool CanStart,
    string? CannotStartReason,
    IReadOnlyList<string> NextActions,
    IReadOnlyList<string> HandIns,
    IReadOnlyList<string> Purchases,
    IReadOnlyList<string> Unsupported);
