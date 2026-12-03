using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Game.Quests;

namespace MudPlay.ViewModels.CharacterWorkshop;

// One quest in the Quest Status tab. The list shows it as a compact card (name,
// shelf, step progress, the next step, its rewards); picked, the detail pane shows
// all of it with the followable step checklist parsed from the quest's step
// markdown. Completion is one-way: the Complete checkbox or ticking every step sets
// it; the section owns persistence and folds a complete quest's bonus into
// Character Info. Toggling the checkbox raises the supplied callback.
public sealed partial class QuestCardViewModel : ObservableObject
{
    private readonly Action<QuestCardViewModel> _onCompletionChanged;
    private readonly Func<bool, QuestShelving> _shelve;

    // Quest-flag ability id — half of the persisted completion identity.
    public int Flag { get; }

    // Band level for a multi-part quest; 0 for a single-part quest.
    public int Step { get; }

    // Display name resolved from the quest store (or a flag-derived fallback).
    public string Title { get; }

    // "Level 15" style gate, or empty when the quest imposes no level gate.
    public string RequiredLevelText { get; }

    // Numeric required level used to order the card in the list; 0 when ungated.
    public int RequiredLevel { get; }

    // The alignment path an alignment quest belongs to ("Good"); empty otherwise.
    public string AlignmentText { get; }
    public bool HasAlignment => AlignmentText.Length > 0;

    // Class-resolved permanent stat bonus summary; empty when the quest grants none.
    public string BonusText { get; }

    // Keeper-item award summary; empty when the quest awards no keeper item.
    public string AwardText { get; }

    // Completion experience label ("1,500,000 exp") and its short form for the list
    // card ("1.5M exp"); empty when the quest grants no exp. Guide-only — never
    // contributes to the Character Info completion bonuses.
    public string ExpText { get; }
    public string ExpShortText { get; }

    // The completion experience itself, summed over the Available shelf.
    public long Exp { get; }

    // Class / race restriction the crawl found; empty when the quest is open to all.
    public string RequirementsText { get; }

    public bool HasBonus { get; }
    public bool HasAward { get; }
    public bool HasExp { get; }
    public bool HasRequirements { get; }

    // The quest flag's value at its last read off the game ("flag 126 = 8"), and when;
    // empty until one has been read.
    public string FlagReadText { get; }
    public string FlagReadTip { get; }
    public bool HasFlagRead => FlagReadText.Length > 0;

    // Ordered followable step + label rows parsed from the quest's step markdown; empty when it drafts none.
    public ObservableCollection<QuestStepRowViewModel> Steps { get; }

    public bool HasSteps => Steps.Count > 0;

    // Whether the quest counts as done for this character — applies its bonus.
    [ObservableProperty] private bool _isComplete;

    // The quest the detail pane shows.
    [ObservableProperty] private bool _isSelected;

