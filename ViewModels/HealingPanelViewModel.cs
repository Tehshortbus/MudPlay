using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Combat;
using MudPlay.Game.Spells;
using MudPlay.Models.Profile;
using MudPlay.ViewModels.Settings;

namespace MudPlay.ViewModels;

// Every heal and cure setting, shown by the Party & Healing window's Healing tab and
// by Settings → Healing alike, so the two always offer the same things. Where an edit
// goes is the IHealingEditor's: the Party & Healing window's (CombatProfileManager)
// sends it to the live Healing section and the active combat profile at once, after
// a short pause so a typed spell or a held spinner saves once rather than per
// keystroke (closing the window or switching profile sends what is waiting first);
// the Settings window's stages it for its OK. The chips pick the combat profile
// shown, and each group's "in profile" box takes it in or out of combat profiles.
public sealed partial class HealingPanelViewModel : ObservableObject, IDisposable
{
    public static readonly TimeSpan EditPause = TimeSpan.FromMilliseconds(600);

    private readonly IHealingEditor _profiles;
    private readonly SpellbookState? _spellbook;
    private readonly Func<TimeSpan, Action, IDisposable> _arm;
    private readonly Func<(int Max, bool FromDefaultSet)> _previewHp;
    private readonly Func<(int Max, bool FromDefaultSet)> _previewMa;
    private readonly Func<string, int?> _spellDurationSec;
    private readonly List<(CombatProfileGroup? Group, string What, Action<HealingSettings> Edit)> _pending = new();
    private IDisposable? _pendingTimer;
    private bool _loading;

    // Raised after waiting edits go out, so the frames redraw their lines.
    public event Action? Edited;

