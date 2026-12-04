using MudPlay.Game.Quests.Runner;

namespace MudPlay.ViewModels.CharacterWorkshop;

// One step of a picked quest that can be done in ways that hand over different things
// (QuestRunChoice): the player's to pick, once, before Start. At most one way is ticked;
// with none ticked the run pauses at that step and asks.
public sealed class QuestRunChoiceViewModel
{
    private readonly Action _changed;
    private bool _setting;

    public QuestRunChoiceViewModel(QuestRunChoice choice, Action changed)
    {
        ArgumentNullException.ThrowIfNull(choice);
        _changed = changed ?? throw new ArgumentNullException(nameof(changed));
        Value = choice.Value;
        Options = choice.Options.Select(o => new QuestRunChoiceOptionViewModel(o, o.Key == choice.Picked, OnPicked)).ToList();
    }

    // The flag value the step sets: what a pick is kept under.
    public int Value { get; }

    // "The step to 2 is your choice: a run never picks a reward for you. Tick one:"
    public string Label => $"The step to {Value} is your choice: a run never picks what you are handed. Tick one:";

    public IReadOnlyList<QuestRunChoiceOptionViewModel> Options { get; }

    public string? Picked => Options.FirstOrDefault(o => o.IsPicked)?.Key;

    // Whether this is the same step with the same ways, so its ticks can be kept.
    public bool Matches(QuestRunChoice choice) =>
        choice.Value == Value && choice.Options.Select(o => o.Key).SequenceEqual(Options.Select(o => o.Key));

    private void OnPicked(QuestRunChoiceOptionViewModel option)
    {
        if (_setting) return;
        _setting = true;
        try
        {
            if (option.IsPicked)
                foreach (QuestRunChoiceOptionViewModel other in Options)
                    if (!ReferenceEquals(other, option)) other.IsPicked = false;
        }
        finally { _setting = false; }
        _changed();
    }
}
