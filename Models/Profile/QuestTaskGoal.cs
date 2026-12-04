namespace MudPlay.Models.Profile;

// One goal of the task under way, as the server's `quest` reply counts it.
public sealed class QuestTaskGoal
{
    public string Label { get; set; } = string.Empty;

    public int Done { get; set; }

    public int Wanted { get; set; }
}
