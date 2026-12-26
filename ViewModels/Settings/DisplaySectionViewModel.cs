using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;
using MudPlay.Models.Profile;
using MudPlay.Models.Settings;
using MudPlay.Services;
using MudPlay.Views.Settings;

namespace MudPlay.ViewModels.Settings;

// DISPLAY section: how things look, in one place (user, 2026-12-03). The client's
// theme, the terminal's colours and the map's route lines are install-wide (Global
// tier); the Conversation window's channel colours are the loaded character's, kept
// in its Talk settings, which this section reads and writes back whole so the Talk
// tab's own fields are untouched.
public sealed partial class DisplaySectionViewModel : SettingsSectionViewModel
{
    private readonly ProfileService _profile;
    private readonly SettingsService _globalSettings;
    private bool _suppressDirty = true;
    private bool _dirty;

    public override string Id => "display";
    public override string Title => "Display";
    public override bool IsDirty => _dirty;

    public override IEnumerable<string> SearchableLabels =>
        new[] { Title, "Colours", "Colors", "Theme", "Light", "Dark", "Background", "Colour blindness", "Combat Round Meter", "Party & Healing", "Party frames", "Font" };

    // The channel colours need a character; the rest doesn't.
    public bool HasProfile => _profile.Current is not null;

    protected override Control BuildView() => new DisplaySectionView { DataContext = this };

    // The look of the client's own windows: Dark, Light or the user's own colours.
    public AppThemeEditorViewModel AppTheme { get; }

    // The terminal's 16 base colours and its background: the standard ones, a scheme
    // for a kind of colour blindness, or the user's own.
    public TerminalColorsEditorViewModel TerminalColors { get; }

    // One row per map route line; each edits colour and thickness (NavLineDefaults).
    public ObservableCollection<NavLineStyleRowViewModel> NavLineRows { get; } = new();

    // One row per Conversation channel. Each holds an optional Accent (label) and Text
    // (message-body) colour; blank falls back to the theme colour the
    // ConversationViewModel resolves. Keys mirror ConversationViewModel.GroupKey.
    public ObservableCollection<ChannelColorRowViewModel> ChannelColorRows { get; } = new();

    // The Combat Round Meter's font, size and bar colours (CombatMeterLook), install-wide.
    // Mutable so a stored font the list doesn't offer is added and shown rather than lost.
    public ObservableCollection<FontFamilyOption> MeterFontOptions { get; } =
        new(FontFamilyOption.TextFaces(CombatMeterLook.DefaultFontFamily));
    public IReadOnlyList<FontSizeOption> MeterFontSizeOptions { get; } = FontSizeOption.Standard(CombatMeterLook.DefaultFontSize);
    [ObservableProperty] private FontFamilyOption? _selectedMeterFont;
    [ObservableProperty] private FontSizeOption? _selectedMeterFontSize;
    public CombatMeterColorRowViewModel MeterSelf { get; }
    public CombatMeterColorRowViewModel MeterParty { get; }
    public CombatMeterColorRowViewModel MeterPlayer { get; }
    public CombatMeterColorRowViewModel MeterMonster { get; }
    public CombatMeterColorRowViewModel MeterBoss { get; }
    public IReadOnlyList<CombatMeterColorRowViewModel> MeterColorRows { get; }

    // The Party & Healing window's font, bar, marker and text colours (PartyFrameLook),
    // install-wide. Each colour row is one slot of PartyColorSlots, in its order.
    public ObservableCollection<FontFamilyOption> PartyFontOptions { get; } =
        new(FontFamilyOption.TextFaces(PartyFrameLook.DefaultFontFamily));
    public IReadOnlyList<FontSizeOption> PartyFontSizeOptions { get; } = FontSizeOption.Standard(PartyFrameLook.DefaultFontSize);
    [ObservableProperty] private FontFamilyOption? _selectedPartyFont;
    [ObservableProperty] private FontSizeOption? _selectedPartyFontSize;
    public IReadOnlyList<CombatMeterColorRowViewModel> PartyColorRows { get; }