    public HealingPanelViewModel(IHealingEditor profiles, SpellbookState? spellbook,
        Func<TimeSpan, Action, IDisposable> arm,
        Func<(int Max, bool FromDefaultSet)>? previewHp = null, Func<(int Max, bool FromDefaultSet)>? previewMa = null,
        Func<string, int?>? spellDurationSec = null)
    {
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _spellbook = spellbook;
        _arm = arm ?? throw new ArgumentNullException(nameof(arm));
        _previewHp = previewHp ?? (() => (0, false));
        _previewMa = previewMa ?? (() => (0, false));
        _spellDurationSec = spellDurationSec ?? (_ => null);

        const CombatProfileGroup self = CombatProfileGroup.SelfHealing;
        const CombatProfileGroup party = CombatProfileGroup.PartyHealing;
        const CombatProfileGroup click = CombatProfileGroup.FrameClickHealing;
        MinorHeal = Slot("Minor heal", "Your cheap self-heal, cast when your HP is under Minor heal below (and under Heal while resting if below when you rest).", true, self, (h, v) => h.MinorHealSpell = v);
        MajorHeal = Slot("Major heal", "Your big self-heal, cast when your HP is under Major heal below.", true, self, (h, v) => h.MajorHealSpell = v);
        EmergencyHeal = Slot("Emergency heal", "The last-resort save, cast ahead of everything when your HP is under Emergency below.", true, self, (h, v) => h.EmergencyHealSpell = v);
        MinorHot = Slot("Minor heal over time", "A heal over time on you, cast ahead of the minor heal when your HP is under its own line, then not again until its cooldown has run. While it runs (or a Major heal over time does), the minor heal tops you up.", true, self, (h, v) => h.HpRegenSpell = v);
        MajorHot = Slot("Major heal over time", "A heal over time on you, cast ahead of the major heal when your HP is under its own line, then not again until its cooldown has run. While it runs, the major heal tops you up.", true, self, (h, v) => h.MajorHealOverTimeSpell = v);
        MinorParty = Slot("Minor heal", "Single-target heal for a member under Minor heal a member below.", false, party, (h, v) => h.MinorPartyHealSpell = v);
        MinorPartyAoe = Slot("Minor party heal", "Whole-party heal, used instead when enough members are under the minor line.", false, party, (h, v) => h.MinorPartyHealAoeSpell = v);
        MajorParty = Slot("Major heal", "Single-target heal for a member under Major heal a member below.", false, party, (h, v) => h.MajorPartyHealSpell = v);
        MajorPartyAoe = Slot("Major party heal", "Whole-party heal, used instead when enough members are under the major line.", false, party, (h, v) => h.MajorPartyHealAoeSpell = v);
        MinorPartyHot = Slot("Minor heal over time", "A heal over time on the lowest member under its line, cast ahead of the minor heal, then not on them again until its cooldown has run.", false, party, (h, v) => h.PartyHealOverTimeSpell = v);
        MinorPartyHotAoe = Slot("Minor party heal over time", "A whole-party heal over time, cast ahead of the minor heals when enough members are under its line, then not again until its cooldown has run. Never cast where it would strip a running Major heal over time.", false, party, (h, v) => h.MinorPartyHealOverTimeAoeSpell = v);
        MajorPartyHot = Slot("Major heal over time", "A heal over time on the lowest member under its line, cast ahead of the major heal, then not on them again until its cooldown has run.", false, party, (h, v) => h.MajorPartyHealOverTimeSpell = v);
        MajorPartyHotAoe = Slot("Major party heal over time", "A whole-party heal over time, cast ahead of the major heals when enough members are under its line, then not again until its cooldown has run.", false, party, (h, v) => h.MajorPartyHealOverTimeAoeSpell = v);
        LeftClick = Slot("Left click", "Left-clicking a member's frame makes this spell on them the next between-round cast. Blank: a left click does nothing.", false, click, (h, v) => h.LeftClickSpell = v);
        RightClick = Slot("Right click", "Right-clicking a member's frame makes this spell on them the next between-round cast. Blank: a right click does nothing.", false, click, (h, v) => h.RightClickSpell = v);
        CureHolds = Slot("Cure holds", "Frees you or a member who is held. Clicking a HELD chip casts it at once.", false, null, (h, v) => h.CureHoldsSpell = v);
        CurePoison = Slot("Cure poison", "Cures poison on you or a member. Clicking a PSN chip casts it at once.", false, null, (h, v) => h.CurePoisonSpell = v);
        CureDisease = Slot("Cure disease", "Cures disease. With Cure major disease set too, the one that cures the diseases in the room is picked.", false, null, (h, v) => h.CureDiseaseSpell = v);
        CureMajorDisease = Slot("Cure major disease", "The stronger disease cure, picked when Cure disease can't cure what's in the room. Uses Cure disease's after-combat box.", false, null, (h, v) => h.CureMajorDiseaseSpell = v);
        CureBlindness = Slot("Cure blindness", "Cures blindness on you or a member. Clicking a BLD chip casts it at once.", false, null, (h, v) => h.CureBlindnessSpell = v);
        _slots = new[] { MinorHeal, MajorHeal, EmergencyHeal, MinorHot, MajorHot, MinorParty, MinorPartyAoe, MajorParty, MajorPartyAoe,
            MinorPartyHot, MinorPartyHotAoe, MajorPartyHot, MajorPartyHotAoe, LeftClick, RightClick, CureHolds, CurePoison, CureDisease, CureMajorDisease, CureBlindness };

        Func<int, string> hpConverted = v => Converted(v, _previewHp(), HpModePercentage);
        Func<int, string> percent = _ => "%";
        MinorHotRow = Row(MinorHot, self, () => MinorHealCombatTrigger, hpConverted,
            (h, v) => h.MinorHealOverTimeTrigger = v, (h, v) => h.MinorHealOverTimeCooldownSec = v);
        MajorHotRow = Row(MajorHot, self, () => MajorHealCombatTrigger, hpConverted,
            (h, v) => h.MajorHealOverTimeTrigger = v, (h, v) => h.MajorHealOverTimeCooldownSec = v);
        MinorPartyHotRow = Row(MinorPartyHot, party, () => MinorHealMemberThresholdPercent, percent,
            (h, v) => h.MinorPartyHealOverTimeMemberPercent = v, (h, v) => h.MinorPartyHealOverTimeCooldownSec = v);
        MinorPartyHotAoeRow = Row(MinorPartyHotAoe, party, () => MinorHealMemberThresholdPercent, percent,
            (h, v) => h.MinorPartyHealOverTimeAoeMemberPercent = v, (h, v) => h.MinorPartyHealOverTimeAoeCooldownSec = v);
        MajorPartyHotRow = Row(MajorPartyHot, party, () => MajorHealMemberThresholdPercent, percent,
            (h, v) => h.MajorPartyHealOverTimeMemberPercent = v, (h, v) => h.MajorPartyHealOverTimeCooldownSec = v);
        MajorPartyHotAoeRow = Row(MajorPartyHotAoe, party, () => MajorHealMemberThresholdPercent, percent,
            (h, v) => h.MajorPartyHealOverTimeAoeMemberPercent = v, (h, v) => h.MajorPartyHealOverTimeAoeCooldownSec = v);

        _profiles.Changed += OnProfilesChanged;
        if (_spellbook is not null) _spellbook.Changed += OnSpellbookChanged;
        Load();
    }

