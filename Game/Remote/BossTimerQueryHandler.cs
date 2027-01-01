using System;
using System.Linq;
using MudPlay.Game.Combat;
using MudPlay.Game.GameData;
using MudPlay.Game.Map;
using MudPlay.Models.GameData;
using MudPlay.Models.Profile;
using MudPlay.Services;

namespace MudPlay.Game.Remote;

// Read-only handler for @timer — reports the boss respawn timers currently being
// tracked (BossTimerStore), gated by the QueryBossTimers permission.
//   @timer          — every active (non-expired) timer on the active realm.
//   @timer <name>   — active timers whose boss name contains <name> (substring);
//                     "expired" when the query matches no active timer (we don't
//                     currently hold one).
// One reply line per boss: "<name> - full 2h14m, next -20% 1h47m, -10% 2h01m, -5% 2h08m",
// where "next" lists every un-passed early spawn window for the realm, soonest first
// (Paradigm -20% / -10% / -5%, Stock the single 87.5%); windows drop off the list as they
// pass, and once all have passed the line is just "<name> - full <t>". Cleanup bosses read
// "<name> - dead, cleanup in <t>". ASCII only — the reply rides the BBS wire, where a
// Unicode minus degrades to '?'.
// On a realm with personal boss spawns the character's own flags (the `spawns` list,
// BossMarks) are reported with the timers: the boss can't be fought or summoned by
// them until the flag ends, whether or not it has respawned (GAME_MECHANICS "Personal
// boss spawns, marks and lootboxes"). A boss with both reads "<name> - flag <t>, full
// ...", one with only a flag "<name> - flag <t>", and the list runs by whichever of
// the two ends later, soonest first.
public sealed class BossTimerQueryHandler : IDisposable
{
    // Cap on reply lines so a @timer with many active timers can't flood the
    // channel; the overflow is summarised as a final "N more…" line.
    private const int MaxLines = 5;

    // @timer sync flood guard: at most this many timers per sync response, and a
    // conservative per-line character budget for the compressed blob so the wrapped
    // wire line ("/name {@timerdata i/n <blob>}") stays well under the game's
    // chat-line limit. (120 is deliberately safe; can be raised once the exact limit
    // is confirmed.)
    private const int MaxSyncRecords = 60;
    private const int MaxBlobCharsPerLine = 120;

    // The chat token a sync RESPONSE rides on. Registered ignored in AppServices (via
    // this const, not an inline literal here) so the remote engine swallows it instead
    // of bouncing "{command invalid}"; the requester scrapes it on its own ChatRouter
    // subscription. Keeping the RegisterIgnored out of this constructor also keeps the
    // literal off the RemoteCommandCatalog coverage scan (constructor-only).
    public const string SyncResponseToken = "@timerdata";

    private readonly RemoteCommandManager _engine;
    private readonly BossStore _bosses;
    private readonly BossTimerStore _timers;
    private readonly GameDataCache _gameData;
    private readonly LogService? _log;
    // The character's running flags by species key (BossMarks.Running); empty on a
    // realm without personal boss spawns. Unbound, there are none.
    private readonly Func<IReadOnlyList<(string Key, TimeSpan? Left)>> _flags;
    private bool _disposed;

    public BossTimerQueryHandler(
        RemoteCommandManager engine, BossStore bosses, BossTimerStore timers, GameDataCache gameData,
        LogService? log = null, Func<IReadOnlyList<(string Key, TimeSpan? Left)>>? flags = null)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(bosses);
        ArgumentNullException.ThrowIfNull(timers);
        ArgumentNullException.ThrowIfNull(gameData);
        _engine = engine;
        _bosses = bosses;
        _timers = timers;
        _gameData = gameData;
        _log = log;
        _flags = flags ?? (() => []);