    private static readonly (string Label, string Default, Func<PartyFrameLook, string?> Get, Action<PartyFrameLook, string?> Set)[] PartyColorSlots =
    {
        ("HP bar, healthy", PartyFrameLook.DefaultHpHealthyColor, l => l.HpHealthyColor, (l, v) => l.HpHealthyColor = v),
        ("HP bar, under the minor heal line", PartyFrameLook.DefaultHpBelowMinorColor, l => l.HpBelowMinorColor, (l, v) => l.HpBelowMinorColor = v),
        ("HP bar, under the major heal line", PartyFrameLook.DefaultHpBelowMajorColor, l => l.HpBelowMajorColor, (l, v) => l.HpBelowMajorColor = v),
        ("Mana bar", PartyFrameLook.DefaultManaColor, l => l.ManaColor, (l, v) => l.ManaColor = v),
        ("Kai bar (mystics)", PartyFrameLook.DefaultKaiColor, l => l.KaiColor, (l, v) => l.KaiColor = v),
        ("Empty bar", PartyFrameLook.DefaultTrackColor, l => l.TrackColor, (l, v) => l.TrackColor = v),
        ("Damage taken (flash)", PartyFrameLook.DefaultDamageColor, l => l.DamageColor, (l, v) => l.DamageColor = v),
        ("Wait line (when you lead)", PartyFrameLook.DefaultWaitLineColor, l => l.WaitLineColor, (l, v) => l.WaitLineColor = v),
        ("Minor heal line", PartyFrameLook.DefaultMinorLineColor, l => l.MinorLineColor, (l, v) => l.MinorLineColor = v),
        ("Major heal line", PartyFrameLook.DefaultMajorLineColor, l => l.MajorLineColor, (l, v) => l.MajorLineColor = v),
        ("Emergency heal line", PartyFrameLook.DefaultEmergencyLineColor, l => l.EmergencyLineColor, (l, v) => l.EmergencyLineColor = v),
        ("Name", PartyFrameLook.DefaultNameColor, l => l.NameColor, (l, v) => l.NameColor = v),
        ("Class and level", PartyFrameLook.DefaultClassColor, l => l.ClassColor, (l, v) => l.ClassColor = v),
        ("HP and mana numbers", PartyFrameLook.DefaultNumbersColor, l => l.NumbersColor, (l, v) => l.NumbersColor = v),
        ("Damage amount", PartyFrameLook.DefaultDamageNumberColor, l => l.DamageNumberColor, (l, v) => l.DamageNumberColor = v),
        ("Text outline", PartyFrameLook.DefaultOutlineColor, l => l.OutlineColor, (l, v) => l.OutlineColor = v),
    };

    public DisplaySectionViewModel(ProfileService profile)
        : this(profile, AppServices.Current.Settings) { }

    public DisplaySectionViewModel(ProfileService profile, SettingsService globalSettings)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(globalSettings);
        _profile = profile;
        _globalSettings = globalSettings;
        _profile.ProfileLoaded += OnProfileChanged;
        _profile.ProfileClosed += OnProfileClosedExternally;
        OnDispose(() =>
        {
            _profile.ProfileLoaded -= OnProfileChanged;
            _profile.ProfileClosed -= OnProfileClosedExternally;
        });

        AppTheme = new AppThemeEditorViewModel(Dirty,
            AppServices.CurrentOrNull?.AppThemeDark ?? new Dictionary<string, Color>());
        TerminalColors = new TerminalColorsEditorViewModel(Dirty);
        foreach (NavLineKind kind in NavLineDefaults.All)
            NavLineRows.Add(new NavLineStyleRowViewModel(kind, Dirty));
        BuildChannelColorRows();
        MeterSelf = new CombatMeterColorRowViewModel("You", CombatMeterLook.DefaultSelfColor, Dirty);
        MeterParty = new CombatMeterColorRowViewModel("Party members", CombatMeterLook.DefaultPartyColor, Dirty);
        MeterPlayer = new CombatMeterColorRowViewModel("Other players in the room", CombatMeterLook.DefaultPlayerColor, Dirty);
        MeterMonster = new CombatMeterColorRowViewModel("Monsters", CombatMeterLook.DefaultMonsterColor, Dirty);
        MeterBoss = new CombatMeterColorRowViewModel("Boss monsters", CombatMeterLook.DefaultBossColor, Dirty);
        MeterColorRows = new[] { MeterSelf, MeterParty, MeterPlayer, MeterMonster, MeterBoss };
        PartyColorRows = PartyColorSlots.Select(s => new CombatMeterColorRowViewModel(s.Label, s.Default, Dirty)).ToList();

