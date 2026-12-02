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
    private const string OffText =
        "Off. Press a quest's Auto-run… to see what a run of it would do; nothing starts until you press Start.";
    private const string ResumeHint =
        "Resume reads the quest's flag from the server again and carries on from there. A step the run can't do is yours: do it, then Resume.";
    private const string RevalidateHint =
        "Reconnect, then press Revalidate: the run checks the character, the room, the inventory and the flag again before Resume comes back.";

    private readonly QuestRunner _runner;
    private QuestRunPreview? _preview;
    // The latest preview asked for: an answer to an earlier one is dropped.
    private int _previewRequest;
    // Whether the last status shown was of a run under way.
    private bool _runActive;

    // The run's state in a line: off, starting, running and its phase, paused, or how it ended.
    [ObservableProperty] private string _headline = OffText;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasObjective))]
    private string _objective = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAction))]
    private string _action = string.Empty;

    // The last value the server confirmed and where it came from.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProgress))]
    private string _progress = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReason))]
    private string _reason = string.Empty;

    // What the player can do about a pause; empty in every other state.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHint))]
    private string _hint = string.Empty;

    public bool HasObjective => Objective.Length > 0;
    public bool HasAction => Action.Length > 0;
    public bool HasProgress => Progress.Length > 0;
    public bool HasReason => Reason.Length > 0;
    public bool HasHint => Hint.Length > 0;

    // The picked quest's preview.
    [ObservableProperty] private bool _hasPreview;
    [ObservableProperty] private bool _isPreviewing;
    [ObservableProperty] private string _previewTitle = string.Empty;

    // Why the picked quest can't be started, empty when it can.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreviewNote))]
    private string _previewNote = string.Empty;

    public bool HasPreviewNote => PreviewNote.Length > 0;

    public ObservableCollection<string> NextActions { get; } = new();
    public ObservableCollection<string> HandIns { get; } = new();
    public ObservableCollection<string> Purchases { get; } = new();
    public ObservableCollection<string> Unsupported { get; } = new();

    [ObservableProperty] private bool _hasNextActions;
    [ObservableProperty] private bool _hasHandIns;
    [ObservableProperty] private bool _hasPurchases;
    [ObservableProperty] private bool _hasUnsupported;

    // After a reconnect the run waits for the player to have it checked again:
    // Revalidate takes Resume's place until that has passed.
    [ObservableProperty] private bool _needsRevalidation;

    public QuestRunPanelViewModel(QuestRunner runner)
    {
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _runner.StatusChanged += OnStatusChanged;
        Show(_runner.Status);
    }

    public void Dispose() => _runner.StatusChanged -= OnStatusChanged;

    // A quest's Auto-run… button: reads the quest's flag fresh off the server and lays
    // out what a run would do from there. Starts nothing.
    public async Task PreviewAsync(int flag, int step, string title)
    {
        int request = ++_previewRequest;
        _preview = null;
        PreviewTitle = title;
        PreviewNote = "Reading the quest's flag from the server…";
        Fill(NextActions, [], v => HasNextActions = v);
        Fill(HandIns, [], v => HasHandIns = v);
        Fill(Purchases, [], v => HasPurchases = v);
        Fill(Unsupported, [], v => HasUnsupported = v);
        HasPreview = true;
        IsPreviewing = true;
        Refresh();
        QuestRunPreview preview;
        try { preview = await _runner.PreviewAsync(flag, step); }
        finally { if (request == _previewRequest) IsPreviewing = false; }
        if (request != _previewRequest) return;

        _preview = preview;
        if (preview.QuestName.Length > 0) PreviewTitle = preview.QuestName;
        PreviewNote = preview.CanStart ? string.Empty : preview.CannotStartReason ?? "This quest can't be run automatically.";
        Fill(NextActions, preview.NextActions, v => HasNextActions = v);
        Fill(HandIns, preview.HandIns, v => HasHandIns = v);
        Fill(Purchases, preview.Purchases, v => HasPurchases = v);
        Fill(Unsupported, preview.Unsupported, v => HasUnsupported = v);
        Refresh();
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        if (_preview is not { CanStart: true } preview) return;
        await _runner.StartAsync(preview.Flag, preview.Step);
    }

    [RelayCommand(CanExecute = nameof(CanPause))]
    private void Pause() => _runner.Pause();

    [RelayCommand(CanExecute = nameof(CanResume))]
    private void Resume() => _runner.Resume();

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
        Headline = status.State switch
        {
            QuestRunState.Idle => OffText,
            QuestRunState.Starting => $"Starting: {status.QuestName}",
            QuestRunState.Running => $"Running: {status.QuestName} — {PhaseText(status.Phase)}",
            QuestRunState.Paused => $"Paused: {status.QuestName}",
            QuestRunState.Completed => $"Completed: {status.QuestName}",
            QuestRunState.Stopped => $"Stopped: {status.QuestName}",
            _ => $"Failed: {status.QuestName}",
        };
        Objective = status.Objective;
        Action = status.Action;
        Progress = status.Progress.Length == 0 ? string.Empty : $"{status.Progress} ({status.ProgressSource})";
        Reason = status.Reason ?? string.Empty;
        Hint = status.State != QuestRunState.Paused ? string.Empty
            : _runner.NeedsRevalidation ? RevalidateHint : ResumeHint;
        // The preview was laid out from the reading before Start; once a run begins its
        // steps are the run's own to show, and a list still naming a step already done
        // would mislead. Auto-run… lays out a fresh one, during a run too.
        if (Active && !_runActive) ClearPreview();
        _runActive = Active;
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
        Fill(Purchases, [], v => HasPurchases = v);
        Fill(Unsupported, [], v => HasUnsupported = v);
    }

    private static string PhaseText(QuestRunPhase phase) => phase switch
    {
        QuestRunPhase.Planning => "reading progress and choosing the next step",
        QuestRunPhase.Gathering => "getting what the next step needs",
        QuestRunPhase.Traveling => "travelling to the step",
        QuestRunPhase.Acting => "doing the step",
        QuestRunPhase.Confirming => "confirming with the server",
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
