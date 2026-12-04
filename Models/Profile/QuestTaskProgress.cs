namespace MudPlay.Models.Profile;

// The daily or weekly task under way: its name, its giver and each goal's count.
public sealed class QuestTaskProgress
{
    public string Name { get; set; } = string.Empty;

    public string Giver { get; set; } = string.Empty;

    public List<QuestTaskGoal> Goals { get; set; } = new();
}
