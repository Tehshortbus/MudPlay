using MudPlay.Services;
using MudPlay.Terminal;

namespace MudPlay.Game.Spells;

// What the Debuff Watchdog has put on each boss, and until when. The game prints nothing
// when a debuff wears off a monster (GAME_MECHANICS "Debuffs on a boss — cycling them on
// from the next room"), so a debuff counts as up from its success line until its
// duration has run. A cast arms a watch for that line (Expect): the line lands the
// debuff, and a watch that closes without it marks the cast failed. A spell the set
// gives no success line can't be watched for, so its cast is taken as landed.
public sealed class BossDebuffTimers : IDisposable
{
    public const string LogSource = "Debuff";

    private readonly MessageRouter _router;
    private readonly Func<DateTimeOffset> _now;
    private readonly LogService? _log;
    private readonly Dictionary<string, DateTimeOffset> _until = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _failed = new(StringComparer.OrdinalIgnoreCase);
    private Watch? _watch;
    private bool _disposed;

    private sealed record Watch(string Boss, BossDebuffSpell Spell, CasterMessageMatcher Matcher, DateTimeOffset Closes);

    public BossDebuffTimers(MessageRouter router, Func<DateTimeOffset>? now = null, LogService? log = null)
    {
        _router = router ?? throw new ArgumentNullException(nameof(router));
        _now = now ?? (() => DateTimeOffset.Now);
        _log = log;
        _router.LineDispatched += OnLine;
    }

    // Fires whenever a debuff lands, fails or is forgotten.
    public event Action? Changed;

    // A cast of spell at boss has just gone out: watch for its success line for window.
    public void Expect(string boss, BossDebuffSpell spell, TimeSpan window)
    {
        CloseWatch();
        if (CasterMessageMatcher.TryCreate(spell.CasterMessage) is not { } matcher)
        {
            _log?.Info(LogSource, $"{spell.Code} on {boss}: the set has no success line for it, so it is taken as landed");
            Land(boss, spell);
            return;
        }
        _watch = new Watch(boss, spell, matcher, _now() + window);
    }

    // How long spell has left on boss, or null when it isn't up.
    public TimeSpan? Remaining(string boss, string spell)
    {
        CloseWatchIfDue();
        if (!_until.TryGetValue(Key(boss, spell), out DateTimeOffset until)) return null;
        TimeSpan left = until - _now();
        return left > TimeSpan.Zero ? left : null;
    }

    public BossDebuffTimer TimerFor(string boss, string spell)
    {
        TimeSpan? left = Remaining(boss, spell);
        return new BossDebuffTimer(spell, left is null ? null : _now() + left.Value, _failed.Contains(Key(boss, spell)));
    }

    // Whether a cast at boss is still waiting on its success line.
    public bool IsWatching(string boss)
    {
        CloseWatchIfDue();
        return _watch is { } w && string.Equals(w.Boss, boss, StringComparison.OrdinalIgnoreCase);
    }

    // The boss died: what was on it went with it.
    public void Forget(string boss)
    {
        string prefix = boss + "\u0001";
        List<string> keys = _until.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (string k in keys) _until.Remove(k);
        bool any = keys.Count > 0;
        _failed.RemoveWhere(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        if (_watch is { } w && string.Equals(w.Boss, boss, StringComparison.OrdinalIgnoreCase)) _watch = null;
        if (any) _log?.Info(LogSource, $"{boss} died: its debuff timers are cleared");
        Changed?.Invoke();
    }

    public void ForgetAll()
    {
        _until.Clear();
        _failed.Clear();
        _watch = null;
        Changed?.Invoke();
    }

    public string Describe()
    {
        CloseWatchIfDue();
        DateTimeOffset now = _now();
        List<string> parts = _until.Where(kv => kv.Value > now)
            .Select(kv => $"{kv.Key.Replace('\u0001', ' ')} {(int)(kv.Value - now).TotalSeconds}s").ToList();
        parts.AddRange(_failed.Select(k => $"{k.Replace('\u0001', ' ')} last cast showed no success line"));
        if (_watch is { } w) parts.Add($"watching for {w.Spell.Code}'s success line on {w.Boss}");
        return parts.Count == 0 ? "(none)" : string.Join("; ", parts);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _router.LineDispatched -= OnLine;
    }

    private void OnLine(LineExtractor.EmittedLine line)
    {
        if (line.IsPromptLine || line.IsChat) return;
        CloseWatchIfDue();
        if (_watch is not { } w || !w.Matcher.TryMatch(line.Text, out _)) return;
        _watch = null;
        Land(w.Boss, w.Spell);
    }

    private void Land(string boss, BossDebuffSpell spell)
    {
        string key = Key(boss, spell.Code);
        _until[key] = _now() + spell.Lasts;
        _failed.Remove(key);
        _log?.Info(LogSource, $"{spell.Code} landed on {boss}: up for {(int)spell.Lasts.TotalSeconds}s");
        Changed?.Invoke();
    }

    private void CloseWatchIfDue()
    {
        if (_watch is { } w && _now() >= w.Closes) CloseWatch();
    }

    private void CloseWatch()
    {
        if (_watch is not { } w) return;
        _watch = null;
        _failed.Add(Key(w.Boss, w.Spell.Code));
        _log?.Info(LogSource, $"{w.Spell.Code} on {w.Boss}: no success line, so it didn't land");
        Changed?.Invoke();
    }

    private static string Key(string boss, string spell) => boss.Trim() + "\u0001" + spell.Trim();
}
