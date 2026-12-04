using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// One of a run's ways to an item: the room to stand in and the command to type there (a
// QuestGive), or a monster whose death hands the item over (a Kill, whose Command is
// empty and whose Kill says when its death hands the item over): by a line of the
// quest's own script, or as what a monster that stands in a room of its own always
// carries (Dropped). TakesItemId
// is an item the hand-over takes in exchange (0 for none): a run makes such a trade only
// when its plan disclosed handing it over, and fetches it first. Label names the source
// for the log ("Gnome Commander"). Summon is a room command that brings a Kill's monster
// when it stands nowhere by itself. LandsIn is where a hand-over's own line sends the
// character as it hands the item over (the duergar lord's `transport`).
public sealed record QuestItemSource(
    QuestItemSourceKind Kind,
    int ItemId,
    RoomKey Room,
    string Command,
    string Label,
    int TakesItemId = 0,
    QuestKillTerms? Kill = null)
{
    public string? Summon { get; init; }
    public RoomKey? LandsIn { get; init; }
    // The NPC asked for a hand-over: it has to stand in the room to be asked.
    public int? Npc { get; init; }
    // What the hand-over charges, in copper: its line's `price` steps, which add up
    // (GAME_MECHANICS "Repeated `price` directives add up"). 0 for a free one.
    public long Price { get; init; }
    // A Kill whose monster always carries the item and leaves it behind as it dies (its
    // DropItem slot at 100%), where the others are handed over by a line of the quest.
    // Such a drop lands on the floor (GAME_MECHANICS "Monster drops land on the ground"),
    // and the run picks it up there.
    public bool Dropped { get; init; }

    // What the hand-over takes, each with how many; empty for a free one.
    public IEnumerable<(int Item, int Count)> Takes =>
        TakesItemId > 0 ? new[] { (TakesItemId, 1) } : Array.Empty<(int, int)>();
}
