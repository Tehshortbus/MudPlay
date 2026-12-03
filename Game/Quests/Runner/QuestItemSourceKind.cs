namespace MudPlay.Game.Quests.Runner;

// How a quest run may come by an item a step needs.
public enum QuestItemSourceKind
{
    // A line of the quest's own script that hands the item over while the flag stands
    // where it does (QuestStep.Gathers with a command and a room).
    QuestGive,
    // A shop that stocks it.
    Buy,
    // A monster whose death runs a line of the quest's own script that hands the item over
    // (QuestStep.Gathers with no command, its kill told by QuestDeathSpells.KilledAt): Markus's
    // head and box in Anomaly's Evil 1st Alignment Quest. Its terms are QuestItemSource.Kill.
    Kill,
    // An NPC's keyword or a room's command elsewhere in the game data that hands the item
    // over (ItemSourceIndex), free or for another item in trade: Aldreth's quest token for
    // fifty orc-heads, the Library's shelves for a book.
    Give,
    // Monsters that drop it, hunted where they stand or lair (QuestItemSource.Hunt): the
    // metallic monstrosity's gleaming shard, ten elf-heads off the woodelves.
    Drop,
}
