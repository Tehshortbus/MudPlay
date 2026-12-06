using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Quests.Runner;

namespace MudPlay.ViewModels.CharacterWorkshop;

// The Quest Status tab's automatic-run strip: what a run of the picked quest would do,
// shown before anything is started, then the run's own state with Pause, Resume and
// Stop. Nothing here begins a run but Start, pressed on a preview the player asked for.
public sealed partial class QuestRunPanelViewModel : ObservableObject, IDisposable
{
    private readonly QuestRunner _runner;
    // Asks the player a yes/no question (title, body, the yes button's label): the
    // client's confirm dialog.
    private readonly Func<string, string, string, Task<bool>> _confirm;
    private QuestRunPreview? _preview;
    // The latest preview asked for: an answer to an earlier one is dropped.
    private int _previewRequest;
    // The quest card's guide stage, for the preview, Start and Resume.
    private Func<int> _guideStage = static () => 0;
    // Whether the last status shown was of a run under way.
    private bool _runActive;

    // The run in two lines: "Currently running: <quest>" (or how it stands: paused, how it
    // ended) and "Current action: <what it is doing>", with why it holds or ended below.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInUse))]
    private bool _hasRun;

    [ObservableProperty] private string _runLabel = string.Empty;
    [ObservableProperty] private string _runName = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAction))]
    private string _action = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReason))]
    private string _reason = string.Empty;

    public bool HasAction => Action.Length > 0;
    public bool HasReason => Reason.Length > 0;

    // A run is under way (starting, running or paused): it owns the strip.
    public bool RunActive => _runActive;

    // The quest the run is for, (flag, step), so the tab can pick its card.
    public (int Flag, int Step)? RunQuest { get; private set; }

    // A run is under way or has ended with something to say, or a preview is being made
    // or shown: Quest Status shows the strip only then.
    public bool IsInUse => HasRun || HasPreview || IsPreviewing;

    // The picked quest's preview.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInUse))]
    private bool _hasPreview;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInUse))]
    private bool _isPreviewing;
    [ObservableProperty] private string _previewTitle = string.Empty;

    // The preview is for Auto-run Party: Start begins a run whose steps each party member
    // does too.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StartText))]
    private bool _previewParty;

    public string StartText => PreviewParty ? "Start party run" : "Start solo run";

    // Why the picked quest can't be started, empty when it can.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreviewNote))]
    private string _previewNote = string.Empty;

    public bool HasPreviewNote => PreviewNote.Length > 0;

    public ObservableCollection<string> NextActions { get; } = new();
    public ObservableCollection<string> HandIns { get; } = new();
    public ObservableCollection<string> Unsupported { get; } = new();
    // The steps of the picked quest that are the player's to choose a way for.
    public ObservableCollection<QuestRunChoiceViewModel> Choices { get; } = new();

    [ObservableProperty] private bool _hasNextActions;
    [ObservableProperty] private bool _hasHandIns;
    [ObservableProperty] private bool _hasUnsupported;
    [ObservableProperty] private bool _hasChoices;

    // After a reconnect the run waits for the player to have it checked again:
    // Revalidate takes Resume's place until that has passed.
    [ObservableProperty] private bool _needsRevalidation;

    public QuestRunPanelViewModel(QuestRunner runner, Func<string, string, string, Task<bool>> confirm)
    {
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _confirm = confirm ?? throw new ArgumentNullException(nameof(confirm));
        _runner.StatusChanged += OnStatusChanged;
        Show(_runner.Status);
    }

    public void Dispose() => _runner.StatusChanged -= OnStatusChanged;

    // A quest's Auto-run Solo… or Auto-run Party… button: reads the quest's flag fresh off the server and lays
    // out what a run would do from there. Starts nothing.
    // guideStage gives the flag value the quest's card shows reached
    // (QuestSectionViewModel.GuideStage): where a run starts when the flag can be read only
    // from the guide (Stock without sys-god powers), asked again at Start and Resume.
    public async Task PreviewAsync(int flag, int step, string title, Func<int>? guideStage = null, bool party = false)
    {
        int request = ++_previewRequest;
        _preview = null;
        PreviewParty = party;
        _guideStage = guideStage ?? (static () => 0);
        PreviewTitle = title;
        PreviewNote = "Reading the quest's flag from the server…";
        Fill(NextActions, [], v => HasNextActions = v);
        Fill(HandIns, [], v => HasHandIns = v);
        Fill(Unsupported, [], v => HasUnsupported = v);
        Choices.Clear();
        HasChoices = false;
        HasPreview = true;
        IsPreviewing = true;
        Refresh();
        QuestRunPreview preview;
        try { preview = await _runner.PreviewAsync(flag, step, guideStage: _guideStage()); }
        finally { if (request == _previewRequest) IsPreviewing = false; }
        if (request != _previewRequest) return;
        ShowPreview(preview);
    }

    private void ShowPreview(QuestRunPreview preview)
    {
        _preview = preview;
        if (preview.QuestName.Length > 0) PreviewTitle = preview.QuestName;
        PreviewNote = preview.CanStart ? string.Empty : preview.CannotStartReason ?? "This quest can't be run automatically.";
        Fill(NextActions, preview.NextActions, v => HasNextActions = v);
        Fill(HandIns, preview.HandIns, v => HasHandIns = v);
        Fill(Unsupported, preview.Unsupported, v => HasUnsupported = v);
        // The same steps with the same ways keep their ticks where they stand; anything
        // else is laid out afresh.
        if (preview.Choices.Count != Choices.Count || !preview.Choices.Zip(Choices).All(c => c.Second.Matches(c.First)))
        {
            Choices.Clear();
            foreach (QuestRunChoice choice in preview.Choices) Choices.Add(new QuestRunChoiceViewModel(choice, OnChoicePicked));
        }
        HasChoices = Choices.Count > 0;
        Refresh();
    }

    // A way was ticked or unticked for a step that is the player's to choose: the plan is
    // laid out again with it from the value the preview read, with nothing sent.
    private void OnChoicePicked()
    {
        if (Active || IsPreviewing || _preview is not { Stage: int stage } preview) return;
        ShowPreview(_runner.PreviewAt(preview.Flag, preview.Step, stage, PickedChoices()));
    }

    private Dictionary<int, string> PickedChoices() =>
        Choices.Where(c => c.Picked is not null).ToDictionary(c => c.Value, c => c.Picked!);

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        if (_preview is not { CanStart: true } preview) return;
        // A run that would attack a good monster commits an evil act, which clouds the
        // character: the player agrees to it first (user, 2026-12-03).
        bool evilAgreed = false;
        if (preview.EvilActs.Count > 0)
        {
            evilAgreed = await _confirm("Evil act",
                $"This run attacks {string.Join(", ", preview.EvilActs)}, an evil act that gives your character evil points "
                + "and can bring a dark cloud. If your evil warnings are on, the run switches them off for it and back on when "
                + "the quest is done. Start the run?", "Start");
            if (!evilAgreed) return;
        }
        // "Stop before entering" on the Bosses tab is the player's rule for a boss room,
        // and it holds on a run's walk too. Where the run's own steps are in such rooms,
        // Start asks whether this run goes in, as an Event's walk can be told to. Any
        // other answer keeps the rule: the run starts and pauses a room short of each.
        bool bossRoomsAgreed = preview.BossRooms.Count > 0 && await _confirm("Boss rooms",
            $"This run has steps in boss rooms you marked stop before entering: {string.Join(", ", preview.BossRooms)}. "
            + "Walk in for those steps? Answer No and the run starts with your rule kept: it pauses a room short of each "
            + "for you to go in. The Bosses tab is not changed either way.", "Walk in");
        // Fighting a monster the player keeps a Friend or a Neutral is theirs to allow
        // before the run gets there (user, 2026-12-04). Denied, the run starts and pauses
        // before the farm or kill that would fight one.
        bool preyAgreed = preview.KeptOutPrey.Count > 0 && await _confirm("Friend or Neutral monsters",
            $"This run fights {string.Join(", ", preview.KeptOutPrey)}, which your Game Data keeps a Friend or a Neutral, "
            + "for the items or kills its steps need. Allow it to fight them while it does? Deny and the run starts, but pauses "
            + "before any fight with them. Game Data is not changed either way.", "Allow");
        await _runner.StartAsync(preview.Flag, preview.Step, PickedChoices(), evilAgreed, _guideStage(), bossRoomsAgreed, preyAgreed,
            PreviewParty);
        if (Active) Guides.GuideActions.Report(Guides.GuideActions.QuestRunStarted);
    }

    [RelayCommand(CanExecute = nameof(CanPause))]
    private void Pause() => _runner.Pause();

    [RelayCommand(CanExecute = nameof(CanResume))]
    private void Resume() => _runner.Resume(_guideStage());

    [RelayCommand(CanExecute = nameof(CanRevalidate))]
    private void Revalidate() => _runner.RevalidateAfterReconnect();

    [RelayCommand(CanExecute = nameof(CanStop))]
    private void Stop() => _runner.Stop();

    private QuestRunState State => _runner.Status.State;
    private bool Active => State is QuestRunState.Starting or QuestRunState.Running or QuestRunState.Paused;
    private bool CanStart() => !Active && !IsPreviewing && _preview is { CanStart: true };
    private bool CanPause() => State is QuestRunState.Starting or QuestRunState.Running;
    private bool CanResume() => State == QuestRunState.Paused && !_runner.NeedsRevalidation;
    private bool CanRevalidate() => State == QuestRunState.Paused && _runner.NeedsRevalidation;
    private bool CanStop() => Active;

    private void OnStatusChanged() => Show(_runner.Status);

    private void Show(QuestRunStatus status)
    {
        HasRun = status.State != QuestRunState.Idle;
        RunLabel = status.State switch
        {
            QuestRunState.Starting or QuestRunState.Running => _runner.Party ? "Currently running for the party:" : "Currently running:",
            QuestRunState.Paused => _runner.Party ? "Paused party run:" : "Paused:",
            QuestRunState.Completed => "Completed:",
            QuestRunState.Stopped => "Stopped:",
            _ => "Failed:",
        };
        RunName = status.QuestName;
        RunQuest = HasRun ? (status.Flag, status.Step) : null;
        Action = status.State switch
        {
            QuestRunState.Starting => "reading the quest's flag",
            QuestRunState.Running => status.Action.Length > 0 ? status.Action : PhaseText(status.Phase),
            QuestRunState.Paused => status.Action,
            _ => string.Empty,
        };
        Reason = status.Reason ?? string.Empty;
        // The preview was laid out from the reading before Start; once a run begins its
        // steps are the run's own to show, and a list still naming a step already done
        // would mislead. Auto-run Solo… or Party… lays out a fresh one, during a run too.
        if (Active && !_runActive) ClearPreview();
        _runActive = Active;
        OnPropertyChanged(nameof(RunActive));
        Refresh();
    }

    private void ClearPreview()
    {
        _preview = null;
        HasPreview = false;
        PreviewTitle = string.Empty;
        PreviewNote = string.Empty;
        Fill(NextActions, [], v => HasNextActions = v);
        Fill(HandIns, [], v => HasHandIns = v);
        Fill(Unsupported, [], v => HasUnsupported = v);
        Choices.Clear();
        HasChoices = false;
    }

    private static string PhaseText(QuestRunPhase phase) => phase switch
    {
        QuestRunPhase.Planning => "reading progress and choosing the next step",
        QuestRunPhase.Gathering => "getting what the next step needs",
        QuestRunPhase.Traveling => "travelling to the step",
        QuestRunPhase.Acting => "doing the step",
        QuestRunPhase.Confirming => "confirming with the server",
        QuestRunPhase.Waiting => "waiting before the next step, as the guide says",
        _ => "working",
    };

    private void Refresh()
    {
        NeedsRevalidation = _runner.NeedsRevalidation;
        StartCommand.NotifyCanExecuteChanged();
        PauseCommand.NotifyCanExecuteChanged();
        ResumeCommand.NotifyCanExecuteChanged();
        RevalidateCommand.NotifyCanExecuteChanged();
        StopCommand.NotifyCanExecuteChanged();
    }

    private static void Fill(ObservableCollection<string> target, IReadOnlyList<string> lines, Action<bool> has)
    {
        target.Clear();
        foreach (string line in lines) target.Add(line);
        has(target.Count > 0);
    }
}