        Load();
        _suppressDirty = false;
    }

    private void BuildChannelColorRows()
    {
        Color text = ResColor("ChromeFgBrush");
        (string Key, string Name, string LabelKey)[] channels =
        {
            ("Gossip",     "Gossip",    "AccentCyanBrush"),
            ("Local",      "Say",       "ChromeFgBrush"),
            ("Telepath",   "Telepath",  "AccentMagentaBrush"),
            ("Gangpath",   "Gang",      "AccentGreenBrush"),
            ("Broadcast",  "Broadcast", "AccentYellowBrush"),
            ("Yell",       "Yell",      "AccentAmberBrush"),
            ("RealmEvent", "Realm",     "ChromeFgMutedBrush"),
        };
        foreach ((string key, string name, string labelKey) in channels)
            ChannelColorRows.Add(new ChannelColorRowViewModel(key, name, ResColor(labelKey), text, Dirty));
    }

    // A theme brush's colour, so a channel's picker can seed from and compare against
    // it. Solid brushes are the only kind in the palette; anything else is grey.
    private static Color ResColor(string key)
        => Application.Current is { } app
           && app.TryGetResource(key, null, out object? v) && v is ISolidColorBrush b
               ? b.Color : Colors.Gray;

    // Reset every route line's colour and thickness to its default. Marks dirty via
    // the rows' change callbacks; Apply saves the cleared deltas.
    [RelayCommand]
    private void RestoreNavLineDefaults()
    {
        foreach (NavLineStyleRowViewModel row in NavLineRows)
            row.ResetCommand.Execute(null);
    }

    public override void Apply()
    {
        // GlobalSettingsChanged, raised by the save, is what recolours the palette and
        // the terminal (AppServices) and repaints the map's route lines.
        _globalSettings.Current.AppTheme = AppTheme.ToSettings();
        _globalSettings.Current.TerminalColors = TerminalColors.ToSettings();
        _globalSettings.Current.NavLines = SnapshotNavLines();
        _globalSettings.Current.CombatMeter = SnapshotMeterLook();
        _globalSettings.Current.PartyFrame = SnapshotPartyLook();
        _globalSettings.Save();

        if (_profile.Current is { } profile)
        {
            TalkSettings talk = SettingsSection.Read<TalkSettings>(profile, TalkSectionViewModel.TabKey);
            talk.ChannelColors = BuildChannelColors();
            // Guarded: a Talk section that can't be read is left as stored rather
            // than replaced by the defaults Read gave back.
            SettingsSection.Write(profile, TalkSectionViewModel.TabKey, talk, "the Display tab's channel colours");
            _profile.Save();
            // An open Conversation window observes this and re-colours on the spot; a
            // plain profile Save fires no event it would hear.
            if (AppServices.CurrentOrNull is { } services) services.Display.ConvoChannelColors = talk.ChannelColors;
        }
        ClearDirty();
    }

    public override void Discard()
    {
        _suppressDirty = true;
        Load();
        _suppressDirty = false;
        ClearDirty();
    }

    private void OnProfileChanged(CharacterProfile _) => ReloadAfterProfileSwap();
    private void OnProfileClosedExternally() => ReloadAfterProfileSwap();

    private void ReloadAfterProfileSwap()
    {
        _suppressDirty = true;
        Load();
        _suppressDirty = false;
        ClearDirty();
        OnPropertyChanged(nameof(HasProfile));
    }

    private void Load()
    {
        AppTheme.Load(_globalSettings.Current.AppTheme);
        TerminalColors.Load(_globalSettings.Current.TerminalColors);
        NavLineStyles? navLines = _globalSettings.Current.NavLines;
        foreach (NavLineStyleRowViewModel row in NavLineRows)
            row.Load(navLines?.Get(row.Kind));
        LoadMeterLook(_globalSettings.Current.CombatMeter);
        LoadPartyLook(_globalSettings.Current.PartyFrame);

        TalkSettings talk = SettingsSection.Read<TalkSettings>(_profile.Current, TalkSectionViewModel.TabKey);
        foreach (ChannelColorRowViewModel row in ChannelColorRows)
        {
            ChannelColor? co = null;
            talk.ChannelColors?.TryGetValue(row.Key, out co);
            row.Load(co?.Label, co?.Text);
        }
    }

    private void LoadMeterLook(CombatMeterLook? look)
    {
        string font = look?.FontFamily ?? CombatMeterLook.DefaultFontFamily;
        FontFamilyOption? family = MeterFontOptions.FirstOrDefault(o => o.Uri == font);
        if (family is null) MeterFontOptions.Add(family = new FontFamilyOption(font, font));
        SelectedMeterFont = family;
        double size = look?.FontSize ?? CombatMeterLook.DefaultFontSize;
        SelectedMeterFontSize = MeterFontSizeOptions.FirstOrDefault(o => o.Value == size)
            ?? MeterFontSizeOptions.First(o => o.Value == CombatMeterLook.DefaultFontSize);
        MeterSelf.Load(look?.SelfColor);
        MeterParty.Load(look?.PartyColor);
        MeterPlayer.Load(look?.PlayerColor);
        MeterMonster.Load(look?.MonsterColor);
        MeterBoss.Load(look?.BossColor);
    }

    // The meter's look as a delta, or null when all of it is at the defaults.
    private CombatMeterLook? SnapshotMeterLook()
    {
        CombatMeterLook look = new()
        {
            FontFamily = SelectedMeterFont is { } f && f.Uri != CombatMeterLook.DefaultFontFamily ? f.Uri : null,
            FontSize = SelectedMeterFontSize is { } s && s.Value != CombatMeterLook.DefaultFontSize ? s.Value : null,
            SelfColor = MeterSelf.Override,
            PartyColor = MeterParty.Override,
            PlayerColor = MeterPlayer.Override,
            MonsterColor = MeterMonster.Override,
            BossColor = MeterBoss.Override,
        };
        return look.IsDefault ? null : look;
    }

    partial void OnSelectedMeterFontChanged(FontFamilyOption? value) => Dirty();
    partial void OnSelectedMeterFontSizeChanged(FontSizeOption? value) => Dirty();

    private void LoadPartyLook(PartyFrameLook? look)
    {
        string font = look?.FontFamily ?? PartyFrameLook.DefaultFontFamily;
        FontFamilyOption? family = PartyFontOptions.FirstOrDefault(o => o.Uri == font);
        if (family is null) PartyFontOptions.Add(family = new FontFamilyOption(font, font));
        SelectedPartyFont = family;
        double size = look?.FontSize ?? PartyFrameLook.DefaultFontSize;
        SelectedPartyFontSize = PartyFontSizeOptions.FirstOrDefault(o => o.Value == size)
            ?? PartyFontSizeOptions.First(o => o.Value == PartyFrameLook.DefaultFontSize);
        for (int i = 0; i < PartyColorSlots.Length; i++)
            PartyColorRows[i].Load(look is null ? null : PartyColorSlots[i].Get(look));
    }

    // The frames' look as a delta, or null when all of it is at the defaults.
    private PartyFrameLook? SnapshotPartyLook()
    {
        PartyFrameLook look = new()
        {
            FontFamily = SelectedPartyFont is { } f && f.Uri != PartyFrameLook.DefaultFontFamily ? f.Uri : null,
            FontSize = SelectedPartyFontSize is { } s && s.Value != PartyFrameLook.DefaultFontSize ? s.Value : null,
        };
        bool any = look.FontFamily is not null || look.FontSize is not null;
        for (int i = 0; i < PartyColorSlots.Length; i++)
        {
            string? colour = PartyColorRows[i].Override;
            PartyColorSlots[i].Set(look, colour);
            any |= colour is not null;
        }
        return any ? look : null;
    }

    // Every Party & Healing font and colour back to its default; OK or Apply saves it.
    [RelayCommand]
    private void RestorePartyLookDefaults()
    {
        SelectedPartyFont = PartyFontOptions.FirstOrDefault(o => o.Uri == PartyFrameLook.DefaultFontFamily);
        SelectedPartyFontSize = PartyFontSizeOptions.First(o => o.Value == PartyFrameLook.DefaultFontSize);
        foreach (CombatMeterColorRowViewModel row in PartyColorRows) row.ResetCommand.Execute(null);
    }

    partial void OnSelectedPartyFontChanged(FontFamilyOption? value) => Dirty();
    partial void OnSelectedPartyFontSizeChanged(FontSizeOption? value) => Dirty();

    // The Global-tier delta from the rows, or null when every line is at its default.
    private NavLineStyles? SnapshotNavLines()
    {
        NavLineStyles styles = new();
        foreach (NavLineStyleRowViewModel row in NavLineRows)
            styles.Set(row.Kind, row.ToOverride());
        return styles.IsEmpty ? null : styles;
    }

    // The row edits as the saved dictionary, leaving out channels at their defaults
    // (both slots blank) so the delta stays minimal.
    private Dictionary<string, ChannelColor>? BuildChannelColors()
    {
        Dictionary<string, ChannelColor> map = new();
        foreach (ChannelColorRowViewModel row in ChannelColorRows)
        {
            string? label = row.LabelOverride;
            string? text  = row.TextOverride;
            if (label is null && text is null) continue;
            map[row.Key] = new ChannelColor { Label = label, Text = text };
        }
        return map.Count == 0 ? null : map;
    }

    private void Dirty()
    {
        if (_suppressDirty || _dirty) return;
        _dirty = true;
        OnPropertyChanged(nameof(IsDirty));
    }

    private void ClearDirty()
    {
        if (!_dirty) return;
        _dirty = false;
        OnPropertyChanged(nameof(IsDirty));
    }
}
