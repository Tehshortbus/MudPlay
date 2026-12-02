using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// One step of a quest run, resolved from the drafted QuestStep records (never from the
// journal's checklist text).
//
// SetsValue is the flag value the step's script leaves (QuestStep.Order): a fresh flag
// read at or above it means the step is done. Text says the step in plain words for the
// preview and the state line ("kill fire giant king (12/345)"). Rooms are where it can
// be set off, any one of them: the room of a room command, the rooms the NPC of an ask
// stands in, the rooms a kill target is placed in. Monsters are the NPC of an ask or the
// kill targets. NeedsItems are the items the step checks for or takes, TakesItems the
// ones it takes (a hand-in, never repeated on an unanswered reply), GivesItems what it
// hands over. Unsupported says why a step of that kind can't be run.
//
// NeedsOneOf is set when several lines set off by the same command land on this value
// and differ only in what they check for or take (the game runs the first whose checks
// pass): holding all of any one set is enough, NeedsItems is the smallest set (what a
// run gathers when none is held), and TakesItems is every item any of them may take.
public sealed record QuestRunStep(
    int SetsValue,
    QuestRunStepKind Kind,
    string Text,
    string? Command,
    IReadOnlyList<RoomKey> Rooms,
    IReadOnlyList<int> Monsters,
    IReadOnlyList<int> NeedsItems,
    IReadOnlyList<int> TakesItems,
    IReadOnlyList<int> GivesItems,
    string? Unsupported = null,
    IReadOnlyList<IReadOnlyList<int>>? NeedsOneOf = null);