    private readonly HealSpellSlotViewModel[] _slots;

    public HealSpellSlotViewModel MinorHeal { get; }
    public HealSpellSlotViewModel MajorHeal { get; }
    public HealSpellSlotViewModel EmergencyHeal { get; }
    public HealSpellSlotViewModel MinorHot { get; }
    public HealSpellSlotViewModel MajorHot { get; }
    public HealSpellSlotViewModel MinorParty { get; }
    public HealSpellSlotViewModel MinorPartyAoe { get; }
    public HealSpellSlotViewModel MajorParty { get; }
    public HealSpellSlotViewModel MajorPartyAoe { get; }
    public HealSpellSlotViewModel MinorPartyHot { get; }
    public HealSpellSlotViewModel MinorPartyHotAoe { get; }
    public HealSpellSlotViewModel MajorPartyHot { get; }
    public HealSpellSlotViewModel MajorPartyHotAoe { get; }
    public HealSpellSlotViewModel LeftClick { get; }

    // The heal over time rows: the slot above with its own line and cooldown.
    public HealOverTimeSlotViewModel MinorHotRow { get; }
    public HealOverTimeSlotViewModel MajorHotRow { get; }
    public HealOverTimeSlotViewModel MinorPartyHotRow { get; }
    public HealOverTimeSlotViewModel MinorPartyHotAoeRow { get; }
    public HealOverTimeSlotViewModel MajorPartyHotRow { get; }
    public HealOverTimeSlotViewModel MajorPartyHotAoeRow { get; }
    public HealSpellSlotViewModel RightClick { get; }
    public HealSpellSlotViewModel CureHolds { get; }
    public HealSpellSlotViewModel CurePoison { get; }
    public HealSpellSlotViewModel CureDisease { get; }
    public HealSpellSlotViewModel CureMajorDisease { get; }
    public HealSpellSlotViewModel CureBlindness { get; }

    public IReadOnlyList<HealRequestChannel> RequestHealChannels { get; } = Enum.GetValues<HealRequestChannel>();

    // ----- Combat profile chips ----------------------------------------------

    public ObservableCollection<HealingProfileChip> ProfileChips { get; } = new();
    public bool HasProfiles => ProfileChips.Count > 0;
    public string ActiveProfileText => _profiles.ActiveIndex is var i && i >= 0 && i < _profiles.Profiles.Count
        ? $"Editing combat profile {_profiles.Profiles[i].Name}" : "No combat profile";

    // A group kept per combat profile is tinted the active profile's colour and named,
    // as the Settings tabs mark theirs.
    public string ActiveProfileLabel => _profiles.ActiveIndex is var i && i >= 0 && i < _profiles.Profiles.Count
        ? $"Combat profile: {(string.IsNullOrWhiteSpace(_profiles.Profiles[i].Name) ? $"Profile {i + 1}" : _profiles.Profiles[i].Name.Trim())}"
        : string.Empty;
    public Avalonia.Media.IBrush ActiveProfileAccentBrush => CombatProfilePalette.SolidBrush(_profiles.ActiveIndex + 1);
    public Avalonia.Media.IBrush ActiveProfileAccentSoftBrush => CombatProfilePalette.SoftBrush(_profiles.ActiveIndex + 1);

    // Settings → Health + Healing shows its own combat profile chips instead.
    public bool ShowsProfileChips { get; init; } = true;

