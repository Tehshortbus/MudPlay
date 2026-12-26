using System.Collections.Generic;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Views.Settings;

namespace MudPlay.ViewModels.Settings;

// "Party" tab — bespoke layout. Knobs that map onto live services (what sends
// par, auto-invite reconnecting member, reset statistics on loop start). Party
// healing is set in the Party & Healing window (HealingSettings). Party buffs, and when each may cast, live in the Buff Watchdog
// (CharacterProfile.PartyBuffs), not here. Persists per character as the "Party"
// entry in CharacterProfile.Settings.
public sealed partial class PartySectionViewModel : SettingsSectionViewModel
{
    private const string TabKey = "Party";

    private readonly ProfileService _profile;
    private bool _suppressDirty;
    private bool _dirty;

    public override string Id => "party";
    public override string Title => "Party";
    public override bool IsDirty => _dirty;

    // True when a profile is loaded — editor is hidden otherwise.
    public bool HasProfile => _profile.Current is not null;

    protected override Control BuildView() => new PartySectionView { DataContext = this };

    public override IEnumerable<string> SearchableLabels => new[]
    {
        "Party", "Rank", "Front", "Mid", "Back",
        "Help leader open doors",
        "Auto-invite", "Auto-Exp-Reset", "par frequency", "par poll", "Send par",
        "after each combat round", "combat I only witness", "unknown damage",
        "Wait for members", "Max monsters",
        "@panic", "panic", "Use @panic while leading", "Ignore @panics",
    };

    // ----- Wired knobs -----

    // What sends par — any mix of the three boxes, or none.
    [ObservableProperty] private bool _parPollOnTimer = true;
    // The timed par's cadence in seconds; range 1..60. Default 5.
    [ObservableProperty] private int _parPollFrequencySec = 5;
    [ObservableProperty] private bool _parPollAfterCombatRound;
    // Sub-option of the box above: rounds we only witnessed count too.
    [ObservableProperty] private bool _parPollIncludeWitnessedRounds;
    [ObservableProperty] private bool _parPollOnUnknownDamage;

    [ObservableProperty] private bool _autoInviteReconnecting = true;

    [ObservableProperty] private bool _resetStatisticsOnLoopStart = true;

    // Rank radio bound as three mutually-exclusive booleans (matches the
    // existing AXAML RadioButton pattern).
    [ObservableProperty] private bool _rankFront;
    [ObservableProperty] private bool _rankMid = true;
    [ObservableProperty] private bool _rankBack;

    // ----- @join nag escalation -----
    // Delay after the initial invite before the first @join. Range 1..60.
    [ObservableProperty] private int _joinNagInitialDelaySec = 5;
    // Cadence for subsequent @join resends. Range 1..60.
    [ObservableProperty] private int _joinNagFrequencySec = 10;
    // Hard cap on the total nag window. Range 5..600.
    [ObservableProperty] private int _joinNagMaxTotalSec = 55;
    // Master enable for the @join follow-up nag. Default on.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NagInitialDelayEditable))]
    private bool _sendJoinToInvited = true;
    // Master enable for the on-join @health round-trip nag. Default on.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NagInitialDelayEditable))]
    private bool _sendHealthToMembers = true;
    // Master enable for the once-a-day @level + @version party stats probe. Default on.
    [ObservableProperty] private bool _probeStatsOnPartyJoin = true;

    // The shared initial-delay spinner (in Options, next to the @join toggle)
    // edits the value both nag flows use, so it's editable whenever either nag
    // is enabled.
    public bool NagInitialDelayEditable => SendJoinToInvited || SendHealthToMembers;

    // ----- "If leading, wait only" — disconnect grace window in seconds.
    //       Single field; UI uses one NumericUpDown with Increment=10
    //       and free-text entry for non-multiples of 10. Default 90.
    [ObservableProperty] private int _ifLeadingWaitTotalSec = 90;

    // ----- "Return distance" — leader-side recovery reach in BFS room-hops.
    //       The farthest we'll walk to re-collect a returning member before
    //       declining via @forget. 1..500; default 30.
    [ObservableProperty] private int _returnDistanceRooms = 30;

