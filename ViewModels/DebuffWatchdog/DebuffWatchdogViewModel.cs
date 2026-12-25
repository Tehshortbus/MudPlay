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

// The Debuff Watchdog window: a filterable list of the set's bosses, the selected boss's
// debuff setup (saved per character as it is edited, so the window has no pending
// state), the cycle's Run / Stop, and bars for what is on the boss now.
public sealed partial class DebuffWatchdogViewModel : ObservableObject, IDisposable
{
    private readonly AppServices _svc;
    private IReadOnlyList<BossCandidate> _allBosses = Array.Empty<BossCandidate>();
    // Why the last Run was refused, shown until the next cycle starts.
    private string? _refusal;
    private bool _disposed;

    public DebuffWatchdogViewModel()
    {
        _svc = AppServices.Current;
        _svc.Profile.ProfileLoaded += OnProfileLoaded;
        _svc.GameData.ActiveSetChanged += OnSetChanged;
        _svc.Spellbook.Changed += OnSpellbookChanged;
        _svc.Tick.HeartbeatElapsed += OnHeartbeat;
        _svc.BossDebuffs.Changed += OnEngineChanged;
        _svc.DebuffCycle.Changed += OnEngineChanged;
        _svc.RoomTracker.StateChanged += OnRoomChanged;
        LoadBosses();
    }

    public ObservableCollection<DebuffBossRowViewModel> Bosses { get; } = new();
    public ObservableCollection<DebuffSlotRowViewModel> Debuffs { get; } = new();
    public ObservableCollection<DebuffTimerRowViewModel> Timers { get; } = new();
    public ObservableCollection<DebuffChoice> AvailableDebuffs { get; } = new();
    public ObservableCollection<DebuffBossRowViewModel> CopySources { get; } = new();

    [ObservableProperty] private string _filter = string.Empty;
    [ObservableProperty] private bool _setUpOnly;
    [ObservableProperty] private string _bossCountText = string.Empty;
    [ObservableProperty] private DebuffBossRowViewModel? _selectedBoss;
    [ObservableProperty] private string _roomText = string.Empty;
    [ObservableProperty] private string _whereText = string.Empty;
    [ObservableProperty] private DebuffChoice? _debuffToAdd;
    [ObservableProperty] private DebuffBossRowViewModel? _copyFrom;
    [ObservableProperty] private bool _keepUpInFight = true;
    [ObservableProperty] private string _cycleStatus = string.Empty;
    [ObservableProperty] private string _progressText = string.Empty;
    [ObservableProperty] private string _nextRoundText = string.Empty;
    [ObservableProperty] private string _timersHeader = string.Empty;
    [ObservableProperty] private bool _cycleActive;

    public bool HasSelection => SelectedBoss is not null;
    public bool HasDebuffs => Debuffs.Count > 0;
    public bool NoDebuffsYet => SelectedBoss is not null && Debuffs.Count == 0;

    partial void OnFilterChanged(string value) => RebuildList();
    partial void OnSetUpOnlyChanged(bool value) => RebuildList();

