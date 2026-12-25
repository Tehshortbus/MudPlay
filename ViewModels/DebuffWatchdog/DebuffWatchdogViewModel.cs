using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.GameData;
using MudPlay.Game.Map;
using MudPlay.Game.Spells;
using MudPlay.Models.Profile;
using MudPlay.Services;

namespace MudPlay.ViewModels.DebuffWatchdog;

// The Debuff Watchdog window: a filterable boss picker, the selected boss's debuff
// setup (saved per character as it is edited, so the window has no pending state), the
// cycle's Run / Stop, and bars for what is on the boss now. Simulate swaps the profile
// and the engines for DebuffWatchdogSimulation until it is pressed again.
public sealed partial class DebuffWatchdogViewModel : ObservableObject, IDisposable
{
    // Fast enough for the round countdown's milliseconds to run, not just its seconds.
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(50);

    private readonly AppServices _svc;
    private readonly LogDiagnosticState _diagnostics;
    private readonly DispatcherTimer _refresh;
    private IReadOnlyList<BossCandidate> _allBosses = Array.Empty<BossCandidate>();
    private DebuffWatchdogSimulation? _sim;
    private int? _loadedBoss;
    // Why the last Run was refused, shown until the next cycle starts.
    private string? _refusal;
    private bool _disposed;

    public DebuffWatchdogViewModel()
    {
        _svc = AppServices.Current;
        _svc.Profile.ProfileLoaded += OnProfileLoaded;
        _svc.GameData.ActiveSetChanged += OnSetChanged;
        _svc.Spellbook.Changed += OnSpellbookChanged;
        _svc.BossDebuffs.Changed += OnEngineChanged;
        _svc.DebuffCycle.Changed += OnEngineChanged;
        _svc.RoomTracker.StateChanged += OnRoomChanged;
        _svc.Tick.CombatTickElapsed += OnCombatTick;
        _diagnostics = _svc.LogDiagnostics;
        _diagnostics.Changed += OnDiagnosticsChanged;
        LoadBosses();
        _refresh = new DispatcherTimer { Interval = RefreshInterval };
        _refresh.Tick += OnRefreshTick;
        _refresh.Start();
    }

    public ObservableCollection<DebuffBossRowViewModel> Bosses { get; } = new();
    public ObservableCollection<DebuffSlotRowViewModel> Debuffs { get; } = new();
    public ObservableCollection<DebuffTimerRowViewModel> Timers { get; } = new();
    public ObservableCollection<DebuffChoice> AvailableDebuffs { get; } = new();
    public ObservableCollection<DebuffBossRowViewModel> CopySources { get; } = new();

    [ObservableProperty] private string _filter = string.Empty;
    [ObservableProperty] private bool _showConfigured;
    [ObservableProperty] private string _bossCountText = string.Empty;
    // The list's highlight, which a filter can clear without dropping the boss on show.
    [ObservableProperty] private DebuffBossRowViewModel? _pickedRow;
    [ObservableProperty] private DebuffBossRowViewModel? _selectedBoss;
    [ObservableProperty] private string _whereText = string.Empty;
    [ObservableProperty] private DebuffChoice? _debuffToAdd;
    [ObservableProperty] private DebuffBossRowViewModel? _copyFrom;
    [ObservableProperty] private bool _keepUpInFight = true;
    [ObservableProperty] private string _cycleStatus = string.Empty;
    [ObservableProperty] private string _progressText = string.Empty;
    [ObservableProperty] private string _nextRoundText = string.Empty;
    [ObservableProperty] private string _timersHeader = string.Empty;
    [ObservableProperty] private bool _cycleActive;
    [ObservableProperty] private bool _simulating;

    public bool ShowSimulate => _diagnostics.ShowSimulateDebuffs;
    public string SimulateText => Simulating ? "End simulation" : "Simulate";
    public string PickerText => SelectedBoss?.Name ?? "Pick a boss…";

    public bool HasSelection => SelectedBoss is not null;
    public bool HasDebuffs => Debuffs.Count > 0;
    public bool NoDebuffsYet => SelectedBoss is not null && Debuffs.Count == 0;

