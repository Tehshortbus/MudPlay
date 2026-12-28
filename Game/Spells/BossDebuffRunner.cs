using MudPlay.Game.GameData;
using MudPlay.Services;

namespace MudPlay.Game.Spells;

// Starts the Debuff Watchdog's cycle on a boss with the debuffs ticked for it, the one
// way both the window's Run and @debuff start it, and has its fight keep them up: keep-up
// acts only on a boss a cycle was run on (user, 2026-12-27).
public sealed class BossDebuffRunner
{
    private readonly BossDebuffCycle _cycle;
    private readonly BossDebuffKeepUp _keepUp;
    private readonly BossDebuffChoices _choices;
    private readonly LogService? _log;

    public BossDebuffRunner(BossDebuffCycle cycle, BossDebuffKeepUp keepUp, BossDebuffChoices choices, LogService? log = null)
    {
        _cycle = cycle ?? throw new ArgumentNullException(nameof(cycle));
        _keepUp = keepUp ?? throw new ArgumentNullException(nameof(keepUp));
        _choices = choices ?? throw new ArgumentNullException(nameof(choices));
        _log = log;
    }

    // Why it didn't start, or null when it did.
    public string? Start(BossCandidate boss)
    {
        ArgumentNullException.ThrowIfNull(boss);
        string? refused = _cycle.Start(boss.Number, boss.Name, boss.RoomKeys(), _choices.UsedOn(boss.Number));
        if (refused is null) _keepUp.Arm(boss.Number, boss.Name);
        else _log?.Info(BossDebuffTimers.LogSource, $"cycle on {boss.Name} not started: {refused}");
        return refused;
    }
}