    partial void OnSelectedBossChanged(DebuffBossRowViewModel? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        LoadSelected();
    }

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
        if (DebuffToAdd is not { } choice || SetupFor(SelectedBoss, create: true) is not { } setup) return;
        setup.Debuffs.Add(new BossDebuffSlot { Spell = choice.Spell.Code });
        Save();
        AfterSetupEdit();
    }

    [RelayCommand]
    private void AddAllDebuffs()
    {
        if (AvailableDebuffs.Count == 0 || SetupFor(SelectedBoss, create: true) is not { } setup) return;
        foreach (DebuffChoice choice in AvailableDebuffs)
            setup.Debuffs.Add(new BossDebuffSlot { Spell = choice.Spell.Code });
        Save();
        AfterSetupEdit();
    }

    [RelayCommand]
    private void CopyDebuffs()
    {
        if (CopyFrom is null || SetupFor(CopyFrom, create: false) is not { } from
            || SetupFor(SelectedBoss, create: true) is not { } setup || ReferenceEquals(from, setup)) return;
        setup.Debuffs = from.Debuffs.Select(d => new BossDebuffSlot { Spell = d.Spell, Enabled = d.Enabled }).ToList();
        setup.KeepUpInFight = from.KeepUpInFight;
        Save();
        AfterSetupEdit();
    }

    [RelayCommand]
    private void RemoveDebuff(DebuffSlotRowViewModel? row)
    {
        if (row is null || SetupFor(SelectedBoss, create: false) is not { } setup) return;
        setup.Debuffs.Remove(row.Slot);
        if (setup.Debuffs.Count == 0) _svc.Profile.Current?.BossDebuffs?.Remove(setup);
        Save();
        AfterSetupEdit();
    }

    [RelayCommand]
    private void RunCycle()
    {
        if (SelectedBoss is not { } row || SetupFor(row, create: false) is not { } setup) return;
        List<BossDebuffSpell> spells = setup.Debuffs.Where(d => d.Enabled)
            .Select(d => _svc.BossDebuffSpellFor(d.Spell)).OfType<BossDebuffSpell>().ToList();
        string? refused = _svc.DebuffCycle.Start(row.Boss.Number, row.Boss.Name, RoomKeys(row.Boss), spells);
        if (refused is not null)
        {
            _svc.Log.Info(BossDebuffTimers.LogSource, $"cycle on {row.Boss.Name} not started: {refused}");
            _refusal = $"Can't start: {refused}.";
        }
        RefreshCycle();
    }

    [RelayCommand]
    private void StopCycle() => _svc.DebuffCycle.Stop();

    // ----- Loading -----------------------------------------------------------

    private void LoadBosses()
    {
        _allBosses = BossCatalog.AllBosses(_svc.GameData).OrderBy(b => b.Name, StringComparer.OrdinalIgnoreCase).ToList();
        RebuildList();
    }

    private void RebuildList()
    {
        int? keep = SelectedBoss?.Boss.Number;
        string filter = Filter.Trim();
        Bosses.Clear();
        foreach (BossCandidate boss in _allBosses)
        {
            int count = SetupFor(boss.Number)?.Debuffs.Count ?? 0;
            if (SetUpOnly && count == 0) continue;
            if (filter.Length > 0 && !boss.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
            Bosses.Add(new DebuffBossRowViewModel(boss, count));
        }
        BossCountText = $"{Bosses.Count} of {_allBosses.Count} bosses";
        SelectedBoss = Bosses.FirstOrDefault(b => b.Boss.Number == keep);
        CopySources.Clear();
        foreach (BossCandidate boss in _allBosses)
            if (SetupFor(boss.Number) is { Debuffs.Count: > 0 } s && boss.Number != keep)
                CopySources.Add(new DebuffBossRowViewModel(boss, s.Debuffs.Count));
    }

    private void LoadSelected()
    {
        Debuffs.Clear();
        AvailableDebuffs.Clear();
        if (SelectedBoss is not { } row)
        {
            RoomText = WhereText = TimersHeader = string.Empty;
            Timers.Clear();
            NotifyDebuffCounts();
            return;
        }
        BossDebuffSetup? setup = SetupFor(row, create: false);
        if (setup is not null)
            foreach (BossDebuffSlot slot in setup.Debuffs
                         .OrderByDescending(d => _svc.BossDebuffSpellFor(d.Spell)?.Lasts ?? TimeSpan.Zero))
                Debuffs.Add(new DebuffSlotRowViewModel(slot, _svc.BossDebuffSpellFor(slot.Spell), OnSlotToggled));
        HashSet<string> taken = new(Debuffs.Select(d => d.Code), StringComparer.OrdinalIgnoreCase);
        foreach (KnownSpell s in _svc.Spellbook.Available)
            if (_svc.BossDebuffSpellFor(s.Short) is { } spell && taken.Add(spell.Code))
                AvailableDebuffs.Add(new DebuffChoice(spell));
        DebuffToAdd = AvailableDebuffs.FirstOrDefault();
        KeepUpInFight = setup?.KeepUpInFight ?? true;
        RoomText = row.Boss.Rooms.Count == 0 ? "Room: not in the set's data" : $"Room: {string.Join(", ", row.Boss.Rooms)}";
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
            BossDebuffTimer timer = _svc.BossDebuffs.TimerFor(row.Boss.Name, t.Code);
            TimeSpan lasts = Debuffs.FirstOrDefault(d => d.Code == t.Code)?.Lasts ?? TimeSpan.Zero;
            TimeSpan left = timer.Until is { } until ? until - DateTimeOffset.Now : TimeSpan.Zero;
            bool isUp = left > TimeSpan.Zero;
            t.Fraction = isUp && lasts > TimeSpan.Zero ? Math.Clamp(left / lasts, 0, 1) : 0;
            t.TimeText = isUp ? $"{(int)left.TotalSeconds}s left"
                : timer.LastCastFailed ? "no success line · next round" : "down";
            if (isUp) up++;
        }
        ProgressText = Timers.Count == 0 ? string.Empty : $"{up} of {Timers.Count} up";
        NextRoundText = _svc.Tick.TimeToNextCombatTick is { } next
            ? $"next round in {Math.Max(0, next.TotalSeconds):0.0}s" : "no round seen yet";
    }

    private void RefreshCycle()
    {
        BossDebuffCycle cycle = _svc.DebuffCycle;
        CycleActive = cycle.Active;
        if (cycle.Active) _refusal = null;
        CycleStatus = cycle.Active ? $"{cycle.BossName}: {cycle.Status}."
            : _refusal ?? (cycle.Status == "idle" ? string.Empty : $"Last cycle on {cycle.BossName}: {cycle.Status}.");
    }

    private void RefreshWhere()
    {
        if (SelectedBoss is not { } row) return;
        IReadOnlyList<RoomKey> rooms = RoomKeys(row.Boss);
        Room? here = _svc.RoomTracker.State.CurrentRoom;
        if (here is null) WhereText = "You: where you are isn't known";
        else if (rooms.Contains(here.Key)) WhereText = "You: in its room";
        else if (here.Exits.Values.Any(e => rooms.Contains(e.Target))) WhereText = "You: next to its room — ready";
        else WhereText = "You: not next to its room";
    }

    private void OnHeartbeat() => Post(RefreshTimers);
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

    private BossDebuffSetup? SetupFor(int monsterNumber) =>
        _svc.Profile.Current?.BossDebuffs?.FirstOrDefault(s => s.MonsterNumber == monsterNumber);

    private BossDebuffSetup? SetupFor(DebuffBossRowViewModel? row, bool create)
    {
        if (row is null || _svc.Profile.Current is not { } profile) return null;
        if (SetupFor(row.Boss.Number) is { } found) return found;
        if (!create) return null;
        BossDebuffSetup setup = new() { MonsterNumber = row.Boss.Number, BossName = row.Boss.Name };
        (profile.BossDebuffs ??= new List<BossDebuffSetup>()).Add(setup);
        return setup;
    }

    private void Save() => _svc.Profile.Save();

    private static IReadOnlyList<RoomKey> RoomKeys(BossCandidate boss)
    {
        List<RoomKey> keys = new();
        foreach (string room in boss.Rooms)
            if (RoomKey.TryParseWire(room, out RoomKey key)) keys.Add(key);
        return keys;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _svc.Profile.ProfileLoaded -= OnProfileLoaded;
        _svc.GameData.ActiveSetChanged -= OnSetChanged;
        _svc.Spellbook.Changed -= OnSpellbookChanged;
        _svc.Tick.HeartbeatElapsed -= OnHeartbeat;
        _svc.BossDebuffs.Changed -= OnEngineChanged;
        _svc.DebuffCycle.Changed -= OnEngineChanged;
        _svc.RoomTracker.StateChanged -= OnRoomChanged;
    }
}
