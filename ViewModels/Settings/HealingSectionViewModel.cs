using System.ComponentModel;
using Avalonia.Controls;
using MudPlay.Game.Spells;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Views.Settings;

namespace MudPlay.ViewModels.Settings;

// "Healing" tab: the same panel as the Party & Healing window's Healing tab, editing
// the window's staged combat profiles and saved with OK like the Combat, Health and
// Spells tabs, so a profile added here gets its healing before it is saved. The two
// mirror each other: an edit made in the Party & Healing window shows here at once
// (until this tab has edits of its own), and OK here shows there.
public sealed class HealingSectionViewModel : SettingsSectionViewModel
{
    private readonly ProfileService _profile;
    private readonly CombatProfileStagingSession _session;
    private readonly Game.PlayerState? _state;

    public override string Id => "healing";
    public override string Title => "Healing";

    // Saved as one unit with the Combat, Health and Spells tabs.
    public override bool IsDirty => _session.IsDirty;

    public bool HasProfile => _profile.Current is not null;

    public CombatProfileChipBar ChipBar { get; }
    public HealingPanelViewModel Panel { get; }

    protected override Control BuildView() => new HealingSectionView { DataContext = this };

    public override IEnumerable<string> SearchableLabels => new[]
    {
        "Healing", "Heal", "Minor heal", "Major heal", "Emergency heal", "Heal while resting",
        "Heal over time", "HoT", "Cooldown", "Party healing", "Party heal", "Member",
        "Cure", "Cure holds", "Cure poison", "Cure disease", "Cure blindness",
        "@heal", "Frame click", "Left click", "Right click",
    };

    public HealingSectionViewModel(CombatProfileStagingSession session) : this(
        session,
        AppServices.Current.Profile,
        AppServices.Current.Spellbook,
        AppServices.Current.PlayerState,
        AppServices.Current.RestPreviewMaxHp,
        AppServices.Current.RestPreviewMaxMa,
        AppServices.Current.CastDirector is { } director ? director.SpellDurationSec : null) { }

    public HealingSectionViewModel(CombatProfileStagingSession session, ProfileService profile, SpellbookState? spellbook,
        Game.PlayerState? state = null,
        Func<(int Max, bool FromDefaultSet)>? previewHp = null, Func<(int Max, bool FromDefaultSet)>? previewMa = null,
        Func<string, int?>? spellDurationSec = null)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        _state = state;
        ChipBar = new CombatProfileChipBar(_session);
        // Staged edits cost nothing to send, so they go at once: OK never has to wait
        // for one still pausing.
        Panel = new HealingPanelViewModel(_session, spellbook, SendNow, previewHp, previewMa, spellDurationSec)
        {
            ShowsProfileChips = false,
        };
        Panel.Edited += RaiseDirty;
        ((Game.Combat.IHealingEditor)_session).Changed += RaiseDirty;
        _session.Committed += RaiseDirty;
        _profile.ProfileLoaded += OnProfileChanged;
        _profile.ProfileClosed += OnProfileClosed;
        if (_state is not null) _state.PropertyChanged += OnStateChanged;
        OnDispose(() =>
        {
            Panel.Edited -= RaiseDirty;
            ((Game.Combat.IHealingEditor)_session).Changed -= RaiseDirty;
            _session.Committed -= RaiseDirty;
            _profile.ProfileLoaded -= OnProfileChanged;
            _profile.ProfileClosed -= OnProfileClosed;
            if (_state is not null) _state.PropertyChanged -= OnStateChanged;
            Panel.Dispose();
            ChipBar.Dispose();
        });
    }

    // Whichever dirty tab's Apply runs first commits the shared session; the rest no-op.
    public override void Apply() => _session.CommitIfDirty();

    public override void Discard() => _session.DiscardAndReset();

    private static IDisposable SendNow(TimeSpan _, Action send)
    {
        send();
        return NoWait.Instance;
    }

    private void RaiseDirty() => OnPropertyChanged(nameof(IsDirty));

    private void OnProfileChanged(CharacterProfile _)
    {
        OnPropertyChanged(nameof(HasProfile));
        RaiseDirty();
    }

    private void OnProfileClosed()
    {
        OnPropertyChanged(nameof(HasProfile));
        RaiseDirty();
    }

    // The HP and mana conversions beside the lines follow the live maxima.
    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(Game.PlayerState.MaxHp) or nameof(Game.PlayerState.MaxMa))
            Panel.RefreshConversions();
    }

    private sealed class NoWait : IDisposable
    {
        public static readonly NoWait Instance = new();
        public void Dispose() { }
    }
}