    [RelayCommand]
    private void PickProfile(HealingProfileChip? chip)
    {
        if (chip is null || chip.IsActive) return;
        FlushPendingEdits();
        _profiles.SwitchTo(chip.Index);
    }

    [ObservableProperty] private bool _selfInProfile;
    [ObservableProperty] private bool _partyInProfile;
    [ObservableProperty] private bool _clickInProfile;

    partial void OnSelfInProfileChanged(bool value) => SetInProfile(CombatProfileGroup.SelfHealing, value);
    partial void OnPartyInProfileChanged(bool value) => SetInProfile(CombatProfileGroup.PartyHealing, value);
    partial void OnClickInProfileChanged(bool value) => SetInProfile(CombatProfileGroup.FrameClickHealing, value);

    private void SetInProfile(CombatProfileGroup group, bool inProfile)
    {
        if (_loading) return;
        FlushPendingEdits();
        _profiles.SetShared(group, !inProfile);
    }

    // ----- Healing yourself ----------------------------------------------------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HpThresholdMax), nameof(HpUnit), nameof(HpModeValue))]
    private bool _hpModePercentage = true;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MaThresholdMax), nameof(MaUnit), nameof(MaModeValue))]
    private bool _maModePercentage = true;

    // The "values" radio buttons: the other side of each % switch.
    public bool HpModeValue { get => !HpModePercentage; set => HpModePercentage = !value; }
    public bool MaModeValue { get => !MaModePercentage; set => MaModePercentage = !value; }

    public decimal HpThresholdMax => HpModePercentage ? 100 : 100_000;
    public decimal MaThresholdMax => MaModePercentage ? 100 : 100_000;
    public string HpUnit => HpModePercentage ? "%" : "HP";
    public string MaUnit => MaModePercentage ? "%" : "mana";

    [ObservableProperty] private int _healRestTrigger;
    [ObservableProperty] private int _minorHealCombatTrigger;
    [ObservableProperty] private int _majorHealCombatTrigger;
    [ObservableProperty] private int _emergencyHealTrigger;
    [ObservableProperty] private int _healIfAboveMaResting;

    // What each value means in the other unit ("120/200 (live)" or "60% (live)").
    public string HealRestConverted => Converted(HealRestTrigger, _previewHp(), HpModePercentage);
    public string MinorHealConverted => Converted(MinorHealCombatTrigger, _previewHp(), HpModePercentage);
    public string MajorHealConverted => Converted(MajorHealCombatTrigger, _previewHp(), HpModePercentage);
    public string EmergencyHealConverted => Converted(EmergencyHealTrigger, _previewHp(), HpModePercentage);
    public string ManaRestingConverted => Converted(HealIfAboveMaResting, _previewMa(), MaModePercentage);

    private static string Converted(int value, (int Max, bool FromDefaultSet) basis, bool percentage) =>
        HealthSectionViewModel.FormatConversion(value, basis, percentage);

    // The live max HP / mana changed: the conversions follow.
    public void RefreshConversions()
    {
        OnPropertyChanged(nameof(HealRestConverted));
        OnPropertyChanged(nameof(MinorHealConverted));
        OnPropertyChanged(nameof(MajorHealConverted));
        OnPropertyChanged(nameof(EmergencyHealConverted));
        OnPropertyChanged(nameof(ManaRestingConverted));
        MinorHotRow.RefreshLine();
        MajorHotRow.RefreshLine();
    }

    partial void OnHpModePercentageChanged(bool value)
    {
        RefreshConversions();
        Stage(CombatProfileGroup.SelfHealing, "HP thresholds as " + (value ? "%" : "values"),
            h => h.HpThresholdMode = value ? ThresholdMode.Percentage : ThresholdMode.Absolute);
        if (value && !_loading)
        {
            HealRestTrigger = Math.Min(HealRestTrigger, 100);
            MinorHealCombatTrigger = Math.Min(MinorHealCombatTrigger, 100);
            MajorHealCombatTrigger = Math.Min(MajorHealCombatTrigger, 100);
            EmergencyHealTrigger = Math.Min(EmergencyHealTrigger, 100);
            MinorHotRow.ClampToPercent();
            MajorHotRow.ClampToPercent();
        }
    }

    partial void OnMaModePercentageChanged(bool value)
    {
        RefreshConversions();
        Stage(CombatProfileGroup.SelfHealing, "mana floor as " + (value ? "%" : "values"),
            h => h.MaThresholdMode = value ? ThresholdMode.Percentage : ThresholdMode.Absolute);
        if (value && !_loading)
        {
            HealIfAboveMaResting = Math.Min(HealIfAboveMaResting, 100);
        }
    }

    partial void OnHealRestTriggerChanged(int value)
    {
        OnPropertyChanged(nameof(HealRestConverted));
        Stage(CombatProfileGroup.SelfHealing, $"heal while resting if below {value}", h => h.HealRestTrigger = value);
    }
    partial void OnMinorHealCombatTriggerChanged(int value)
    {
        OnPropertyChanged(nameof(MinorHealConverted));
        MinorHotRow.RefreshLine();
        Stage(CombatProfileGroup.SelfHealing, $"minor heal below {value}", h => h.MinorHealCombatTrigger = value);
    }
    partial void OnMajorHealCombatTriggerChanged(int value)
    {
        OnPropertyChanged(nameof(MajorHealConverted));
        MajorHotRow.RefreshLine();
        Stage(CombatProfileGroup.SelfHealing, $"major heal below {value}", h => h.MajorHealCombatTrigger = value);
    }
    partial void OnEmergencyHealTriggerChanged(int value)
    {
        OnPropertyChanged(nameof(EmergencyHealConverted));
        Stage(CombatProfileGroup.SelfHealing, $"emergency heal below {value}", h => h.EmergencyHealTrigger = value);
    }
    partial void OnHealIfAboveMaRestingChanged(int value)
    {
        OnPropertyChanged(nameof(ManaRestingConverted));
        Stage(CombatProfileGroup.SelfHealing, $"heal while resting only above {value} mana", h => h.HealIfAboveMaResting = value);
    }

    // ----- Healing the party ----------------------------------------------------

    [ObservableProperty] private int _minorHealMemberThresholdPercent;
    [ObservableProperty] private int _majorHealMemberThresholdPercent;
    [ObservableProperty] private int _aoeMinMembers;
    [ObservableProperty] private HealRequestChannel _requestHealChannel;
    [ObservableProperty] private bool _answerOutsideHealRequests;

    partial void OnMinorHealMemberThresholdPercentChanged(int value)
    {
        MinorPartyHotRow.RefreshLine();
        MinorPartyHotAoeRow.RefreshLine();
        Stage(CombatProfileGroup.PartyHealing, $"minor heal a member below {value}%", h => h.MinorHealMemberThresholdPercent = value);
    }
    partial void OnMajorHealMemberThresholdPercentChanged(int value)
    {
        MajorPartyHotRow.RefreshLine();
        MajorPartyHotAoeRow.RefreshLine();
        Stage(CombatProfileGroup.PartyHealing, $"major heal a member below {value}%", h => h.MajorHealMemberThresholdPercent = value);
    }
    partial void OnAoeMinMembersChanged(int value) =>
        Stage(CombatProfileGroup.PartyHealing, $"party heal when {value} or more members are hurt", h => h.AoeMinMembers = value);
    partial void OnRequestHealChannelChanged(HealRequestChannel value) =>
        Stage(null, $"@heal requests on {value}", h => h.RequestHealChannel = value);
    partial void OnAnswerOutsideHealRequestsChanged(bool value) =>
        Stage(null, "answer @heal from outside the party " + (value ? "on" : "off"), h => h.AnswerOutsideHealRequests = value);

    // ----- Cures -------------------------------------------------------------------

    [ObservableProperty] private bool _cureHoldsAfterCombat;
    [ObservableProperty] private bool _curePoisonAfterCombat;
    [ObservableProperty] private bool _cureDiseaseAfterCombat;
    [ObservableProperty] private bool _cureMajorDiseaseAfterCombat;
    [ObservableProperty] private bool _cureBlindnessAfterCombat;

    partial void OnCureHoldsAfterCombatChanged(bool value) =>
        Stage(null, "cure holds after combat " + OnOff(value), h => h.CureHoldsAfterCombat = value);
    partial void OnCurePoisonAfterCombatChanged(bool value) =>
        Stage(null, "cure poison after combat " + OnOff(value), h => h.CurePoisonAfterCombat = value);
    partial void OnCureDiseaseAfterCombatChanged(bool value) =>
        Stage(null, "cure disease after combat " + OnOff(value), h => h.CureDiseaseAfterCombat = value);
    partial void OnCureMajorDiseaseAfterCombatChanged(bool value) =>
        Stage(null, "cure major disease after combat " + OnOff(value), h => h.CureMajorDiseaseAfterCombat = value);
    partial void OnCureBlindnessAfterCombatChanged(bool value) =>
        Stage(null, "cure blindness after combat " + OnOff(value), h => h.CureBlindnessAfterCombat = value);

    private static string OnOff(bool value) => value ? "on" : "off";

    // ----- Loading and saving -----------------------------------------------------

    private HealSpellSlotViewModel Slot(string label, string tip, bool castsOnSelf, CombatProfileGroup? group,
        Action<HealingSettings, string?> set) =>
        new(label, tip, _spellbook, castsOnSelf, v => Stage(group, $"{label} {(v ?? "cleared")}", h => set(h, v)));

    private HealOverTimeSlotViewModel Row(HealSpellSlotViewModel slot, CombatProfileGroup group, Func<int> bandLine,
        Func<int, string> converted, Action<HealingSettings, int?> setLine, Action<HealingSettings, int?> setCooldown) =>
        new(slot, bandLine, converted, _spellDurationSec,
            v => Stage(group, $"{slot.Label} below {v}", h => setLine(h, v)),
            v => Stage(group, $"{slot.Label} cooldown {(v is { } sec ? CastingDirector.FormatCooldown(sec) : "its duration")}", h => setCooldown(h, v)));

    private void Stage(CombatProfileGroup? group, string what, Action<HealingSettings> edit)
    {
        if (_loading) return;
        _pending.Add((group, what, edit));
        _pendingTimer?.Dispose();
        _pendingTimer = _arm(EditPause, FlushPendingEdits);
    }

    // Send what is waiting now: one edit per group, so each saves once.
    public void FlushPendingEdits()
    {
        _pendingTimer?.Dispose();
        _pendingTimer = null;
        if (_pending.Count == 0) return;
        List<(CombatProfileGroup? Group, string What, Action<HealingSettings> Edit)> edits = new(_pending);
        _pending.Clear();
        foreach (IGrouping<CombatProfileGroup?, (CombatProfileGroup? Group, string What, Action<HealingSettings> Edit)> g in edits.GroupBy(e => e.Group))
        {
            List<(CombatProfileGroup? Group, string What, Action<HealingSettings> Edit)> list = g.ToList();
            _profiles.EditHealing(g.Key, h => { foreach (var e in list) e.Edit(h); },
                string.Join("; ", list.Select(e => e.What).Distinct()));
        }
        Edited?.Invoke();
        Guides.GuideActions.Report(Guides.GuideActions.PartyHealingEdited);
    }

    private void Load()
    {
        _loading = true;
        try
        {
            HealingSettings h = _profiles.ReadHealing();
            HpModePercentage = h.HpThresholdMode == ThresholdMode.Percentage;
            MaModePercentage = h.MaThresholdMode == ThresholdMode.Percentage;
            HealRestTrigger = h.HealRestTrigger;
            MinorHealCombatTrigger = h.MinorHealCombatTrigger;
            MajorHealCombatTrigger = h.MajorHealCombatTrigger;
            EmergencyHealTrigger = h.EmergencyHealTrigger;
            HealIfAboveMaResting = h.HealIfAboveMaResting;
            MinorHealMemberThresholdPercent = h.MinorHealMemberThresholdPercent;
            MajorHealMemberThresholdPercent = h.MajorHealMemberThresholdPercent;
            AoeMinMembers = h.AoeMinMembers;
            RequestHealChannel = h.RequestHealChannel;
            AnswerOutsideHealRequests = h.AnswerOutsideHealRequests;
            CureHoldsAfterCombat = h.CureHoldsAfterCombat;
            CurePoisonAfterCombat = h.CurePoisonAfterCombat;
            CureDiseaseAfterCombat = h.CureDiseaseAfterCombat;
            CureMajorDiseaseAfterCombat = h.CureMajorDiseaseAfterCombat;
            CureBlindnessAfterCombat = h.CureBlindnessAfterCombat;
            MinorHeal.Load(h.MinorHealSpell);
            MajorHeal.Load(h.MajorHealSpell);
            EmergencyHeal.Load(h.EmergencyHealSpell);
            MinorHotRow.Load(h.HpRegenSpell, h.MinorHealOverTimeTrigger, h.MinorHealOverTimeCooldownSec);
            MajorHotRow.Load(h.MajorHealOverTimeSpell, h.MajorHealOverTimeTrigger, h.MajorHealOverTimeCooldownSec);
            MinorParty.Load(h.MinorPartyHealSpell);
            MinorPartyAoe.Load(h.MinorPartyHealAoeSpell);
            MajorParty.Load(h.MajorPartyHealSpell);
            MajorPartyAoe.Load(h.MajorPartyHealAoeSpell);
            MinorPartyHotRow.Load(h.PartyHealOverTimeSpell, h.MinorPartyHealOverTimeMemberPercent, h.MinorPartyHealOverTimeCooldownSec);
            MinorPartyHotAoeRow.Load(h.MinorPartyHealOverTimeAoeSpell, h.MinorPartyHealOverTimeAoeMemberPercent, h.MinorPartyHealOverTimeAoeCooldownSec);
            MajorPartyHotRow.Load(h.MajorPartyHealOverTimeSpell, h.MajorPartyHealOverTimeMemberPercent, h.MajorPartyHealOverTimeCooldownSec);
            MajorPartyHotAoeRow.Load(h.MajorPartyHealOverTimeAoeSpell, h.MajorPartyHealOverTimeAoeMemberPercent, h.MajorPartyHealOverTimeAoeCooldownSec);
            LeftClick.Load(h.LeftClickSpell);
            RightClick.Load(h.RightClickSpell);
            CureHolds.Load(h.CureHoldsSpell);
            CurePoison.Load(h.CurePoisonSpell);
            CureDisease.Load(h.CureDiseaseSpell);
            CureMajorDisease.Load(h.CureMajorDiseaseSpell);
            CureBlindness.Load(h.CureBlindnessSpell);

            SelfInProfile = !_profiles.IsShared(CombatProfileGroup.SelfHealing);
            PartyInProfile = !_profiles.IsShared(CombatProfileGroup.PartyHealing);
            ClickInProfile = !_profiles.IsShared(CombatProfileGroup.FrameClickHealing);

            ProfileChips.Clear();
            int active = _profiles.ActiveIndex;
            for (int i = 0; i < _profiles.Profiles.Count; i++)
                ProfileChips.Add(new HealingProfileChip(i, _profiles.Profiles[i].Name, i == active));
            OnPropertyChanged(nameof(HasProfiles));
            OnPropertyChanged(nameof(ActiveProfileText));
            OnPropertyChanged(nameof(ActiveProfileLabel));
            OnPropertyChanged(nameof(ActiveProfileAccentBrush));
            OnPropertyChanged(nameof(ActiveProfileAccentSoftBrush));
            RefreshConversions();
        }
        finally { _loading = false; }
    }

    // A profile switch, an "in profile" change or a new profile loaded elsewhere: show
    // what is live now. Edits still waiting go out first, so none is lost.
    private void OnProfilesChanged()
    {
        if (_pending.Count > 0) FlushPendingEdits();
        Load();
    }

    // The character loaded or closed: what was typed in the last moment for the one
    // before is dropped, never written into the next one.
    public void Reload()
    {
        _pending.Clear();
        _pendingTimer?.Dispose();
        _pendingTimer = null;
        Load();
    }

    private void OnSpellbookChanged()
    {
        foreach (HealSpellSlotViewModel slot in _slots) slot.RefreshFlags();
    }

    public void Dispose()
    {
        FlushPendingEdits();
        _profiles.Changed -= OnProfilesChanged;
        if (_spellbook is not null) _spellbook.Changed -= OnSpellbookChanged;
    }
}
