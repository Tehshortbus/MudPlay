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
// A step with Choices set is not run itself: one of its choices is (QuestRunPlanner.Next
// narrows them to the ones open at the flag's value).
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
    IReadOnlyList<IReadOnlyList<int>>? NeedsOneOf = null)
{
    // The flag values the step's line runs at: what its own checks of the flag ask
    // (`failability`, `checkability`, `testability`), less the values at which a line
    // above it in its textblock runs instead. Null: any value below the one it sets.
    public IReadOnlySet<int>? OpenStages { get; init; }

    // How many of an item the step takes, for the ones it takes more than once (a
    // hand-in of ten elf-heads writes its `takeitem` ten times).
    public IReadOnlyDictionary<int, int>? Counts { get; init; }

    // Set when several different actions land the flag on this value: each a step of
    // its own. PlayersChoice says they differ in what they hand over or take (two NPCs
    // with different rewards, three keywords for three masks), which is the player's to
    // pick; otherwise they come to the same and a run takes the nearest.
    public IReadOnlyList<QuestRunStep>? Choices { get; init; }
    public bool PlayersChoice { get; init; }

    // What the step's line does besides moving the flag, in a fixed order, so two ways
    // to one value can be told apart; and the same in plain words for a choice's label.
    public string Effects { get; init; } = string.Empty;
    public string Outcome { get; init; } = string.Empty;

    // For a kill of a monster that stands nowhere until a room command brings it (`confront
    // zanthus`): what is typed, in the step's room, when it isn't there.
    public string? Summon { get; init; }

    // Where the step's own line carries the character as it runs (`teleport <room>
    // <map>`: the Grey Lord sends a neutral character back to Town Square as he hands
    // the code over); null when it leaves them where they stand.
    public RoomKey? LandsIn { get; init; }

    // How long the step's own line holds the rest of itself back (`adddelay 10` ahead of
    // the `giveability`: the Secret Library's red book is read for ten seconds before
    // the flag moves, and the character's next command waits as long): the flag is read
    // once it has passed. Zero for a line with none.
    public TimeSpan Delay { get; init; }

    // The step's line rolls against a skill before it moves the flag (`testskill
    // intellect 30` on the red book), so a try can miss with nothing wrong: it is sent
    // again until it passes, where a step whose answer is certain is given up.
    public bool Rolled => Roll is not null;

    // The roll's skill word and difficulty, as the line's `testskill` gives them.
    public (string Skill, int Difficulty)? Roll { get; init; }

    public bool OpenAt(int stage) => OpenStages is null || OpenStages.Contains(stage);

    public int Need(int item) => Counts is { } counts && counts.TryGetValue(item, out int n) ? n : 1;

    // Names one way among a step's choices: what is typed, or who is killed.
    public string ChoiceKey => Command is { Length: > 0 } typed ? typed.ToLowerInvariant()
        : "kill " + string.Join(",", Monsters);
}
