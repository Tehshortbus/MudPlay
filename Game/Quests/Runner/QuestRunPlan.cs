namespace MudPlay.Game.Quests.Runner;

// Everything a quest run follows for one quest (one tier of a multi-part flag), built
// by QuestRunPlanner from the active set's quest graph.
//
// Steps are the quest's flag-advancing steps up to CompleteValue, in the order the
// flag climbs; FirstValue is the value this tier's steps start above (a later tier of a
// ladder opens once the one before it has handed in). QuestGives are the lines of the
// quest's own script that hand over an item while it is open, by item — an NPC's or a
// room's command, or a monster's death (QuestItemSourceKind.Kill): the trusted sources
// for an item a later step takes, or that opens the way to one (QuestStepGraph.WayGives).
// Unsupported, when set, is why no run of this quest can be made at all.
public sealed record QuestRunPlan(
    int Flag,
    int Step,
    string QuestName,
    int CompleteValue,
    int FirstValue,
    IReadOnlyList<QuestRunStep> Steps,
    IReadOnlyDictionary<int, IReadOnlyList<QuestItemSource>> QuestGives,
    string? Unsupported = null)
{
    // How long the quest's guide says to wait ahead of a step, by the value it sets,
    // counted from the flag reaching the value before it (QuestRunPorts.GuideWaits).
    public IReadOnlyDictionary<int, TimeSpan> Waits { get; init; } = new Dictionary<int, TimeSpan>();
}
