namespace MudPlay.Models.Profile;

// The character's Anomaly task ledger as the client last read it from `quest`, and the
// tasks it saw turned in since the last reset. The reset times are the server's own
// countdowns made absolute at the read.
public sealed class QuestTaskLedger
{
    public QuestTaskProgress? Daily { get; set; }

    public QuestTaskProgress? Weekly { get; set; }

    public int? DailiesLeft { get; set; }

    public System.DateTimeOffset? DailyResetAt { get; set; }

    public System.DateTimeOffset? WeeklyResetAt { get; set; }

    public System.DateTimeOffset? ReadAt { get; set; }

    // The dailies seen turned in since the daily reset, by name.
    public List<string> DoneToday { get; set; } = new();

    // The weekly seen turned in since the weekly reset, or null.
    public string? WeeklyDone { get; set; }

    // The dailies given up (`abandon daily`) since the daily reset: each still spends one
    // of the five.
    public List<string> AbandonedToday { get; set; } = new();

    // The weekly given up since the weekly reset, or null: it spends the week's.
    public string? WeeklyAbandoned { get; set; }
}
