namespace MudPlay.ViewModels.CharacterWorkshop;

// One goal of a task as the detail pane lists it: the server's count while the task is
// under way, else how many the note asks for; the note's directions; whether it's done.
public sealed record QuestTaskGoalRow(string Label, string CountText, string How, bool IsDone)
{
    public bool HasCount => CountText.Length > 0;

    public bool HasHow => How.Length > 0;
}
