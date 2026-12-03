using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Game.Quests.Runner;

namespace MudPlay.ViewModels.CharacterWorkshop;

// One way to do a step that is the player's choice, with what it hands over.
public sealed partial class QuestRunChoiceOptionViewModel : ObservableObject
{
    private readonly Action<QuestRunChoiceOptionViewModel> _picked;

    public QuestRunChoiceOptionViewModel(QuestRunChoiceOption option, bool isPicked, Action<QuestRunChoiceOptionViewModel> picked)
    {
        ArgumentNullException.ThrowIfNull(option);
        _picked = picked ?? throw new ArgumentNullException(nameof(picked));
        Key = option.Key;
        Label = option.Label;
        _isPicked = isPicked;
    }

    public string Key { get; }
    public string Label { get; }

    [ObservableProperty] private bool _isPicked;

    partial void OnIsPickedChanged(bool value) => _picked(this);
}
