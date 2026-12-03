namespace MudPlay.Game.Quests;

// One reading of a quest flag off the server, with where and when it was taken.
public readonly record struct QuestFlagReading(
    int Flag, QuestFlagReadKind Kind, int Value, QuestFlagReadSource Source, DateTimeOffset At)
{
    public bool IsKnown => Kind != QuestFlagReadKind.Unknown;

    // The number the game's quest checks see: the granted value, 0 when nothing
    // grants the flag. Only a known reading has one.
    public int Stage => Kind == QuestFlagReadKind.Granted ? Value : 0;

    // For the journal and the log.
    public string SourceText => Source switch
    {
        QuestFlagReadSource.AbilRead => "abil read",
        QuestFlagReadSource.SysGodRead => "sys god abil read",
        QuestFlagReadSource.Guide => "the quest guide",
        _ => "none",
    };

    public static QuestFlagReading Unknown(int flag, DateTimeOffset at) =>
        new(flag, QuestFlagReadKind.Unknown, 0, QuestFlagReadSource.None, at);
}
