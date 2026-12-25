using MudPlay.Game.Spells;
using MudPlay.Models.Profile;

namespace MudPlay.ViewModels.DebuffWatchdog;

// The Debuff Watchdog's test-only Simulate mode (revealed from the Log pane's Simulate
// buttons): made-up debuffs, setups held here rather than on the profile, and rounds
// that play the cycle and the keep-up against fake timers. The rounds are the client's
// own combat ticks (the main window's Tick countdown) once one has been seen; before
// that the simulation keeps a round clock of its own at the same length.
// Nothing reaches the wire, the engines or the saved profile, so the setup editing and
// the bars can be tried anywhere, even offline.
public sealed class DebuffWatchdogSimulation
{
    // The keep-up recasts a debuff this close to wearing off, as the real one does.
    private static readonly TimeSpan RecastAhead = TimeSpan.FromSeconds(6);
    private const int MaxCastTries = 4;
    private const double LandChance = 0.7;

    private readonly Random _rng = new();
    private readonly Dictionary<int, BossDebuffSetup> _setups = new();
    private readonly Dictionary<(int Boss, string Code), BossDebuffTimer> _timers = new();
    private readonly Dictionary<string, int> _tries = new(StringComparer.OrdinalIgnoreCase);
    private readonly DateTimeOffset _roundZero;
    private readonly TimeSpan _round;
    private long _roundsSeen;
    private int? _cycleBoss;

    public DebuffWatchdogSimulation(DateTimeOffset now, TimeSpan round)
    {
        _roundZero = now;
        _round = round;
    }

    public IReadOnlyList<BossDebuffSpell> Spells { get; } = new[]
    {
        new BossDebuffSpell("sim1", "Sim: long curse", false, TimeSpan.FromSeconds(150), string.Empty, ReqLevel: 40),
        new BossDebuffSpell("sim2", "Sim: slow", false, TimeSpan.FromSeconds(90), string.Empty),
        new BossDebuffSpell("sim3", "Sim: room fog", true, TimeSpan.FromSeconds(60), string.Empty),
        new BossDebuffSpell("sim4", "Sim: blind", false, TimeSpan.FromSeconds(36), string.Empty),
        new BossDebuffSpell("sim5", "Sim: quick hex", false, TimeSpan.FromSeconds(20), string.Empty),
    };

    public bool CycleActive => _cycleBoss is not null;
    public string CycleBossName { get; private set; } = string.Empty;
    public string Status { get; private set; } = "idle";

    public BossDebuffSpell? SpellFor(string code)
    {
        foreach (BossDebuffSpell s in Spells)
            if (string.Equals(s.Code, code, StringComparison.OrdinalIgnoreCase)) return s;
        return null;
    }

    public BossDebuffSetup? SetupFor(int monsterNumber) => _setups.GetValueOrDefault(monsterNumber);

    public IEnumerable<BossDebuffSetup> Setups => _setups.Values;

    public BossDebuffSetup Create(int monsterNumber, string bossName) =>
        _setups[monsterNumber] = new BossDebuffSetup { MonsterNumber = monsterNumber, BossName = bossName };

    public void Remove(BossDebuffSetup setup) => _setups.Remove(setup.MonsterNumber);

    // Gives the boss every made-up debuff when it has none yet, and scatters its timers:
    // some up part-way through, one with no success line, the rest down.
    public void Seed(int monsterNumber, string bossName, DateTimeOffset now)
    {
        if (SetupFor(monsterNumber) is not { Debuffs.Count: > 0 })
        {
            BossDebuffSetup setup = Create(monsterNumber, bossName);
            foreach (BossDebuffSpell s in Spells) setup.Debuffs.Add(new BossDebuffSlot { Spell = s.Code });
        }
        bool failedOne = false;
        foreach (BossDebuffSpell s in Spells)
        {
            double roll = _rng.NextDouble();
            if (roll < 0.55)
                _timers[(monsterNumber, s.Code)] = new BossDebuffTimer(s.Code, now + s.Lasts * (0.1 + 0.8 * _rng.NextDouble()), false);
            else if (!failedOne)
            {
                failedOne = true;
                _timers[(monsterNumber, s.Code)] = new BossDebuffTimer(s.Code, null, true);
            }
            else _timers.Remove((monsterNumber, s.Code));
        }
    }