    // Its shelf and why (QuestShelving), re-read when it is marked done.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShelfText), nameof(ReasonText), nameof(HasReasons),
        nameof(IsAvailable), nameof(IsNotYet), nameof(IsLockedOut), nameof(IsDone))]
    private QuestShelving _shelving;

    public QuestShelf Shelf => Shelving.Shelf;
    public string ShelfText => ShelfLabel(Shelf);
    public string ReasonText => string.Join(" · ", Shelving.Reasons);
    public bool HasReasons => Shelving.Reasons.Count > 0;
    public bool IsAvailable => Shelf == QuestShelf.Available;
    public bool IsNotYet => Shelf == QuestShelf.NotYet;
    public bool IsLockedOut => Shelf == QuestShelf.LockedOut;
    public bool IsDone => Shelf == QuestShelf.Done;

    // Step progress over the tickable steps, for the card's bar ("3/12").
    public int StepsDone => Steps.Count(s => s.IsCheckable && s.IsChecked);
    public int StepsTotal => Steps.Count(s => s.IsCheckable);
    public double StepsFraction => StepsTotal == 0 ? (IsComplete ? 1 : 0) : (double)StepsDone / StepsTotal;
    public string StepsText => StepsTotal == 0 ? string.Empty : $"{StepsDone}/{StepsTotal}";
    public bool HasStepProgress => StepsTotal > 0;

    // The first step not yet ticked, as plain text for the list card.
    public string NextStepText =>
        Steps.FirstOrDefault(s => s.IsCheckable && !s.IsChecked) is { } next
            ? string.Join(" ", next.Segments.Select(seg => seg.Kind switch
            {
                QuestStepLinkKind.Needs => $"(needs {seg.Text})",
                QuestStepLinkKind.Gets => $"(gets {seg.Text})",
                _ => seg.Text,
            })).Trim()
            : string.Empty;
    public bool HasNextStep => !IsComplete && NextStepText.Length > 0;

    public static string ShelfLabel(QuestShelf shelf) => shelf switch
    {
        QuestShelf.Available => "Available",
        QuestShelf.NotYet => "Not yet",
        QuestShelf.LockedOut => "Locked out",
        _ => "Done",
    };

    public QuestCardViewModel(
        int flag,
        int step,
        string title,
        int requiredLevel,
        string requiredLevelText,
        string bonusText,
        string awardText,
        long exp,
        string requirementsText,
        string alignmentText,
        bool isComplete,
        ObservableCollection<QuestStepRowViewModel> steps,
        Action<QuestCardViewModel> onCompletionChanged,
        Func<bool, QuestShelving> shelve,
        Models.Profile.QuestFlagRead? flagRead = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(requiredLevelText);
        ArgumentNullException.ThrowIfNull(bonusText);
        ArgumentNullException.ThrowIfNull(awardText);
        ArgumentNullException.ThrowIfNull(requirementsText);
        ArgumentNullException.ThrowIfNull(alignmentText);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(onCompletionChanged);
        ArgumentNullException.ThrowIfNull(shelve);

        Flag = flag;
        Step = step;
        Title = title;
        RequiredLevel = requiredLevel;
        RequiredLevelText = requiredLevelText;
        BonusText = bonusText;
        AwardText = awardText;
        Exp = exp;
        ExpText = QuestTextFormatter.Experience(exp);
        ExpShortText = QuestTextFormatter.ExperienceShort(exp);
        RequirementsText = requirementsText;
        AlignmentText = alignmentText;
        HasBonus = bonusText.Length > 0;
        HasAward = awardText.Length > 0;
        HasExp = exp > 0;
        HasRequirements = requirementsText.Length > 0;
        Steps = steps;
        FlagReadText = flagRead is null ? string.Empty : $"flag {flag} = {flagRead.Value}";
        FlagReadTip = flagRead is null ? string.Empty
            : $"Read from the game {flagRead.At.ToLocalTime():yyyy-MM-dd HH:mm}";
        _isComplete = isComplete;
        _onCompletionChanged = onCompletionChanged;
        _shelve = shelve;
        _shelving = shelve(isComplete);
        steps.CollectionChanged += (_, _) => RefreshProgress();
    }

    partial void OnIsCompleteChanged(bool value)
    {
        Shelving = _shelve(value);
        OnPropertyChanged(nameof(HasNextStep));
        OnPropertyChanged(nameof(StepsFraction));
        _onCompletionChanged(this);
    }

    // A step was ticked or added: the bar, the count and the next step follow.
    public void RefreshProgress()
    {
        OnPropertyChanged(nameof(StepsDone));
        OnPropertyChanged(nameof(StepsTotal));
        OnPropertyChanged(nameof(StepsFraction));
        OnPropertyChanged(nameof(StepsText));
        OnPropertyChanged(nameof(HasStepProgress));
        OnPropertyChanged(nameof(NextStepText));
        OnPropertyChanged(nameof(HasNextStep));
        OnPropertyChanged(nameof(HasSteps));
    }
}