    partial void OnFilterChanged(string value) => RebuildList();
    partial void OnShowConfiguredChanged(bool value) => RebuildList();

    partial void OnPickedRowChanged(DebuffBossRowViewModel? value)
    {
        if (value is not null) SelectedBoss = value;
    }

    partial void OnSelectedBossChanged(DebuffBossRowViewModel? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(PickerText));
        if (value?.Boss.Number == _loadedBoss) return;
        if (_sim is not null && value is not null && _sim.SetupFor(value.Boss.Number) is null)
        {
            _sim.Seed(value.Boss.Number, value.Boss.Name, DateTimeOffset.Now);
            RebuildList();
        }
        LoadSelected();
    }

    partial void OnSimulatingChanged(bool value) => OnPropertyChanged(nameof(SimulateText));

    partial void OnKeepUpInFightChanged(bool value)
    {
        if (SetupFor(SelectedBoss, create: false) is not { } setup || setup.KeepUpInFight == value) return;
        setup.KeepUpInFight = value;
        Save();
    }

    // ----- Commands ----------------------------------------------------------

    [RelayCommand]
    private void AddDebuff()
    {
        if (DebuffToAdd is not { CanAdd: true } choice || SetupFor(SelectedBoss, create: true) is not { } setup) return;
        setup.Debuffs.Add(new BossDebuffSlot { Spell = choice.Spell.Code });
        Save();
        AfterSetupEdit();
    }

    [RelayCommand]
    private void AddAllDebuffs()
    {
        if (!AvailableDebuffs.Any(c => c.CanAdd) || SetupFor(SelectedBoss, create: true) is not { } setup) return;
        foreach (DebuffChoice choice in AvailableDebuffs.Where(c => c.CanAdd))
            setup.Debuffs.Add(new BossDebuffSlot { Spell = choice.Spell.Code });
        Save();
        AfterSetupEdit();
    }

    [RelayCommand]
    private void CopyDebuffs()
    {
        if (CopyFrom is null || SetupFor(CopyFrom, create: false) is not { } from
            || SetupFor(SelectedBoss, create: true) is not { } setup || ReferenceEquals(from, setup)) return;
        // Only what lands on this boss comes across: the other boss may be immune to less.
        int immunity = _svc.BossSpellImmunity(SelectedBoss!.Boss.Number);
        List<BossDebuffSlot> landing = from.Debuffs
            .Where(d => SpellFor(d.Spell)?.WhyItCantLand(immunity) is null)
            .Select(d => new BossDebuffSlot { Spell = d.Spell, Enabled = d.Enabled }).ToList();
        if (landing.Count < from.Debuffs.Count)
            _svc.Log.Info(BossDebuffTimers.LogSource, $"copied {from.BossName}'s debuffs to {SelectedBoss.Boss.Name}: "
                + $"{from.Debuffs.Count - landing.Count} left out, {SelectedBoss.Boss.Name} is spell-immune below level {immunity}");
        setup.Debuffs = landing;
        setup.KeepUpInFight = from.KeepUpInFight;
        Save();
        AfterSetupEdit();
    }

    [RelayCommand]
    private void RemoveDebuff(DebuffSlotRowViewModel? row)
    {
        if (row is null || SetupFor(SelectedBoss, create: false) is not { } setup) return;
        setup.Debuffs.Remove(row.Slot);
        if (setup.Debuffs.Count == 0)
        {
            if (_sim is not null) _sim.Remove(setup);
            else _svc.Profile.Current?.BossDebuffs?.Remove(setup);
        }
        Save();
        AfterSetupEdit();
    }

    [RelayCommand]
    private void RunCycle()
    {
        if (SelectedBoss is not { } row || SetupFor(row, create: false) is not { } setup) return;
        if (_sim is not null)
        {
            _sim.StartCycle(row.Boss.Number, row.Boss.Name);
            RefreshCycle();
            return;
        }
        int immunity = _svc.BossSpellImmunity(row.Boss.Number);
        List<BossDebuffSpell> spells = setup.Debuffs.Where(d => d.Enabled)
            .Select(d => SpellFor(d.Spell)).OfType<BossDebuffSpell>()
            .Where(s => s.WhyItCantLand(immunity) is null).ToList();
        string? refused = _svc.DebuffCycle.Start(row.Boss.Number, row.Boss.Name, row.Rooms, spells);
        if (refused is not null)
        {
            _svc.Log.Info(BossDebuffTimers.LogSource, $"cycle on {row.Boss.Name} not started: {refused}");
            _refusal = $"Can't start: {refused}.";
        }
        RefreshCycle();
    }

    [RelayCommand]
    private void StopCycle()
    {
        if (_sim is not null) _sim.StopCycle();
        else _svc.DebuffCycle.Stop();
        RefreshCycle();
    }

    // Starts or ends the made-up debuffs; starting seeds the boss on show (or the first
    // one listed) so there are bars to watch straight away.
    [RelayCommand]
    private void ToggleSimulation()
    {
        if (_sim is null)
        {
            SelectedBoss ??= Bosses.FirstOrDefault();
            _sim = new DebuffWatchdogSimulation(DateTimeOffset.Now, _svc.Tick.RoundLength);
            if (SelectedBoss is { } row) _sim.Seed(row.Boss.Number, row.Boss.Name, DateTimeOffset.Now);
            _svc.Log.Info(BossDebuffTimers.LogSource, "window simulation started (nothing is saved or sent)");
        }
        else
        {
            _sim = null;
            _svc.Log.Info(BossDebuffTimers.LogSource, "window simulation ended");
        }
        Simulating = _sim is not null;
        AfterSetupEdit();
    }

    // ----- Loading -----------------------------------------------------------

    private void LoadBosses()
    {
        _allBosses = BossCatalog.AllBosses(_svc.GameData).OrderBy(b => b.Name, StringComparer.OrdinalIgnoreCase).ToList();
        if (SelectedBoss is { } row && !_allBosses.Any(b => b.Number == row.Boss.Number)) SelectedBoss = null;
        RebuildList();
        LoadSelected();
    }

    private void RebuildList()
    {
        int? keep = SelectedBoss?.Boss.Number;
        string filter = Filter.Trim();
        Bosses.Clear();
        foreach (BossCandidate boss in _allBosses)
        {
            int count = SetupFor(boss.Number)?.Debuffs.Count ?? 0;
            if (ShowConfigured && count == 0) continue;
            if (filter.Length > 0 && !boss.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
            Bosses.Add(new DebuffBossRowViewModel(boss, count));
        }
        BossCountText = $"{Bosses.Count} of {_allBosses.Count} bosses";
        PickedRow = Bosses.FirstOrDefault(b => b.Boss.Number == keep);
        CopySources.Clear();
        foreach (BossCandidate boss in _allBosses)
            if (SetupFor(boss.Number) is { Debuffs.Count: > 0 } s && boss.Number != keep)
                CopySources.Add(new DebuffBossRowViewModel(boss, s.Debuffs.Count));
        RefreshWhere();
    }

    private void LoadSelected()
    {
        Debuffs.Clear();
        AvailableDebuffs.Clear();
        _loadedBoss = SelectedBoss?.Boss.Number;
        if (SelectedBoss is not { } row)
        {
            WhereText = TimersHeader = string.Empty;
            Timers.Clear();
            NotifyDebuffCounts();
            return;
        }
        BossDebuffSetup? setup = SetupFor(row, create: false);
        int immunity = _svc.BossSpellImmunity(row.Boss.Number);
        if (setup is not null)
            foreach (BossDebuffSlot slot in setup.Debuffs
                         .OrderByDescending(d => SpellFor(d.Spell)?.Lasts ?? TimeSpan.Zero))
            {
                BossDebuffSpell? spell = SpellFor(slot.Spell);
                Debuffs.Add(new DebuffSlotRowViewModel(slot, spell, OnSlotToggled, spell?.WhyItCantLand(immunity)));
            }
        HashSet<string> taken = new(Debuffs.Select(d => d.Code), StringComparer.OrdinalIgnoreCase);
        IEnumerable<BossDebuffSpell> offered = _sim?.Spells
            ?? _svc.Spellbook.Available.Select(s => _svc.BossDebuffSpellFor(s.Short)).OfType<BossDebuffSpell>();
        // Every debuff in the book is listed; one the boss is immune to is shown, struck
        // through, with the reason, rather than left out with no word why.
        foreach (BossDebuffSpell spell in offered.OrderBy(s => s.WhyItCantLand(immunity) is not null))
            if (taken.Add(spell.Code)) AvailableDebuffs.Add(new DebuffChoice(spell, spell.WhyItCantLand(immunity)));
        DebuffToAdd = AvailableDebuffs.FirstOrDefault(c => c.CanAdd);
        KeepUpInFight = setup?.KeepUpInFight ?? true;
        TimersHeader = $"On {row.Boss.Name}";
        RebuildTimers();
        RefreshWhere();
        RefreshCycle();
        NotifyDebuffCounts();
    }

    private void AfterSetupEdit()
    {
        RebuildList();
        LoadSelected();
    }

    private void OnSlotToggled()
    {
        Save();
        RebuildTimers();
        RefreshCycle();
    }

    private void NotifyDebuffCounts()
    {
        OnPropertyChanged(nameof(HasDebuffs));
        OnPropertyChanged(nameof(NoDebuffsYet));
    }

    // ----- Live state --------------------------------------------------------

    private void RebuildTimers()
    {
        Timers.Clear();
        foreach (DebuffSlotRowViewModel d in Debuffs)
            if (d.Enabled && d.CanCast) Timers.Add(new DebuffTimerRowViewModel(d.Code, d.Name));
        RefreshTimers();
    }

    private void RefreshTimers()
    {
        if (SelectedBoss is not { } row) return;
        int up = 0;
        foreach (DebuffTimerRowViewModel t in Timers)
        {
            BossDebuffTimer timer = _sim?.TimerFor(row.Boss.Number, t.Code) ?? _svc.BossDebuffs.TimerFor(row.Boss.Name, t.Code);
            TimeSpan lasts = Debuffs.FirstOrDefault(d => d.Code == t.Code)?.Lasts ?? TimeSpan.Zero;
            TimeSpan left = timer.Until is { } until ? until - DateTimeOffset.Now : TimeSpan.Zero;
            bool isUp = left > TimeSpan.Zero;
            t.Fraction = isUp && lasts > TimeSpan.Zero ? Math.Clamp(left / lasts, 0, 1) : 0;
            t.TimeText = isUp ? $"{(int)left.TotalSeconds}s left"
                : timer.LastCastFailed ? "no success line · next round" : "down";
            if (isUp) up++;
        }
        ProgressText = Timers.Count == 0 ? string.Empty : $"{up} of {Timers.Count} up";
        // The main window's Tick countdown reads the same TickEngine projection.
        TimeSpan? nextRound = _svc.Tick.TimeToNextCombatTick ?? _sim?.TimeToNextRound(DateTimeOffset.Now);
        NextRoundText = nextRound is { } next
            ? $"next round in {Math.Max(0, next.TotalSeconds):0.000}s" : "no round seen yet";
    }

    private void RefreshCycle()
    {
        (bool active, string bossName, string status) = _sim is { } sim
            ? (sim.CycleActive, sim.CycleBossName, sim.Status)
            : (_svc.DebuffCycle.Active, _svc.DebuffCycle.BossName, _svc.DebuffCycle.Status);
        CycleActive = active;
        if (active) _refusal = null;
        CycleStatus = active ? $"{bossName}: {status}."
            : _refusal ?? (status == "idle" ? string.Empty : $"Last cycle on {bossName}: {status}.");
    }

    private void RefreshWhere()
    {
        Room? here = _svc.RoomTracker.State.CurrentRoom;
        HashSet<RoomKey> nextDoor = here is null ? new() : here.Exits.Values.Select(e => e.Target).ToHashSet();
        foreach (DebuffBossRowViewModel b in Bosses) b.IsNext = IsNextTo(b, here, nextDoor);
        if (SelectedBoss is not { } row) return;
        row.IsNext = IsNextTo(row, here, nextDoor);
        string room = row.Rooms.Count == 0 ? "room not in the set's data" : $"room {string.Join(", ", row.Boss.Rooms)}";
        string where = here is null ? "where you are isn't known"
            : row.Rooms.Contains(here.Key) ? "you're in its room"
            : row.IsNext ? "you're next door — ready"
            : "you're not next to its room";
        int immunity = _svc.BossSpellImmunity(row.Boss.Number);
        WhereText = immunity > 0 ? $"{room} · {where} · spell-immune below level {immunity}" : $"{room} · {where}";
    }

    private static bool IsNextTo(DebuffBossRowViewModel boss, Room? here, HashSet<RoomKey> nextDoor) =>
        here is not null && !boss.Rooms.Contains(here.Key) && boss.Rooms.Any(nextDoor.Contains);

    private void OnRefreshTick(object? sender, EventArgs e)
    {
        if (_sim is not null && _svc.Tick.LastCombatTick is null && _sim.AdvanceOwnClock(DateTimeOffset.Now)) RefreshCycle();
        RefreshTimers();
    }

    private void OnCombatTick() => Post(() =>
    {
        if (_sim is null) return;
        _sim.PlayRound(DateTimeOffset.Now);
        RefreshCycle();
    });

    private void OnDiagnosticsChanged() => Post(() =>
    {
        OnPropertyChanged(nameof(ShowSimulate));
        if (!ShowSimulate && _sim is not null) ToggleSimulation();
    });

    private void OnEngineChanged() => Post(() => { RefreshTimers(); RefreshCycle(); });
    private void OnRoomChanged(RoomTransition _) => Post(RefreshWhere);
    private void OnSpellbookChanged() => Post(LoadSelected);
    private void OnSetChanged(string? _) => Post(LoadBosses);
    private void OnProfileLoaded(CharacterProfile _) => Post(LoadBosses);

    private static void Post(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess()) action();
        else Dispatcher.UIThread.Post(action);
    }

    // ----- Setups ------------------------------------------------------------

    private BossDebuffSetup? SetupFor(int monsterNumber) => _sim is not null
        ? _sim.SetupFor(monsterNumber)
        : _svc.Profile.Current?.BossDebuffs?.FirstOrDefault(s => s.MonsterNumber == monsterNumber);

    private BossDebuffSetup? SetupFor(DebuffBossRowViewModel? row, bool create)
    {
        if (row is null) return null;
        if (SetupFor(row.Boss.Number) is { } found) return found;
        if (!create) return null;
        if (_sim is not null) return _sim.Create(row.Boss.Number, row.Boss.Name);
        if (_svc.Profile.Current is not { } profile) return null;
        BossDebuffSetup setup = new() { MonsterNumber = row.Boss.Number, BossName = row.Boss.Name };
        (profile.BossDebuffs ??= new List<BossDebuffSetup>()).Add(setup);
        return setup;
    }

    private void Save()
    {
        if (_sim is null) _svc.Profile.Save();
    }

    private BossDebuffSpell? SpellFor(string code) => _sim is not null ? _sim.SpellFor(code) : _svc.BossDebuffSpellFor(code);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _svc.Profile.ProfileLoaded -= OnProfileLoaded;
        _svc.GameData.ActiveSetChanged -= OnSetChanged;
        _svc.Spellbook.Changed -= OnSpellbookChanged;
        _svc.Tick.CombatTickElapsed -= OnCombatTick;
        _refresh.Stop();
        _refresh.Tick -= OnRefreshTick;
        _diagnostics.Changed -= OnDiagnosticsChanged;
        _svc.BossDebuffs.Changed -= OnEngineChanged;
        _svc.DebuffCycle.Changed -= OnEngineChanged;
        _svc.RoomTracker.StateChanged -= OnRoomChanged;
    }
}
