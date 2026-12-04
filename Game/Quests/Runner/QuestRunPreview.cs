namespace MudPlay.Game.Quests.Runner;

// What a run of one quest would do from the flag's fresh value, shown before Start: the
// steps in order, every item a step takes, and each step it would pause at with the
// reason. A run hands over only what this disclosed. Stage is the flag value the preview
// was laid out from, so it can be laid out again as a way is picked without another read
// (QuestRunner.PreviewAt); null when there was no reading.
public sealed record QuestRunPreview(
    int Flag,
    int Step,
    string QuestName,
    bool CanStart,
    string? CannotStartReason,
    IReadOnlyList<string> NextActions,
    IReadOnlyList<string> HandIns,
    IReadOnlyList<string> Unsupported)
{
    // The steps that can be done in ways that hand over different things, each the
    // player's to pick before Start (QuestRunChoice); one left unpicked is listed under
    // Unsupported, and the run pauses there.
    public IReadOnlyList<QuestRunChoice> Choices { get; init; } = Array.Empty<QuestRunChoice>();
    public int? Stage { get; init; }

    // The monsters the run would attack that are an evil act to attack (good or lawful
    // good): Start asks the player to agree first, and with that the run switches evil
    // warnings off when the game refuses the attack for them, and back on when it ends.
    public IReadOnlyList<string> EvilActs { get; init; } = Array.Empty<string>();

    // The boss rooms marked "stop before entering" that the run's own walks end in, each
    // as "<boss> (<room>)". The mark is the player's rule, so Start asks whether this run
    // walks into them: agreed, it does; otherwise the walker ends each such walk a room
    // short, and the run pauses there for the player to go in.
    public IReadOnlyList<string> BossRooms { get; init; } = Array.Empty<string>();

    // The monsters the run would fight that Game Data keeps a Friend or a Neutral (a
    // farm's prey, a kill step's). Start warns and asks: allowed, the run fights them;
    // denied, it pauses before the farm or kill that would.
    public IReadOnlyList<string> KeptOutPrey { get; init; } = Array.Empty<string>();
}
