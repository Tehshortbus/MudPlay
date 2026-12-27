using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Controls;
using MudPlay.Game;
using MudPlay.Models.Profile;
using MudPlay.Models.Settings;
using MudPlay.Services;

namespace MudPlay.ViewModels;

// The Party & Healing window: the party's frames on the Party tab, every heal and
// cure setting on the Healing tab (HealingPanelViewModel), or both side by side.
//
// Each frame (PartyFrameRowViewModel) draws its member's HP and mana with lines at
// the HP the heals cast under, and the wait line when we lead. Clicking a frame, an
// ailment chip or a party heal chip makes that spell the next between-round cast
// (CastingDirector.ToggleOverride); the same click again takes it back.
//
// Simulate (shown from the Log pane's Simulate buttons) plays made-up hits and heals
// on the frames each round, with stand-ins when we're solo; nothing is sent or saved.
public sealed partial class PartyViewModel : ObservableObject, IDisposable
{
    public const string LogSource = "PartyHealing";
    private static readonly TimeSpan PendingRefresh = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan OwnRoundSlack = TimeSpan.FromSeconds(1);

    private readonly Action<byte[]>? _wireSender;
    private readonly ProfileService? _profile;
    private readonly PartyHealingServices? _svc;
    private PartyHealingSimulation? _sim;
    private readonly List<PartyFrameRowViewModel> _standIns = new();
    private IDisposable? _pendingTimer;
    private IDisposable? _ownRound;
    private bool _disposed;

    public PartyState State { get; }
    public ObservableCollection<PartyFrameRowViewModel> Rows { get; } = new();
    public HealingPanelViewModel? Healing { get; }
    public bool HasHealing => Healing is not null;

    // The window's title: its menu name, then this character's given name and HP percent
    // ("Party & Healing — Cidir (100%)") so each client's window says whose it is (every
    // client in a party once showed the leader's name). Until our own row arrives, the
    // member count stands in.
    public string HeaderText
    {
        get
        {
            if (State.Members.Count == 0) return "Party & Healing — no party active";
            PartyMember? self = State.Members.FirstOrDefault(m => m.IsSelf);
            if (self is null || string.IsNullOrEmpty(self.Name))
                return $"Party & Healing ({State.Members.Count})";
            return $"Party & Healing — {Given(self.Name)} ({self.HpPercent}%)";
        }
    }

    public bool HasRows => Rows.Count > 0;