    // ----- "If leading, accept @comeback for up to" (minutes). 0..60; default 2.
    [ObservableProperty] private int _acceptComebackMinutes = 2;

    // ----- Capacity (consumed by CombatManager) ----------------------
    // Party-scoped max-monsters cap; overrides the Combat-tab upper bound while
    // in an active party. 1..20.
    [ObservableProperty] private int _maxMonstersWhenPartying = 20;

    // ----- Vitals gate (consumed by PartyVitalsWatcher) --------------
    // Hold the party action loop while any other member's HP% is below this
    // value. 0 disables. 0..100.
    [ObservableProperty] private int _waitIfMemberBelowPercent;

    // ----- Leader behaviour (consumed by PartyEssentialHandlers) -----
    // When leading, drop incoming @wait broadcasts so the leader's automation
    // keeps running.
    [ObservableProperty] private bool _ignoreWaitWhenLeading;

    // Pitch in when the party leader fails to bash a door we can see — bashes /
    // picks the same door per the Other-tab preference. Consumed by
    // LeaderDoorAssistManager.
    [ObservableProperty] private bool _helpLeaderOpenDoors;

    // ----- @panic (MegaMUD parity) -----------------------------------
    // Leader-side send: broadcast "@panic" on say when our emergency-hangup floor
    // is crossed while leading. Read by HealthManager. Default off.
    [ObservableProperty] private bool _usePanicWhileLeading;
    // Receive-side: ignore partymates' "@panic" instead of bailing with them.
    // Read by PanicResponder. Default off (we bail by default, MegaMUD parity).
    [ObservableProperty] private bool _ignorePanics;

    public PartySectionViewModel()
        : this(AppServices.Current.Profile) { }

    public PartySectionViewModel(ProfileService profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        _profile = profile;
        _profile.ProfileLoaded += OnProfileChanged;
        _profile.ProfileClosed += OnProfileClosedExternally;
        OnDispose(() =>
        {
            _profile.ProfileLoaded -= OnProfileChanged;
            _profile.ProfileClosed -= OnProfileClosedExternally;
        });
        _suppressDirty = true;
        LoadFromProfile();
        _suppressDirty = false;
    }

    public override void Apply()
    {
        Write();
        ClearDirty();
    }

    // The Party section from the current boxes.
    private PartySettings BuildDto() => new()
    {
        ParPollOnTimer           = ParPollOnTimer,
        ParPollFrequencySec      = Math.Clamp(ParPollFrequencySec, 1, 60),
        ParPollAfterCombatRound  = ParPollAfterCombatRound,
        ParPollIncludeWitnessedRounds = ParPollIncludeWitnessedRounds,
        ParPollOnUnknownDamage   = ParPollOnUnknownDamage,
        AutoInviteReconnecting   = AutoInviteReconnecting,
        ResetStatisticsOnLoopStart = ResetStatisticsOnLoopStart,
        Rank = RankFront ? PartyRank.Front
             : RankBack  ? PartyRank.Back
             : PartyRank.Mid,
        JoinNagInitialDelaySec   = Math.Clamp(JoinNagInitialDelaySec, 1, 60),
        JoinNagFrequencySec      = Math.Clamp(JoinNagFrequencySec,    1, 60),
        JoinNagMaxTotalSec       = Math.Clamp(JoinNagMaxTotalSec,     5, 600),
        SendJoinToInvited        = SendJoinToInvited,
        SendHealthToMembers      = SendHealthToMembers,
        ProbeStatsOnPartyJoin    = ProbeStatsOnPartyJoin,
        IfLeadingWaitTotalSec    = Math.Clamp(IfLeadingWaitTotalSec,  0, 3600),
        ReturnDistanceRooms      = Math.Clamp(ReturnDistanceRooms,    1, 500),
        AcceptComebackMinutes    = Math.Clamp(AcceptComebackMinutes,  0, 60),

        MaxMonstersWhenPartying = Math.Clamp(MaxMonstersWhenPartying, 1, 20),
        WaitIfMemberBelowPercent = Math.Clamp(WaitIfMemberBelowPercent, 0, 100),
        IgnoreWaitWhenLeading  = IgnoreWaitWhenLeading,
        HelpLeaderOpenDoors    = HelpLeaderOpenDoors,
        UsePanicWhileLeading   = UsePanicWhileLeading,
        IgnorePanics           = IgnorePanics,
    };

