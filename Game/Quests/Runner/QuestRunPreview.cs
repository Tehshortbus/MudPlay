namespace MudPlay.Game.Quests.Runner;

// What a run of one quest would do from the flag's fresh value, shown before Start: the
// steps in order, every item a step takes, every purchase (item, shop, price) and each
// step it would pause at with the reason. A run hands over and buys only what this
// disclosed.
//
// Teleports are the ones its walks need that an automatic walk may not use (Settings →
// Teleports), each with the walk that wants it: the player's to allow for this run before
// Start, or leave, in which case that walk is listed under Unsupported. Stage is the flag
// value the preview was laid out from, so it can be laid out again as a teleport is
// ticked without another read (QuestRunner.PreviewAt); null when there was no reading.
public sealed record QuestRunPreview(
    int Flag,
    int Step,
    string QuestName,
    bool CanStart,
    string? CannotStartReason,
    IReadOnlyList<string> NextActions,
    IReadOnlyList<string> HandIns,
    IReadOnlyList<string> Purchases,
    IReadOnlyList<string> Unsupported)
{
    public IReadOnlyList<QuestRunTeleport> Teleports { get; init; } = Array.Empty<QuestRunTeleport>();

    // The steps that can be done in ways that hand over different things, each the
    // player's to pick before Start (QuestRunChoice); one left unpicked is listed under
    // Unsupported, and the run pauses there.
    public IReadOnlyList<QuestRunChoice> Choices { get; init; } = Array.Empty<QuestRunChoice>();
    public int? Stage { get; init; }

    // The monsters the run would attack that are an evil act to attack (good or lawful
    // good): Start asks the player to agree first, and with that the run switches evil
    // warnings off when the game refuses the attack for them, and back on when it ends.
    public IReadOnlyList<string> EvilActs { get; init; } = Array.Empty<string>();
}
