using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// One trusted place to get an item: the room to stand in and the command to type
// there. PriceCopper is what a Buy costs (null: not known, which a run won't buy on).
// TakesItemId is an item the hand-over takes in exchange (0 for none), TakesCount how many
// of it, AlsoTakes whatever else it takes besides: a run makes such a trade only when its
// plan disclosed handing those items over, and fetches what the trade takes first. A
// Drop has no command either: Hunt is where its droppers are hunted and how many copies
// are wanted. Label names the source for the log ("Gnome Commander", "Weapon Shoppe").
// A Kill has no command (Command is empty): Label is the monster, and Kill says when
// its death hands the item over; Summon is a room command that brings the monster when
// it stands nowhere by itself. LandsIn is where a hand-over's own line sends the
// character as it hands the item over (the duergar lord's `transport`).
public sealed record QuestItemSource(
    QuestItemSourceKind Kind,
    int ItemId,
    RoomKey Room,
    string Command,
    string Label,
    long? PriceCopper = null,
    int TakesItemId = 0,
    QuestKillTerms? Kill = null,
    int TakesCount = 1,
    QuestKeyHunt? Hunt = null)
{
    public IReadOnlyList<(int Item, int Count)>? AlsoTakes { get; init; }
    public string? Summon { get; init; }
    public RoomKey? LandsIn { get; init; }
    // The NPC asked for a hand-over: it has to stand in the room to be asked.
    public int? Npc { get; init; }

    // Everything the hand-over takes, each with how many; empty for a free one.
    public IEnumerable<(int Item, int Count)> Takes =>
        (TakesItemId > 0 ? new[] { (TakesItemId, Math.Max(1, TakesCount)) } : Array.Empty<(int, int)>())
        .Concat(AlsoTakes ?? Array.Empty<(int, int)>());
}