    private void Write()
    {
        if (_profile.Current is not { } profile) return;

        PartySettings dto = BuildDto();

        profile.Settings ??= new();
        profile.Settings[TabKey] = SettingsSection.ToElement(dto);
        _profile.Save();
        _profile.NotifyMutated();

        // Push to live services so the user's edit takes effect without
        // requiring a profile-reload.
        ApplyToServices(dto);
    }

    public override void Discard()
    {
        _suppressDirty = true;
        LoadFromProfile();
        _suppressDirty = false;
        ClearDirty();
    }

    private void OnProfileChanged(CharacterProfile _) => ReloadAfterProfileSwap();
    private void OnProfileClosedExternally() => ReloadAfterProfileSwap();

    private void ReloadAfterProfileSwap()
    {
        _suppressDirty = true;
        LoadFromProfile();
        _suppressDirty = false;
        ClearDirty();
        OnPropertyChanged(nameof(HasProfile));
    }

    private void LoadFromProfile()
    {
        PartySettings dto = ReadOrDefault();
        ParPollOnTimer             = dto.ParPollOnTimer;
        ParPollFrequencySec        = dto.ParPollFrequencySec;
        ParPollAfterCombatRound    = dto.ParPollAfterCombatRound;
        ParPollIncludeWitnessedRounds = dto.ParPollIncludeWitnessedRounds;
        ParPollOnUnknownDamage     = dto.ParPollOnUnknownDamage;
        AutoInviteReconnecting     = dto.AutoInviteReconnecting;
        ResetStatisticsOnLoopStart = dto.ResetStatisticsOnLoopStart;
        RankFront = dto.Rank == PartyRank.Front;
        RankMid   = dto.Rank == PartyRank.Mid;
        RankBack  = dto.Rank == PartyRank.Back;
        JoinNagInitialDelaySec     = dto.JoinNagInitialDelaySec;
        JoinNagFrequencySec        = dto.JoinNagFrequencySec;
        JoinNagMaxTotalSec         = dto.JoinNagMaxTotalSec;
        SendJoinToInvited          = dto.SendJoinToInvited;
        SendHealthToMembers        = dto.SendHealthToMembers;
        ProbeStatsOnPartyJoin      = dto.ProbeStatsOnPartyJoin;
        IfLeadingWaitTotalSec      = dto.IfLeadingWaitTotalSec;
        ReturnDistanceRooms        = dto.ReturnDistanceRooms;
        AcceptComebackMinutes      = dto.AcceptComebackMinutes;

        MaxMonstersWhenPartying = dto.MaxMonstersWhenPartying;
        WaitIfMemberBelowPercent = dto.WaitIfMemberBelowPercent;
        IgnoreWaitWhenLeading  = dto.IgnoreWaitWhenLeading;
        HelpLeaderOpenDoors    = dto.HelpLeaderOpenDoors;
        UsePanicWhileLeading   = dto.UsePanicWhileLeading;
        IgnorePanics           = dto.IgnorePanics;

        // Mirror loaded settings into the live services so they reflect
        // the profile from first connection, not just after the user
        // visits this tab and clicks Apply.
        ApplyToServices(dto);
    }

    private PartySettings ReadOrDefault() => SettingsSection.Read<PartySettings>(_profile.Current, TabKey);

