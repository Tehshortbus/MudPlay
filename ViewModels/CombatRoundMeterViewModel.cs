using System.Collections.ObjectModel;
using System.Text;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Game.Combat;
using MudPlay.Models.Profile;
using MudPlay.Models.Settings;
using MudPlay.Services;

namespace MudPlay.ViewModels;

// The Combat Round Meter window: one encounter's damage as bars, the fight in progress
// ("Current Encounter") or one picked from the history. Each bar shows the total, its
// share of its side (the players', or the monsters'), and damage per round over the
// rounds that combatant was in the room. The window's own options pick the rows and
// apply to past fights too. Its menu also sets the terminal's round table (Settings →
// Combat → Display), and Settings shows the window's options: each place shows a
// change made in the other.
public sealed partial class CombatRoundMeterViewModel : ObservableObject, IDisposable
{
    // The filled part of a bar at its fullest, in pixels: the bar column's width.
    public const double BarSpan = 300;

    private readonly CombatEncounterLog _log;
    private readonly ProfileService _profile;
    private readonly SettingsService _settings;
    private bool _loading;

    // The encounter picked from the history; null follows the current one.
    private CombatEncounter? _picked;

    [ObservableProperty] private string _title = "Current Encounter";
    [ObservableProperty] private string _roundsText = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TotalsShown))]
    private bool _hasEncounter;
    [ObservableProperty] private bool _isHistory;
    public ObservableCollection<CombatMeterBarViewModel> Bars { get; } = new();

    // The players' and the monsters' totals over the encounter, under the bars.
    public ObservableCollection<CombatMeterBarViewModel> Totals { get; } = new();
    public bool TotalsShown => HasEncounter && ShowTotals;

    // Settings → Display's font for the meter (CombatMeterLook).
    [ObservableProperty] private FontFamily _meterFont = new(CombatMeterLook.DefaultFontFamily);
    [ObservableProperty] private double _meterFontSize = CombatMeterLook.DefaultFontSize;
    private Color _self, _party, _player, _monster, _boss;

    // ----- The window's own options (its menu) -------------------------
    [ObservableProperty] private bool _showSelf = true;
    [ObservableProperty] private bool _showParty = true;
    [ObservableProperty] private bool _showPlayers = true;
    [ObservableProperty] private bool _showMonsters = true;
    [ObservableProperty] private bool _eachMonster;
    [ObservableProperty] private bool _capAtMonsterHp;
    [ObservableProperty] private bool _showTaken;
    [ObservableProperty] private bool _bossEncountersOnly;
    [ObservableProperty] private bool _showTotals = true;

    // ----- The terminal's round table (Settings → Combat → Display) -----
    // Read from the character's Combat section each time, so the menu shows what
    // Settings saved.

    // "Show combat round totals": the table prints after each round.
    public bool PrintsRounds
    {
        get => Combat().ShowCombatRoundTotals;
        set => EditCombat(value != PrintsRounds, "print each round in the terminal " + OnOff(value), c => c.ShowCombatRoundTotals = value);
    }

    public bool PrintsSelf
    {
        get => Combat() is var c && c.ShowsRoundTotalsRow(c.ShowCombatRoundTotalsSelf);
        set => EditCombat(value != PrintsSelf, "terminal table Me " + OnOff(value), c => c.ShowCombatRoundTotalsSelf = value, rows: true);
    }

    public bool PrintsParty
    {
        get => Combat() is var c && c.ShowsRoundTotalsRow(c.ShowCombatRoundTotalsParty);
        set => EditCombat(value != PrintsParty, "terminal table Party " + OnOff(value), c => c.ShowCombatRoundTotalsParty = value, rows: true);
    }

    public bool PrintsPlayers
    {
        get => Combat() is var c && c.ShowsRoundTotalsRow(c.ShowCombatRoundTotalsPlayers);
        set => EditCombat(value != PrintsPlayers, "terminal table Other players " + OnOff(value), c => c.ShowCombatRoundTotalsPlayers = value, rows: true);
    }

    public bool PrintsMonsters
    {
        get => Combat() is var c && c.ShowsRoundTotalsRow(c.ShowCombatRoundTotalsMonsters);
        set => EditCombat(value != PrintsMonsters, "terminal table Monsters " + OnOff(value), c => c.ShowCombatRoundTotalsMonsters = value, rows: true);
    }

    // One row per monster rather than same-named monsters stacked on one.
    public bool PrintsEachMonster
    {
        get => Combat().ShowCombatRoundTotalsEachMonster;
        set => EditCombat(value != PrintsEachMonster, "terminal table " + (value ? "one row per monster" : "stacks same-named monsters"), c => c.ShowCombatRoundTotalsEachMonster = value);
    }

    public bool PrintsCapAtMonsterHp
    {
        get => Combat().CapRoundTotalsAtMonsterHp;
        set => EditCombat(value != PrintsCapAtMonsterHp, "terminal table cap at monster HP " + OnOff(value), c => c.CapRoundTotalsAtMonsterHp = value);
    }

    private CombatSettings Combat() => SettingsSection.Read<CombatSettings>(_profile.Current, "Combat");

    // A row box saved before the boxes existed follows the print switch; one edit
    // writes all four, so turning the table off and on later keeps the other rows.
    private void EditCombat(bool changed, string what, Action<CombatSettings> edit, bool rows = false)
    {
        if (!changed) return;
        _profile.UpdateSection<CombatSettings>("Combat", c =>
        {
            if (rows)
            {
                c.ShowCombatRoundTotalsSelf = c.ShowsRoundTotalsRow(c.ShowCombatRoundTotalsSelf);
                c.ShowCombatRoundTotalsParty = c.ShowsRoundTotalsRow(c.ShowCombatRoundTotalsParty);
                c.ShowCombatRoundTotalsPlayers = c.ShowsRoundTotalsRow(c.ShowCombatRoundTotalsPlayers);
                c.ShowCombatRoundTotalsMonsters = c.ShowsRoundTotalsRow(c.ShowCombatRoundTotalsMonsters);
            }
            edit(c);
        });
        _profile.Log?.Info("RoundMeter", "Set from the Combat Round Meter's menu: " + what);
    }

    private static string OnOff(bool value) => value ? "on" : "off";

    public IReadOnlyList<CombatEncounter> History => _log.History;
    public CombatEncounter? Picked => _picked;

    public CombatRoundMeterViewModel(CombatEncounterLog log, ProfileService profile, SettingsService settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        _log.Changed += Refresh;
        _profile.ProfileLoaded += OnProfileLoaded;
        _profile.SectionUpdated += OnSectionUpdated;
        _settings.GlobalSettingsChanged += OnLookChanged;
        LoadLook(_settings.Current.CombatMeter);
        LoadOptions();
        Refresh();
    }

    private void OnLookChanged(GlobalSettings g)
    {
        LoadLook(g.CombatMeter);
        Refresh();
    }

    private void LoadLook(CombatMeterLook? look)
    {
        MeterFont = new FontFamily(look?.FontFamily ?? CombatMeterLook.DefaultFontFamily);
        MeterFontSize = look?.FontSize ?? CombatMeterLook.DefaultFontSize;
        _self = ColorOf(look?.SelfColor, CombatMeterLook.DefaultSelfColor);
        _party = ColorOf(look?.PartyColor, CombatMeterLook.DefaultPartyColor);
        _player = ColorOf(look?.PlayerColor, CombatMeterLook.DefaultPlayerColor);
        _monster = ColorOf(look?.MonsterColor, CombatMeterLook.DefaultMonsterColor);
        _boss = ColorOf(look?.BossColor, CombatMeterLook.DefaultBossColor);
    }

    private static Color ColorOf(string? hex, string fallback) =>
        hex is not null && Color.TryParse(hex, out Color c) ? c : Color.Parse(fallback);

    // A bar's edge in its kind's colour, and its fill in the same colour, faint.
    private static (IBrush Edge, IBrush Fill) Paint(Color c) =>
        (new SolidColorBrush(c), new SolidColorBrush(Color.FromArgb(0x59, c.R, c.G, c.B)));

    private static readonly IBrush Clear = Brushes.Transparent;
    private static readonly Color UnknownGrey = Color.Parse("#8A8F98");

    // Null shows the current encounter.
    public void Show(CombatEncounter? encounter)
    {
        _picked = encounter;
        Refresh();
    }

    public static string ChoiceLabel(CombatEncounter e) =>
        $"{(e.Boss ? "★ " : "")}{e.Target} · {e.Rounds} rds · {e.StartedUtc.ToLocalTime():MMM d HH:mm}";

    private void OnProfileLoaded(CharacterProfile _)
    {
        _picked = null;
        LoadOptions();
        Refresh();
    }

    // Settings → Combat saved the window's options.
    private void OnSectionUpdated(string key)
    {
        if (key != RoundTotalsWindowSettings.SectionKey) return;
        LoadOptions();
        Refresh();
    }

    private void LoadOptions()
    {
        RoundTotalsWindowSettings saved =
            SettingsSection.Read<RoundTotalsWindowSettings>(_profile.Current, RoundTotalsWindowSettings.SectionKey);
        _loading = true;
        ShowSelf = saved.ShowSelf;
        ShowParty = saved.ShowParty;
        ShowPlayers = saved.ShowPlayers;
        ShowMonsters = saved.ShowMonsters;
        EachMonster = saved.EachMonster;
        CapAtMonsterHp = saved.CapAtMonsterHp;
        ShowTaken = saved.ShowTaken;
        BossEncountersOnly = saved.BossEncountersOnly;
        ShowTotals = saved.ShowTotals;
        _loading = false;
    }

    // An option flipped in the menu: save it for this character and redraw.
    private void SaveOptions()
    {
        if (_loading) return;
        _profile.UpdateSection<RoundTotalsWindowSettings>(RoundTotalsWindowSettings.SectionKey, s =>
        {
            s.ShowSelf = ShowSelf;
            s.ShowParty = ShowParty;
            s.ShowPlayers = ShowPlayers;
            s.ShowMonsters = ShowMonsters;
            s.EachMonster = EachMonster;
            s.CapAtMonsterHp = CapAtMonsterHp;
            s.ShowTaken = ShowTaken;
            s.BossEncountersOnly = BossEncountersOnly;
            s.ShowTotals = ShowTotals;
        });
        Refresh();
    }

    partial void OnShowSelfChanged(bool value) => SaveOptions();
    partial void OnShowPartyChanged(bool value) => SaveOptions();
    partial void OnShowPlayersChanged(bool value) => SaveOptions();
    partial void OnShowMonstersChanged(bool value) => SaveOptions();
    partial void OnEachMonsterChanged(bool value) => SaveOptions();
    partial void OnCapAtMonsterHpChanged(bool value) => SaveOptions();
    partial void OnShowTakenChanged(bool value) => SaveOptions();
    partial void OnBossEncountersOnlyChanged(bool value) => SaveOptions();
    partial void OnShowTotalsChanged(bool value)
    {
        OnPropertyChanged(nameof(TotalsShown));
        SaveOptions();
    }

    private int Value(CombatEncounterRow r) => (ShowTaken, CapAtMonsterHp) switch
    {
        (false, false) => r.Dealt,
        (false, true) => r.DealtCapped,
        (true, false) => r.Taken,
        (true, true) => r.TakenCapped,
    };

    private bool Shown(CombatantKind? kind) => kind switch
    {
        CombatantKind.Self => ShowSelf,
        CombatantKind.Party => ShowParty,
        CombatantKind.Player => ShowPlayers,
        CombatantKind.Monster => ShowMonsters,
        _ => true,
    };

    private void Refresh()
    {
        // A past fight dropped from the history (another character loaded) is gone.
        if (_picked is not null && !_log.History.Contains(_picked)) _picked = null;
        CombatEncounter? shown = _picked ?? _log.Current;
        IsHistory = _picked is not null;
        HasEncounter = shown is not null;
        Bars.Clear();
        Totals.Clear();
        if (shown is null)
        {
            Title = "Current Encounter";
            RoundsText = string.Empty;
            return;
        }

        Title = $"{(IsHistory ? "History" : "Current")}: {shown.Target}";
        RoundsText = $"{shown.Rounds} rds";

        IEnumerable<CombatEncounterRow> rows = shown.Rows;
        if (EachMonster && shown.EachMonster.Count > 0)
        {
            HashSet<string> split = new(shown.EachMonster.Select(m => RoundTotalsFormatter.BaseName(m.Name)), StringComparer.OrdinalIgnoreCase);
            rows = rows.Where(r => r.Kind != CombatantKind.Monster || !split.Contains(r.Name)).Concat(shown.EachMonster);
        }
        List<CombatEncounterRow> players = rows.Where(r => r.Kind is CombatantKind.Self or CombatantKind.Party or CombatantKind.Player).ToList();
        List<CombatEncounterRow> monsters = rows.Where(r => r.Kind == CombatantKind.Monster).ToList();
        CombatEncounterRow? unknown = rows.FirstOrDefault(r => r.Kind is null && r.Name == "Unknown");

        int playersTotal = players.Sum(Value), monstersTotal = monsters.Sum(Value);
        int rounds = Math.Max(1, shown.Rounds);
        Totals.Add(new CombatMeterBarViewModel("Total", $"{playersTotal:N0}", PerRound(playersTotal, rounds), 0,
            Clear, Clear, Bold: true, Tip: null));
        Totals.Add(new CombatMeterBarViewModel("Monsters", $"{monstersTotal:N0}", PerRound(monstersTotal, rounds), 0,
            Paint(_monster).Edge, Clear, Bold: true, Tip: null));

        AddSide(players.Where(r => Shown(r.Kind)), playersTotal, shown);
        AddSide(monsters.Where(r => Shown(r.Kind)), monstersTotal, shown);
        if (unknown is not null && Value(unknown) > 0)
        {
            (IBrush edge, IBrush fill) = Paint(UnknownGrey);
            Bars.Add(new CombatMeterBarViewModel("Unknown", $"{Value(unknown):N0}", PerRound(Value(unknown), unknown.Rounds),
                BarSpan * Value(unknown) / Math.Max(1, Math.Max(playersTotal, monstersTotal)),
                edge, fill, Bold: false, UnknownTip(shown)));
        }
    }

    private void AddSide(IEnumerable<CombatEncounterRow> rows, int sideTotal, CombatEncounter shown)
    {
        List<CombatEncounterRow> ordered = rows.OrderByDescending(Value).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
        int top = ordered.Count == 0 ? 0 : Value(ordered[0]);
        foreach (CombatEncounterRow r in ordered)
        {
            int v = Value(r);
            string pct = sideTotal > 0 ? $" ({100.0 * v / sideTotal:0}%)" : string.Empty;
            string name = r.Kind == CombatantKind.Monster && r.Count > 1 ? $"{r.Name} x{r.Count}" : r.Name;
            Color kind = r.Boss ? _boss : r.Kind switch
            {
                CombatantKind.Self => _self,
                CombatantKind.Party => _party,
                CombatantKind.Player => _player,
                _ => _monster,
            };
            (IBrush edge, IBrush fill) = Paint(kind);
            Bars.Add(new CombatMeterBarViewModel(
                r.Boss ? "★ " + name : name,
                $"{v:N0}{pct}",
                PerRound(v, r.Rounds),
                top > 0 ? BarSpan * v / top : 0,
                edge,
                fill,
                Bold: r.Kind == CombatantKind.Self,
                AttackTip(r, shown)));
        }
    }

    private static string PerRound(int total, int rounds) =>
        rounds <= 0 ? string.Empty : $"{FormatShort(Math.Round((double)total / rounds))} rnd";

    // 2914 → "2.91k", as the meter's narrow column has room for.
    private static string FormatShort(double n) => n >= 1000 ? $"{n / 1000:0.##}k" : $"{n:0}";

    // The attacks behind a bar: each with its hits and the least, most and average
    // damage a line of it printed. A row split per monster reads its name's attacks.
    private static string? AttackTip(CombatEncounterRow r, CombatEncounter shown)
    {
        List<AttackStats> attacks = r.Attacks;
        if (attacks.Count == 0 && r.Kind == CombatantKind.Monster)
            attacks = shown.Rows.FirstOrDefault(s => string.Equals(s.Name, RoundTotalsFormatter.BaseName(r.Name), StringComparison.OrdinalIgnoreCase))?.Attacks
                ?? attacks;
        StringBuilder tip = new();
        tip.Append($"{r.Name}: {r.Rounds} rds in the room");
        if (attacks.Count == 0) return tip.Append("\nNo damage lines of its own.").ToString();
        foreach (AttackStats a in attacks.OrderByDescending(a => a.Total))
            tip.Append($"\n{a.Attack}: {a.Hits} {(a.Hits == 1 ? "hit" : "hits")}, min {a.Min:N0}, max {a.Max:N0}, avg {(double)a.Total / a.Hits:N0}");
        return tip.ToString();
    }

    private static string UnknownTip(CombatEncounter shown)
    {
        StringBuilder tip = new("Lines no one could be credited for:");
        foreach (string line in shown.UnknownLines) tip.Append('\n').Append(line);
        if (shown.UnknownLinesDropped > 0) tip.Append($"\n…and {shown.UnknownLinesDropped:N0} more");
        return tip.ToString();
    }

    public void Dispose()
    {
        _log.Changed -= Refresh;
        _profile.ProfileLoaded -= OnProfileLoaded;
        _profile.SectionUpdated -= OnSectionUpdated;
        _settings.GlobalSettingsChanged -= OnLookChanged;
    }
}
