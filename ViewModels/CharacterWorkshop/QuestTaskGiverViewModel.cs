using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;
using MudPlay.Game.Quests.Tasks;

namespace MudPlay.ViewModels.CharacterWorkshop;

// A task giver in Quest Status: its level band, its room (a walk there), and its tasks.
public sealed class QuestTaskGiverViewModel
{
    public QuestTaskGiverViewModel(QuestTaskGiver giver, bool yourBand, IReadOnlyList<QuestTaskRowViewModel> tasks,
        IRelayCommand? walk)
    {
        ArgumentNullException.ThrowIfNull(giver);
        Name = giver.Name;
        Levels = giver.LevelTo >= 9999 ? $"levels {giver.LevelFrom}+" : $"levels {giver.LevelFrom}–{giver.LevelTo}";
        Room = giver.Room;
        IsYourBand = yourBand;
        Tasks = tasks;
        WalkCommand = walk;
    }

    public string Name { get; }

    public string Levels { get; }

    public RoomKey? Room { get; }

    public string RoomText => Room is { } r ? $"{r.Map}/{r.Room}" : string.Empty;

    public bool HasRoom => Room is not null && WalkCommand is not null;

    public bool IsYourBand { get; }

    public IReadOnlyList<QuestTaskRowViewModel> Tasks { get; }

    public IRelayCommand? WalkCommand { get; }
}
