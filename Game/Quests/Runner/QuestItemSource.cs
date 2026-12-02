using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// One trusted place to get an item: the room to stand in and the command to type
// there. PriceCopper is what a Buy costs (null: not known, which a run won't buy on).
// TakesItemId is an item the hand-over takes in exchange (0 for none): a run refuses
// those, since it hands over nothing its plan didn't disclose. Label names the source
// for the log ("Gnome Commander", "Weapon Shoppe").
public sealed record QuestItemSource(
    QuestItemSourceKind Kind,
    int ItemId,
    RoomKey Room,
    string Command,
    string Label,
    long? PriceCopper = null,
    int TakesItemId = 0);
