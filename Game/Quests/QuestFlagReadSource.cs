namespace MudPlay.Game.Quests;

// Where a reading of a quest flag came from.
public enum QuestFlagReadSource
{
    None,
    // The server's ability package (Anomaly.Char.Abilities), its granted value.
    ServerPackage,
    // The granted row of an `abil <flag>` reply.
    TextRead,
}
