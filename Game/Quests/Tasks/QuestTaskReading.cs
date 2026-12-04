using MudPlay.Models.Profile;

namespace MudPlay.Game.Quests.Tasks;

// One `quest` reply read: the daily and the weekly under way (null with none taken),
// the dailies left today, and the server's countdowns to each reset. A part the reply
// didn't have is null.
public sealed record QuestTaskReading(
    QuestTaskProgress? Daily,
    QuestTaskProgress? Weekly,
    int? DailiesLeft,
    TimeSpan? DailyReset,
    TimeSpan? WeeklyReset);