    private static void ApplyToServices(PartySettings dto)
    {
        AppServices svcs = AppServices.Current;
        svcs.PartyPoller.ApplyParSettings(dto);
        svcs.Party.AutoInviteEnabled = dto.AutoInviteReconnecting;
        svcs.Party.LocalRankPreference = dto.Rank;
        svcs.PartyBroadcaster.AutoExpResetEnabled = dto.ResetStatisticsOnLoopStart;
        // Shared nag cadence feeds both the @join loop (AutoPartyManager)
        // and the on-join @health retry (PartyPoller). Mirror the canonical
        // push in AppServices.ApplyPartyFromActiveProfile so a Settings
        // Save takes effect live without waiting for a profile reload.
        TimeSpan nagInitial = TimeSpan.FromSeconds(Math.Clamp(dto.JoinNagInitialDelaySec, 1, 60));
        TimeSpan nagFreq    = TimeSpan.FromSeconds(Math.Clamp(dto.JoinNagFrequencySec,    1, 60));
        TimeSpan nagMax     = TimeSpan.FromSeconds(Math.Clamp(dto.JoinNagMaxTotalSec,     5, 600));
        svcs.AutoParty.JoinNagInitialDelay = nagInitial;
        svcs.AutoParty.JoinNagFrequency    = nagFreq;
        svcs.AutoParty.JoinNagMaxTotal     = nagMax;
        svcs.AutoParty.JoinNagEnabled      = dto.SendJoinToInvited;
        svcs.PartyPoller.HealthNagInitialDelay = nagInitial;
        svcs.PartyPoller.HealthNagFrequency    = nagFreq;
        svcs.PartyPoller.HealthNagMaxTotal     = nagMax;
        svcs.PartyPoller.HealthNagEnabled      = dto.SendHealthToMembers;
        svcs.PartyProbe.Enabled                = dto.ProbeStatsOnPartyJoin;
        svcs.Party.DisconnectGraceWindow   = TimeSpan.FromSeconds(Math.Clamp(dto.IfLeadingWaitTotalSec,  0, 3600));
        svcs.PartyComeback.ReturnDistanceRooms = Math.Clamp(dto.ReturnDistanceRooms, 1, 500);
        svcs.ApplyComebackWindow(dto.AcceptComebackMinutes);
    }

    // ----- IsDirty plumbing -----

    private void ClearDirty()
    {
        _dirty = false;
        OnPropertyChanged(nameof(IsDirty));
    }

    partial void OnParPollOnTimerChanged(bool value)            => MarkDirty();
    partial void OnParPollFrequencySecChanged(int value)        => MarkDirty();
    partial void OnParPollAfterCombatRoundChanged(bool value)   => MarkDirty();
    partial void OnParPollIncludeWitnessedRoundsChanged(bool value) => MarkDirty();
    partial void OnParPollOnUnknownDamageChanged(bool value)    => MarkDirty();
    partial void OnAutoInviteReconnectingChanged(bool value)    => MarkDirty();
    partial void OnResetStatisticsOnLoopStartChanged(bool value)=> MarkDirty();
    partial void OnRankFrontChanged(bool value)                 => MarkDirty();
    partial void OnRankMidChanged(bool value)                   => MarkDirty();
    partial void OnRankBackChanged(bool value)                  => MarkDirty();
    partial void OnJoinNagInitialDelaySecChanged(int value)     => MarkDirty();
    partial void OnJoinNagFrequencySecChanged(int value)        => MarkDirty();
    partial void OnJoinNagMaxTotalSecChanged(int value)         => MarkDirty();
    partial void OnSendJoinToInvitedChanged(bool value)         => MarkDirty();
    partial void OnSendHealthToMembersChanged(bool value)       => MarkDirty();
    partial void OnProbeStatsOnPartyJoinChanged(bool value)     => MarkDirty();
    partial void OnIfLeadingWaitTotalSecChanged(int value)      => MarkDirty();
    partial void OnReturnDistanceRoomsChanged(int value)        => MarkDirty();
    partial void OnAcceptComebackMinutesChanged(int value)      => MarkDirty();
    partial void OnMaxMonstersWhenPartyingChanged(int value)    => MarkDirty();
    partial void OnWaitIfMemberBelowPercentChanged(int value)   => MarkDirty();
    partial void OnIgnoreWaitWhenLeadingChanged(bool value)     => MarkDirty();
    partial void OnHelpLeaderOpenDoorsChanged(bool value)       => MarkDirty();
    partial void OnUsePanicWhileLeadingChanged(bool value)      => MarkDirty();
    partial void OnIgnorePanicsChanged(bool value)              => MarkDirty();

    private void MarkDirty()
    {
        if (_suppressDirty) return;
        if (_dirty) return;
        _dirty = true;
        OnPropertyChanged(nameof(IsDirty));
    }
}
