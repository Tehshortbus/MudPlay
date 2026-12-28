using MudPlay.Models.Profile;
using MudPlay.Services;

namespace MudPlay.Game.Spells;

// Keeps a boss's debuffs up while it is fought: in a fight in the room of a boss a debuff
// cycle was run on (by the window's Run or @debuff), whose setup has "keep up during the
// fight" ticked, the debuff closest to wearing off within the next round is offered to
// CastingDirector's Debuffing slot, ahead of the combat profile's own debuff. A boss no
// cycle was run on is fought as it would be without the Watchdog (user, 2026-12-27); the
// boss's death ends it. Recasting one still up renews it rather than being turned away
// (GAME_MECHANICS "Debuffs on a boss — cycling them on from the next room"), so recasting
// a round early costs nothing but the round's cast.
public sealed class BossDebuffKeepUp
{
    // A debuff with less than this left is recast now: it would wear off before the
    // round after next.
    public static readonly TimeSpan RecastAhead = TimeSpan.FromSeconds(6);

    // How long a cast's success line is waited for: until about the next round.
    public static readonly TimeSpan WatchWindow = TimeSpan.FromSeconds(6);

    private readonly BossDebuffTimers _timers;
    private readonly Func<int, BossDebuffSetup?> _setupFor;
    private readonly Func<IEnumerable<BossDebuffSpell>> _known;
    private readonly Func<int, string?> _bossHere;
    private readonly Func<bool> _fighting;
    private readonly Func<bool> _paused;
    private readonly LogService? _log;
    private readonly Func<int, int> _spellImmunity;
    // The bosses a cycle was run on, by Monsters number, with the name their timers use.
    private readonly Dictionary<int, string> _armed = new();
    private (string Boss, BossDebuffSpell Spell)? _picked;

    // setupFor: the character's setup for a boss (by Monsters number), null for none;
    // known: the debuffs in the spell book; bossHere: the name a boss shows in this room,
    // null when it isn't here; fighting: a fight is on in this room; paused: the cycle is
    // running, and it casts for itself; spellImmunity: a boss's, 0 for none.
    public BossDebuffKeepUp(BossDebuffTimers timers, Func<int, BossDebuffSetup?> setupFor,
        Func<IEnumerable<BossDebuffSpell>> known, Func<int, string?> bossHere, Func<bool> fighting,
        Func<bool> paused, LogService? log = null, Func<int, int>? spellImmunity = null)
    {
        _timers = timers ?? throw new ArgumentNullException(nameof(timers));
        _setupFor = setupFor ?? throw new ArgumentNullException(nameof(setupFor));
        _known = known ?? throw new ArgumentNullException(nameof(known));
        _bossHere = bossHere ?? throw new ArgumentNullException(nameof(bossHere));
        _fighting = fighting ?? throw new ArgumentNullException(nameof(fighting));
        _paused = paused ?? throw new ArgumentNullException(nameof(paused));
        _log = log;
        _spellImmunity = spellImmunity ?? (_ => 0);
    }

    // A cycle started on the boss: its fight keeps the debuffs up.
    public void Arm(int monsterNumber, string bossName)
    {
        _armed[monsterNumber] = bossName.Trim();
    }

    // The boss died (by Monsters number, or by name where that's all a kill says).
    public void Disarm(int monsterNumber)
    {
        if (_armed.Remove(monsterNumber, out string? name))
            _log?.Info(BossDebuffTimers.LogSource, $"{name} died: its debuffs are no longer kept up");
    }

    public void Disarm(string bossName)
    {
        foreach (int number in _armed.Where(kv => string.Equals(kv.Value, bossName.Trim(), StringComparison.OrdinalIgnoreCase))
                     .Select(kv => kv.Key).ToList())
            Disarm(number);
    }

    public void DisarmAll() => _armed.Clear();

    // The bosses whose fight keeps their debuffs up, for the bug report.
    public string Describe() => _armed.Count == 0 ? "(none)" : string.Join(", ", _armed.Values);

    // The debuff to cast this round, cast code and target (null for a room spell), or
    // null when none is due.
    public (string Spell, string? Target)? Pick()
    {
        _picked = null;
        if (_paused() || !_fighting()) return null;
        foreach ((int number, string boss) in _armed)
        {
            BossDebuffSetup? setup = _setupFor(number);
            if (!(setup?.KeepUpInFight ?? true) || _bossHere(number) is not { } shown) continue;
            if (_timers.IsWatching(boss)) return null;
            BossDebuffSpell? due = null;
            TimeSpan dueLeft = TimeSpan.MaxValue;
            foreach (BossDebuffSpell spell in BossDebuffOption.UsedOn(setup, _known(), _spellImmunity(number)))
            {
                TimeSpan left = _timers.Remaining(boss, spell.Code) ?? TimeSpan.Zero;
                if (left >= RecastAhead || left >= dueLeft) continue;
                due = spell;
                dueLeft = left;
            }
            if (due is not { } pick) continue;
            _picked = (boss, pick);
            return (pick.Code, pick.AtRoom ? null : shown);
        }
        return null;
    }

    // The coordinator sent the cast Pick offered: watch for its success line. False when
    // Pick offered nothing, so the cast was the combat profile's.
    public bool Commit()
    {
        if (_picked is not { } p) return false;
        _picked = null;
        _log?.Info(BossDebuffTimers.LogSource, $"keeping {p.Boss} debuffed: cast {p.Spell.Code}");
        _timers.Expect(p.Boss, p.Spell, WatchWindow);
        return true;
    }
}