        if (!RemoteCommandCatalog.TryGetCategory("@timer", out PlayerRemoteControls category))
            throw new InvalidOperationException(
                "RemoteCommandCatalog missing entry for '@timer'. Add it to the Map before registering.");
        _engine.RegisterHandler("@timer", category, OnTimer);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _engine.UnregisterHandler("@timer");
    }

    private void OnTimer(RemoteCommandContext ctx)
    {
        // `@timer sync` is a distinct verb: reply with this client's active timers,
        // compressed, for the requester to fold in — not the human-readable report.
        // Gated by the same QueryBossTimers permission as the rest of @timer.
        if (ctx.Args.Count > 0 && ctx.Args[0].Equals("sync", StringComparison.OrdinalIgnoreCase))
        {
            OnSyncRequest(ctx);
            return;
        }

        RealmType realm = _gameData.ActiveRealm;
        string query = string.Join(' ', ctx.Args).Trim();

        List<string> lines = Report(realm)
            .Where(r => query.Length == 0 || r.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Select(r => r.Line)
            .ToList();

        if (lines.Count == 0)
        {
            // A specific query we don't currently hold reads as "expired"; the
            // bare form just reports the empty tracking set.
            ctx.Reply(query.Length > 0 ? "expired" : "no boss timers active");
            return;
        }

        // One reply line per boss, so a multi-match (@timer dragon → two dragons)
        // lands as separate lines on the reply channel. Cap the count so a @timer
        // with many active timers can't flood the channel; the last line summarises
        // the overflow (naming the keyword when one was given).
        foreach (string line in lines.Take(MaxLines)) ctx.Reply(line);
        int extra = lines.Count - MaxLines;
        if (extra > 0)
            ctx.Reply(query.Length > 0
                ? $"{extra} more timers matching '{query}' - refine your search"
                : $"{extra} more active timers - add a keyword to filter");
    }

    // Every boss with a running timer or flag, soonest first by whichever ends later.
    // A flag whose time isn't known (only a Petrified tag told us) sorts last.
    private List<(string Name, string Line)> Report(RealmType realm)
    {
        var flags = new Dictionary<string, TimeSpan?>();
        foreach ((string key, TimeSpan? left) in _flags()) flags[key] = left;

        // Two list entries of one species share its flag, so a flag is dropped from the
        // flag-only lines only after every timer line has taken it.
        var report = new List<(string Name, string Line, TimeSpan Ends)>();
        var onTimerLines = new HashSet<string>();
        foreach ((BossDef def, BossWindowState state) in _timers.ActiveTimers(realm))
        {
            string key = BossMarks.KeyOf(def.MatchName);
            string tail = Format(def, state, realm);
            if (!flags.TryGetValue(key, out TimeSpan? flag))
            {
                report.Add((def.Name, $"{def.Name} - {tail}", state.FullRemaining));
                continue;
            }
            onTimerLines.Add(key);
            report.Add((def.Name, $"{def.Name} - {FlagText(flag)}, {tail}", Later(flag, state.FullRemaining)));
        }
        if (flags.Count > onTimerLines.Count)
        {
            var named = _bosses.ResolveForRealm(realm)
                .GroupBy(d => BossMarks.KeyOf(d.MatchName))
                .ToDictionary(g => g.Key, g => g.First().Name);
            foreach ((string key, TimeSpan? flag) in flags.Where(f => !onTimerLines.Contains(f.Key)))
            {
                string name = named.GetValueOrDefault(key, key);
                report.Add((name, $"{name} - {FlagText(flag)}", Later(flag, TimeSpan.Zero)));
            }
        }
        return report.OrderBy(r => r.Ends).Select(r => (r.Name, r.Line)).ToList();
    }

    private static string FlagText(TimeSpan? flag) => flag is { } left
        ? $"flag {BossTimerMath.FormatHours(left.TotalHours)}"
        : "flag, time left unknown";

    private static TimeSpan Later(TimeSpan? flag, TimeSpan timer) =>
        flag is { } left ? (left > timer ? left : timer) : TimeSpan.MaxValue;

    // Reply to `@timer sync` with this client's active timers, encoded compactly and
    // chunked to fit the wire: `@timerdata <i>/<n> <blob>`. Only the raw identity +
    // killed-at travels — the requester recomputes windows locally. No correlation token:
    // every reply line carries the responder's name, so a shared gang/local channel just
    // yields one set per responder. Reply routes back on the channel the request arrived on.
    private void OnSyncRequest(RemoteCommandContext ctx)
    {
        // No channel check here: a timer sync may go by every channel a remote
        // command can arrive by (TransferChannels), so there is none to refuse.
        // How often one is answered on the broadcast channel is the engine's to
        // bound, with everything else said there (BroadcastAnswerBudget).
        RealmType realm = _gameData.ActiveRealm;

        List<BossTimerSyncRecord> records = new();
        foreach ((BossDef def, _) in _timers.ActiveTimers(realm))
        {
            if (_timers.KilledAt(def.Name) is not { } killed) continue;
            records.Add(new BossTimerSyncRecord(def.MonsterNumber, def.Name, killed));
            if (records.Count >= MaxSyncRecords) break;   // flood guard
        }

        string payload = BossTimerSyncCodec.Encode(records);
        IReadOnlyList<string> chunks = BossTimerSyncCodec.Chunk(payload, MaxBlobCharsPerLine);
        for (int i = 0; i < chunks.Count; i++)
            ctx.Reply($"{SyncResponseToken} {i + 1}/{chunks.Count} {chunks[i]}");
        string sent = records.Count == 0 ? "(no active timers)"
            : string.Join(", ", records.Select(r => r.Describe()));
        _log?.Info("BossTimerSync",
            $"answered @timer sync from {ctx.Sender} on {ctx.Channel}: {records.Count} timer(s) in {chunks.Count} line(s): {sent}");
    }

    // What follows "<name> - " for a running timer.
    private string Format(BossDef def, BossWindowState state, RealmType realm)
    {
        string full = BossTimerMath.FormatHours(state.FullRemaining.TotalHours);
        // Cleanup bosses report a DEAD state + time to the next cleanup, not a
        // percentage window.
        if (state.NextLabel == "cleanup")
            return $"dead, cleanup in {full}";
        // Every un-passed early spawn window, soonest first — Paradigm lists all three
        // (-20% / -10% / -5%), Stock its single 87.5%. Empty once every early point has
        // passed, so the two values coincide and we report just the full timer.
        var windows = _timers.EarlyWindowsFor(def, realm);
        if (windows.Count == 0)
            return $"full {full}";
        string next = string.Join(", ",
            windows.Select(w => $"{w.Label} {BossTimerMath.FormatHours(w.Remaining.TotalHours)}"));
        return $"full {full}, next {next}";
    }
}
