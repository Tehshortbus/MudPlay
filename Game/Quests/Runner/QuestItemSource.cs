using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// One trusted place to get an item: the room to stand in and the command to type
// there. PriceCopper is what a Buy costs (null: not known, which a run won't buy on).
// TakesItemId is an item the hand-over takes in exchange (0 for none): a run uses such a
// source only while it holds that item and its plan disclosed handing it over. Label
// names the source for the log ("Gnome Commander", "Weapon Shoppe"). A Kill has no
// command (Command is empty): Label is the monster, and Kill says when its death hands
// the item over.
public sealed record QuestItemSource(
    QuestItemSourceKind Kind,
    int ItemId,
    RoomKey Room,
    string Command,
    string Label,
    long? PriceCopper = null,
    int TakesItemId = 0,
    QuestKillTerms? Kill = null);
