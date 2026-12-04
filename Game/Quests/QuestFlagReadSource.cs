namespace MudPlay.Game.Quests;

// Where a reading of a quest flag came from.
public enum QuestFlagReadSource
{
    None,
    // The granted row of an `abil <flag>` reply (Paradigm, Anomaly).
    AbilRead,
    // The `sys god <name> abil` dump (Stock, with sys-god powers).
    SysGodRead,
    // What Quest Status has on record (Stock without sys-god powers): the guide.
    Guide,
}