    // Our persisted rank (Front / Mid / Back), refreshed from Settings → Party on every
    // profile change; drawn on our own row (par doesn't disclose others').
    [ObservableProperty] private PartyRank _localRank = PartyRank.Mid;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPartyView), nameof(IsHealingView), nameof(IsBothView), nameof(ShowFrames), nameof(ShowHealing))]
    private PartyHealingView _view = PartyHealingView.Party;

    public bool IsPartyView => View == PartyHealingView.Party;
    public bool IsHealingView => View == PartyHealingView.Healing;
    public bool IsBothView => View == PartyHealingView.Both;
    public bool ShowFrames => View != PartyHealingView.Healing || !HasHealing;
    public bool ShowHealing => HasHealing && View != PartyHealingView.Party;

    // What the frames show (the ☰ menu). Saved per character as PartyFrameShow.
    [ObservableProperty] private bool _showRankChips = true;
    [ObservableProperty] private bool _showClassAndLevel = true;
    [ObservableProperty] private bool _showHpNumbers = true;
    [ObservableProperty] private bool _showManaBars = true;
    [ObservableProperty] private bool _showManaNumbers = true;
    [ObservableProperty] private bool _hpColourByHealLines = true;
    [ObservableProperty] private bool _animateHits = true;
    [ObservableProperty] private bool _showHeldChip = true;
    [ObservableProperty] private bool _showPoisonChip = true;
    [ObservableProperty] private bool _showDiseaseChip = true;
    [ObservableProperty] private bool _showBlindChip = true;
    [ObservableProperty] private bool _showConfusedChip = true;
    private bool _loadingShow;

    [ObservableProperty] private PartyFramePalette _palette = PartyFramePalette.Default;

    // The party heal chips in the header: the whole-party heals, shown when set.
    [ObservableProperty] private string? _minorPartySpell;
    [ObservableProperty] private string? _majorPartySpell;
    [ObservableProperty] private bool _minorPartyPending;
    [ObservableProperty] private bool _majorPartyPending;
    public bool ShowPartyChips => MinorPartySpell is not null || MajorPartySpell is not null;

    // What a click has waiting, for the status line ("mhea on Tony — next cast").
    [ObservableProperty] private string? _pendingText;

    [ObservableProperty] private bool _simulating;
    public bool ShowSimulate => _svc?.Diagnostics?.ShowSimulateParty == true;
    public string SimulateText => Simulating ? "End simulation" : "Simulate";

    public PartyViewModel(PartyState state, Action<byte[]>? wireSender = null)
        : this(state, wireSender, AppServices.Current.Profile)
    {
    }

    public PartyViewModel(PartyState state, Action<byte[]>? wireSender, ProfileService? profile)
        : this(state, wireSender, profile, null)
    {
    }

    public PartyViewModel(PartyState state, Action<byte[]>? wireSender, ProfileService? profile, PartyHealingServices? services)
    {
        ArgumentNullException.ThrowIfNull(state);
        State = state;
        _wireSender = wireSender;
        _profile = profile;
        _svc = services;

        if (_svc?.Profiles is { } profiles)
        {
            Healing = new HealingPanelViewModel(profiles, _svc.Spellbook, _svc.Arm, _svc.PreviewHp, _svc.PreviewMa,
                _svc.Cast is { } director ? director.SpellDurationSec : null);
            Healing.Edited += RefreshHealingView;
            profiles.Changed += RefreshHealingView;
        }

        // Named handlers, not lambdas, so Dispose can detach them: PartyState outlives
        // this VM, and a lambda would pin it (and its closed window) for the app's life.
        State.Members.CollectionChanged += OnMembersChanged;
        foreach (PartyMember m in State.Members)
            m.PropertyChanged += OnMemberPropertyChanged;
        State.PropertyChanged += OnStatePropertyChanged;
        if (_svc?.Player is { } player) player.PropertyChanged += OnPlayerChanged;
        if (_svc?.Cast is { } cast) cast.OverrideChanged += RefreshPending;
        if (_svc?.Diagnostics is { } diag) diag.Changed += OnDiagnosticsChanged;
        if (_svc?.Settings is { } settings)
        {
            settings.GlobalSettingsChanged += OnLookChanged;
            Palette = PartyFramePalette.From(settings.Current.PartyFrame);
        }
        if (_svc?.Tick is { } tick) tick.CombatTickElapsed += OnRound;

        if (_profile is not null)
        {
            _profile.ProfileLoaded += OnProfileLoaded;
            _profile.ProfileMutated += OnProfileMutated;
            _profile.ProfileClosed += OnProfileClosed;
            _view = _profile.Current?.PartyHealingView ?? PartyHealingView.Party;
            if (_profile.Current is { } current) LoadShow(current.PartyFrameShow);
        }
        RebuildRows();
        RefreshFromPartySettings();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_sim is not null) ToggleSimulation();
        _pendingTimer?.Dispose();
        _ownRound?.Dispose();
        State.Members.CollectionChanged -= OnMembersChanged;
        foreach (PartyMember m in State.Members)
            m.PropertyChanged -= OnMemberPropertyChanged;
        State.PropertyChanged -= OnStatePropertyChanged;
        foreach (PartyFrameRowViewModel row in Rows) row.Dispose();
        if (_svc?.Player is { } player) player.PropertyChanged -= OnPlayerChanged;
        if (_svc?.Cast is { } cast) cast.OverrideChanged -= RefreshPending;
        if (_svc?.Diagnostics is { } diag) diag.Changed -= OnDiagnosticsChanged;
        if (_svc?.Settings is { } settings) settings.GlobalSettingsChanged -= OnLookChanged;
        if (_svc?.Tick is { } tick) tick.CombatTickElapsed -= OnRound;
        if (Healing is not null)
        {
            Healing.Edited -= RefreshHealingView;
            Healing.Dispose();
        }
        if (_svc?.Profiles is { } profiles) profiles.Changed -= RefreshHealingView;
        if (_profile is not null)
        {
            _profile.ProfileLoaded -= OnProfileLoaded;
            _profile.ProfileMutated -= OnProfileMutated;
            _profile.ProfileClosed -= OnProfileClosed;
        }
    }

    // ----- Tabs and the ☰ menu ---------------------------------------------------

    [RelayCommand]
    private void ShowView(PartyHealingView view)
    {
        View = view;
        if (view != PartyHealingView.Party) Guides.GuideActions.Report(Guides.GuideActions.PartyHealingTabShown);
        if (_profile?.Current is { } p && p.PartyHealingView != view)
        {
            p.PartyHealingView = view;
            _profile.Save();
        }
    }

    private void LoadShow(PartyFrameShow s)
    {
        _loadingShow = true;
        ShowRankChips = s.RankChips;
        ShowClassAndLevel = s.ClassAndLevel;
        ShowHpNumbers = s.HpNumbers;
        ShowManaBars = s.ManaBars;
        ShowManaNumbers = s.ManaNumbers;
        HpColourByHealLines = s.HpColourByHealLines;
        AnimateHits = s.AnimateHits;
        ShowHeldChip = s.HeldChip;
        ShowPoisonChip = s.PoisonChip;
        ShowDiseaseChip = s.DiseaseChip;
        ShowBlindChip = s.BlindChip;
        ShowConfusedChip = s.ConfusedChip;
        _loadingShow = false;
    }

    // Any ☰ toggle saves the whole set; a profile load sets them without saving back.
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_loadingShow || _profile?.Current is not { } p) return;
        if (e.PropertyName is not (nameof(ShowRankChips) or nameof(ShowClassAndLevel) or nameof(ShowHpNumbers)
            or nameof(ShowManaBars) or nameof(ShowManaNumbers) or nameof(HpColourByHealLines) or nameof(AnimateHits) or nameof(ShowHeldChip)
            or nameof(ShowPoisonChip) or nameof(ShowDiseaseChip) or nameof(ShowBlindChip) or nameof(ShowConfusedChip))) return;
        p.PartyFrameShow = new PartyFrameShow
        {
            RankChips = ShowRankChips, ClassAndLevel = ShowClassAndLevel, HpNumbers = ShowHpNumbers,
            ManaBars = ShowManaBars, ManaNumbers = ShowManaNumbers, HpColourByHealLines = HpColourByHealLines,
            AnimateHits = AnimateHits,
            HeldChip = ShowHeldChip, PoisonChip = ShowPoisonChip, DiseaseChip = ShowDiseaseChip,
            BlindChip = ShowBlindChip, ConfusedChip = ShowConfusedChip,
        };
        _profile.Save();
    }

    private void OnLookChanged(GlobalSettings g) => Palette = PartyFramePalette.From(g.PartyFrame);

    // ----- Rows ------------------------------------------------------------------

    private void RebuildRows()
    {
        foreach (PartyFrameRowViewModel row in Rows)
            if (!row.IsStandIn) row.Dispose();
        Rows.Clear();
        foreach (PartyMember m in State.Members)
        {
            PartyFrameRowViewModel row = new(m);
            if (_sim is not null) row.SetSimulated(true);
            Rows.Add(row);
        }
        if (_sim is not null && !State.Members.Any(m => !m.IsSelf))
        {
            if (_standIns.Count == 0) _standIns.AddRange(PartyHealingSimulation.StandIns(withSelf: State.Members.Count == 0));
            foreach (PartyFrameRowViewModel standIn in _standIns) Rows.Add(standIn);
        }
        OnPropertyChanged(nameof(HasRows));
        RefreshHealingView();
    }

    private void OnMembersChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
            foreach (object? o in e.OldItems)
                if (o is PartyMember m) m.PropertyChanged -= OnMemberPropertyChanged;
        if (e.NewItems is not null)
            foreach (object? o in e.NewItems)
                if (o is PartyMember m) m.PropertyChanged += OnMemberPropertyChanged;
        RebuildRows();
        OnPropertyChanged(nameof(HeaderText));
    }

    private void OnStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(HeaderText));
        if (e.PropertyName == nameof(PartyState.SelfIsLeader)) RefreshHealingView();
    }

    private void OnMemberPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PartyMember.HpPercent) or nameof(PartyMember.IsSelf) or nameof(PartyMember.Name))
            OnPropertyChanged(nameof(HeaderText));
        if (e.PropertyName is nameof(PartyMember.IsSelf) or nameof(PartyMember.Name))
            RefreshHealingView();
    }

    private void OnPlayerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(PlayerState.MaxHp) or nameof(PlayerState.MaxMa))) return;
        RefreshHealingView();
        Healing?.RefreshConversions();
    }

    private void OnProfileLoaded(CharacterProfile p)
    {
        View = p.PartyHealingView;
        LoadShow(p.PartyFrameShow);
        Healing?.Reload();
        RefreshFromPartySettings();
    }

    private void OnProfileMutated(CharacterProfile _) => RefreshFromPartySettings();

    private void OnProfileClosed()
    {
        LocalRank = PartyRank.Mid;
        Healing?.Reload();
        RefreshHealingView();
    }

    private void RefreshFromPartySettings()
    {
        LocalRank = ReadPartySettings().Rank;
        RefreshHealingView();
    }

    private PartySettings ReadPartySettings() => SettingsSection.Read<PartySettings>(_profile?.Current, "Party");

    private HealingSettings ReadHealing() => _svc?.Profiles?.ReadHealing() ?? new HealingSettings();

    // ----- Lines, chips and hover text ---------------------------------------------

    // Redraw what the healing setup decides on the frames: the lines and colour bands,
    // the clickable ailment chips, the hover text and the party heal chips.
    private void RefreshHealingView()
    {
        HealingSettings h = ReadHealing();
        PartySettings party = ReadPartySettings();
        int maxHp = _svc?.Player?.MaxHp ?? 0;
        double SelfLine(int value) => h.HpThresholdMode == ThresholdMode.Percentage ? value
            : maxHp > 0 ? value * 100.0 / maxHp : -1;
        double If(string? spell, double line) => string.IsNullOrWhiteSpace(spell) ? -1 : line;

        foreach (PartyFrameRowViewModel row in Rows)
        {
            if (row.IsSelf)
            {
                row.MinorBand = SelfLine(h.MinorHealCombatTrigger);
                row.MajorBand = SelfLine(h.MajorHealCombatTrigger);
                row.MinorLine = If(h.MinorHealSpell, row.MinorBand);
                row.MajorLine = If(h.MajorHealSpell, row.MajorBand);
                row.EmergencyLine = If(h.EmergencyHealSpell, SelfLine(h.EmergencyHealTrigger));
                row.WaitLine = -1;
            }
            else
            {
                row.MinorBand = h.MinorHealMemberThresholdPercent;
                row.MajorBand = h.MajorHealMemberThresholdPercent;
                row.MinorLine = If(h.MinorPartyHealSpell ?? h.MinorPartyHealAoeSpell, row.MinorBand);
                row.MajorLine = If(h.MajorPartyHealSpell ?? h.MajorPartyHealAoeSpell, row.MajorBand);
                row.EmergencyLine = -1;
                row.WaitLine = State.SelfIsLeader && party.WaitIfMemberBelowPercent > 0 ? party.WaitIfMemberBelowPercent : -1;
            }

            string who = row.IsSelf ? "you" : Given(row.Name);
            row.ClickTip = ClickTip(h, who);
            row.HeldCure = Blank(h.CureHoldsSpell);
            row.PoisonCure = Blank(h.CurePoisonSpell);
            row.DiseaseCure = Blank(h.CureDiseaseSpell) ?? Blank(h.CureMajorDiseaseSpell);
            row.BlindCure = Blank(h.CureBlindnessSpell);
            row.HeldTip = CureTip("HELD — held", row.HeldCure, "Cure holds", who);
            row.PoisonTip = CureTip("PSN — poisoned", row.PoisonCure, "Cure poison", who);
            row.DiseaseTip = Blank(h.CureDiseaseSpell) is { } minor && Blank(h.CureMajorDiseaseSpell) is { } major
                ? $"DIS — diseased. Click: cast {minor} (or {major} when the room's diseases need it) on {who} next"
                : CureTip("DIS — diseased", row.DiseaseCure, "Cure disease", who);
            row.BlindTip = CureTip("BLD — blinded", row.BlindCure, "Cure blindness", who);
        }
        MinorPartySpell = Blank(h.MinorPartyHealAoeSpell);
        MajorPartySpell = Blank(h.MajorPartyHealAoeSpell);
        OnPropertyChanged(nameof(ShowPartyChips));
        RefreshPending();
    }

    private static string ClickTip(HealingSettings h, string who)
    {
        List<string> parts = new();
        if (Blank(h.LeftClickSpell) is { } left) parts.Add($"Left click: {left} on {who}");
        if (Blank(h.RightClickSpell) is { } right) parts.Add($"Right click: {right} on {who}");
        return parts.Count > 0 ? string.Join(" · ", parts)
            : "Set Left click / Right click spells under Frame Click Healing on the Healing tab to heal by clicking a frame";
    }

    private static string CureTip(string what, string? spell, string slot, string who) => spell is not null
        ? $"{what}. Click: cast {spell} on {who} next"
        : $"{what}. No {slot} spell set (Healing tab → Cures), so clicking does nothing";

    private static string? Blank(string? spell) => string.IsNullOrWhiteSpace(spell) ? null : spell.Trim();

    private static string Given(string name)
    {
        int space = name.IndexOf(' ');
        return space >= 0 ? name[..space] : name;
    }

    // ----- Clicks ------------------------------------------------------------------

    // A left or right click on a frame: that click's spell on that member, next.
    public void ClickFrame(PartyFrameRowViewModel row, bool left)
    {
        ArgumentNullException.ThrowIfNull(row);
        HealingSettings h = ReadHealing();
        if (Blank(left ? h.LeftClickSpell : h.RightClickSpell) is not { } spell) return;
        Queue(row, spell, $"{spell} on {(row.IsSelf ? "us" : Given(row.Name))} ({(left ? "left" : "right")} click)", cures: null);
    }

    [RelayCommand]
    private void CureHeld(PartyFrameRowViewModel? row) => Cure(row, row?.HeldCure, "held");
    [RelayCommand]
    private void CurePoison(PartyFrameRowViewModel? row) => Cure(row, row?.PoisonCure, "poisoned");
    [RelayCommand]
    private void CureBlind(PartyFrameRowViewModel? row) => Cure(row, row?.BlindCure, "blinded");

    // DIS sends the disease cure the engine would pick for the room's diseases.
    [RelayCommand]
    private void CureDisease(PartyFrameRowViewModel? row)
    {
        if (row is null || row.DiseaseCure is null) return;
        string? spell = _sim is null && row.Member is { } m && _svc?.Cast is { } cast ? cast.DiseaseCureFor(m) : row.DiseaseCure;
        Cure(row, spell ?? row.DiseaseCure, "diseased");
    }

    private void Cure(PartyFrameRowViewModel? row, string? spell, string ailment)
    {
        if (row is null || spell is null) return;
        Queue(row, spell, $"{spell} on {(row.IsSelf ? "us" : Given(row.Name))} ({ailment})", cures: ailment);
    }

    [RelayCommand]
    private void PartyHeal(string? which)
    {
        string? spell = which == "major" ? MajorPartySpell : MinorPartySpell;
        if (spell is null) return;
        Queue(null, spell, $"{spell} on the party ({which ?? "minor"} party heal chip)", cures: null);
    }

    private void Queue(PartyFrameRowViewModel? row, string spell, string what, string? cures)
    {
        if (_sim is not null)
        {
            bool queued = _sim.ToggleClick(new SimulatedClick(row, spell, what, cures));
            _svc?.Log?.Debug(LogSource, $"Simulate: click cast {what} {(queued ? "queued" : "taken back")}");
            RefreshPending();
            return;
        }
        if (_svc?.Cast is not { } cast) return;
        string? target = row is null || row.IsSelf ? null : row.Name;
        cast.ToggleOverride(spell, target, what, cures is not null);
    }

    // Light what a click has waiting: the member's frame, or the party heal chip.
    private void RefreshPending()
    {
        string? spell = null, target = null, what = null;
        bool party = false;
        if (_sim?.PendingClick is { } click)
        {
            (spell, what) = (click.Spell, click.What);
            party = click.Target is null;
            target = click.Target?.Name;
            foreach (PartyFrameRowViewModel row in Rows)
                row.PendingText = !party && ReferenceEquals(row, click.Target) ? $"{click.Spell} next" : null;
        }
        else
        {
            if (_svc?.Cast?.PendingOverride is { } o)
            {
                (spell, target, what) = (o.Spell, o.Target, o.What);
                party = o.Target is null && (Same(o.Spell, MinorPartySpell) || Same(o.Spell, MajorPartySpell));
            }
            foreach (PartyFrameRowViewModel row in Rows)
            {
                bool mine = spell is not null && !party
                    && (target is null ? row.IsSelf : string.Equals(Given(row.Name), target, StringComparison.OrdinalIgnoreCase));
                row.PendingText = mine ? $"{spell} next" : null;
            }
        }
        MinorPartyPending = party && Same(spell, MinorPartySpell);
        MajorPartyPending = party && Same(spell, MajorPartySpell);
        PendingText = what is null ? null : $"Next cast: {what} — click again to take it back";

        // A click can lapse without the director saying so until its next pass:
        // re-read while one waits so the frame stops showing it.
        _pendingTimer?.Dispose();
        _pendingTimer = what is not null && _sim is null && _svc is not null ? _svc.Arm(PendingRefresh, RefreshPending) : null;
    }

    private static bool Same(string? a, string? b) => a is not null && b is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    // ----- Simulate ------------------------------------------------------------------

    [RelayCommand]
    private void ToggleSimulation()
    {
        if (_sim is null)
        {
            _sim = new PartyHealingSimulation(Environment.TickCount);
            _svc?.Log?.Info(LogSource, "Party & Healing simulation started (made-up hits and heals; nothing is sent or saved)");
            ArmOwnRound();
        }
        else
        {
            _sim = null;
            _standIns.Clear();
            _ownRound?.Dispose();
            _ownRound = null;
            _svc?.Log?.Info(LogSource, "Party & Healing simulation ended");
        }
        Simulating = _sim is not null;
        RebuildRows();
    }

    partial void OnSimulatingChanged(bool value) => OnPropertyChanged(nameof(SimulateText));

    private void OnRound()
    {
        if (_sim is null) return;
        PlaySimulatedRound();
    }

    // Offline (no rounds coming from the game) the simulation keeps its own round.
    private void ArmOwnRound()
    {
        _ownRound?.Dispose();
        if (_sim is null || _svc is null) return;
        TimeSpan round = _svc.Tick?.RoundLength ?? TimeSpan.FromSeconds(5);
        _ownRound = _svc.Arm(round + OwnRoundSlack, PlaySimulatedRound);
    }

    public void PlaySimulatedRound()
    {
        if (_sim is null) return;
        foreach (string e in _sim.PlayRound(Rows, ReadHealing()))
            _svc?.Log?.Debug(LogSource, "Simulate: " + e);
        OnPropertyChanged(nameof(HeaderText));
        RefreshPending();
        ArmOwnRound();
    }

    private void OnDiagnosticsChanged()
    {
        OnPropertyChanged(nameof(ShowSimulate));
        if (!ShowSimulate && _sim is not null) ToggleSimulation();
    }

    // ----- Uninvite --------------------------------------------------------------------

    // Sends uninvite X when we lead: kicks a follower, or withdraws a pending invite
    // (PartyManager makes us leader the moment our invite echoes).
    [RelayCommand]
    private void Uninvite(PartyMember? member)
    {
        if (member is null) return;
        if (string.IsNullOrEmpty(member.Name)) return;
        if (!State.SelfIsLeader) return;
        if (_wireSender is null) return;
        // MajorMUD addresses other players by GIVEN name only.
        byte[] bytes = System.Text.Encoding.Latin1.GetBytes($"uninvite {Given(member.Name)}\r");
        _wireSender(bytes);
    }
}