    public BossDebuffTimer TimerFor(int monsterNumber, string code) =>
        _timers.TryGetValue((monsterNumber, code), out BossDebuffTimer t) ? t : new BossDebuffTimer(code, null, false);

    public TimeSpan TimeToNextRound(DateTimeOffset now)
    {
        long elapsed = (now - _roundZero).Ticks;
        return TimeSpan.FromTicks(_round.Ticks - elapsed % _round.Ticks);
    }

    public void StartCycle(int monsterNumber, string bossName)
    {
        _cycleBoss = monsterNumber;
        CycleBossName = bossName;
        _tries.Clear();
        Status = "waiting for the round";
    }

    public void StopCycle()
    {
        if (_cycleBoss is null) return;
        _cycleBoss = null;
        Status = "stopped: Stop pressed";
    }

    // The simulation's own round clock, for when the client hasn't seen a combat tick:
    // plays a round once one has started since the last call; true when one did.
    public bool AdvanceOwnClock(DateTimeOffset now)
    {
        long rounds = (now - _roundZero).Ticks / _round.Ticks;
        if (rounds <= _roundsSeen) return false;
        _roundsSeen = rounds;
        PlayRound(now);
        return true;
    }

    public void PlayRound(DateTimeOffset now)
    {
        if (_cycleBoss is { } boss) CycleRound(boss, now);
        else KeepUpRound(now);
    }

    private void CycleRound(int boss, DateTimeOffset now)
    {
        BossDebuffSpell? next = Wanted(boss)
            .Where(s => !IsUp(boss, s.Code, now) && _tries.GetValueOrDefault(s.Code) < MaxCastTries)
            .OrderByDescending(s => s.Lasts).Cast<BossDebuffSpell?>().FirstOrDefault();
        if (next is not { } spell)
        {
            int leftOff = Wanted(boss).Count(s => !IsUp(boss, s.Code, now));
            Status = leftOff == 0 ? "done: every debuff is up" : $"done: {leftOff} left off after {MaxCastTries} tries";
            _cycleBoss = null;
            return;
        }
        _tries[spell.Code] = _tries.GetValueOrDefault(spell.Code) + 1;
        bool landed = Cast(boss, spell, now);
        Status = landed ? $"cast {spell.Name}: stepping out" : $"no success line for {spell.Name}: stepping out";
    }

    // As if fighting the boss with Keep up on: one debuff about to wear off is recast a round.
    private void KeepUpRound(DateTimeOffset now)
    {
        foreach (BossDebuffSetup setup in _setups.Values)
        {
            if (!setup.KeepUpInFight) continue;
            BossDebuffSpell? due = Wanted(setup.MonsterNumber)
                .Where(s => TimerFor(setup.MonsterNumber, s.Code).Until is { } until && until - now < RecastAhead)
                .Cast<BossDebuffSpell?>().FirstOrDefault();
            if (due is { } spell) Cast(setup.MonsterNumber, spell, now);
        }
    }

    private bool Cast(int boss, BossDebuffSpell spell, DateTimeOffset now)
    {
        bool landed = _rng.NextDouble() < LandChance;
        BossDebuffTimer was = TimerFor(boss, spell.Code);
        _timers[(boss, spell.Code)] = landed
            ? new BossDebuffTimer(spell.Code, now + spell.Lasts, false)
            : was with { LastCastFailed = true };
        return landed;
    }

    private bool IsUp(int boss, string code, DateTimeOffset now) => TimerFor(boss, code).Until > now;

    private IEnumerable<BossDebuffSpell> Wanted(int boss) =>
        SetupFor(boss)?.Debuffs.Where(d => d.Enabled).Select(d => SpellFor(d.Spell)).OfType<BossDebuffSpell>()
        ?? Enumerable.Empty<BossDebuffSpell>();
}
