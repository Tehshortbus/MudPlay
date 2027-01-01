using MudPlay.Game.Combat;
using MudPlay.Game.Map;
using MudPlay.Models.GameData;
using MudPlay.Services;

namespace MudPlay.Game.Remote;

// Read-only handler for @spawns, on a realm with personal boss spawns: the spawn flags
// the character holds and their summon charges, what the game's `spawns` shows
// (GAME_MECHANICS "Personal boss spawns, marks and lootboxes"). Gated by
// QueryBossTimers, beside @timer.
//   "flags: crimson mist 29m, huge basilisk 32m, ..." — soonest first, over as many
//     lines as they take; "no spawn flags" with none.
//   "charges: 1/1 banked, 1/1 available, next timed charge in 2d 22h 59m".
// The charge part changes as the character plays, so each request sends `spawns` and
// answers once the listing has been read, or after ListingWait if none comes. When
// `spawns` can't be sent now (out of the game, the send gate held) it answers at once
// from the last listing, the timed charge's countdown run on to now. Requests that
// arrive while a read is out share it. ASCII only — the reply rides the BBS wire.
public sealed class SpawnsQueryHandler : IDisposable
{
    private static readonly TimeSpan ListingWait = TimeSpan.FromSeconds(8);

    // Keeps a flags line well inside the game's chat-line limit.
    private const int MaxLineChars = 150;

    private readonly RemoteCommandManager _engine;
    private readonly BossSpawnsRead _spawns;
    private readonly Func<bool> _personalSpawns;
    private readonly Func<IReadOnlyList<(string Key, TimeSpan? Left)>> _flags;
    private readonly Func<DateTimeOffset> _now;
    private readonly Func<TimeSpan, Action, IDisposable> _arm;
    private readonly LogService? _log;
    private readonly List<RemoteCommandContext> _waiting = new();
    private IDisposable? _timeout;
    private bool _disposed;

    // flags: the character's running flags by species key (BossMarks.Running).
    public SpawnsQueryHandler(RemoteCommandManager engine, BossSpawnsRead spawns, Func<bool> personalSpawns,
        Func<IReadOnlyList<(string Key, TimeSpan? Left)>> flags, Func<DateTimeOffset>? now = null,
        Func<TimeSpan, Action, IDisposable>? arm = null, LogService? log = null)
    {
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _spawns = spawns ?? throw new ArgumentNullException(nameof(spawns));
        _personalSpawns = personalSpawns ?? throw new ArgumentNullException(nameof(personalSpawns));
        _flags = flags ?? throw new ArgumentNullException(nameof(flags));
        _now = now ?? (() => DateTimeOffset.UtcNow);
        _arm = arm ?? DispatcherTicks.Once;
        _log = log;

        if (!RemoteCommandCatalog.TryGetCategory("@spawns", out PlayerRemoteControls category))
            throw new InvalidOperationException(
                "RemoteCommandCatalog missing entry for '@spawns'. Add it to the Map before registering.");
        _engine.RegisterHandler("@spawns", category, OnSpawns);
        _spawns.ListingDone += OnListingDone;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _engine.UnregisterHandler("@spawns");
        _spawns.ListingDone -= OnListingDone;
        _timeout?.Dispose();
        _waiting.Clear();
    }

    // For the bug report: the requests waiting on a listing.
    public string? DescribePending() => _waiting.Count == 0 ? null
        : $"{_waiting.Count} request(s) waiting on a `spawns` listing";

    private void OnSpawns(RemoteCommandContext ctx)
    {
        if (!_personalSpawns())
        {
            ctx.Reply("no personal boss spawns on this realm");
            return;
        }
        _waiting.Add(ctx);
        if (_waiting.Count > 1) return;
        if (!_spawns.Ask($"@spawns from {ctx.Sender}"))
        {
            _log?.Info(BossSpawnWatcher.LogCategory, $"@spawns: `spawns` can't be sent now, answering from the last listing");
            AnswerAll();
            return;
        }
        _timeout = _arm(ListingWait, () =>
        {
            _timeout = null;
            if (_waiting.Count == 0) return;
            _log?.Warn(BossSpawnWatcher.LogCategory,
                $"@spawns: no `spawns` listing in {ListingWait.TotalSeconds:0}s, answering from the last one");
            AnswerAll();
        });
    }

    private void OnListingDone()
    {
        if (_waiting.Count > 0) AnswerAll();
    }

    private void AnswerAll()
    {
        _timeout?.Dispose();
        _timeout = null;
        List<string> lines = Report();
        foreach (RemoteCommandContext ctx in _waiting)
            foreach (string line in lines) ctx.Reply(line);
        _waiting.Clear();
    }

    private List<string> Report()
    {
        List<string> flags = _flags()
            .OrderBy(f => f.Left ?? TimeSpan.MaxValue)
            .Select(f => f.Left is { } left
                ? $"{f.Key} {BossTimerMath.FormatHours(left.TotalHours)}"
                : $"{f.Key} (time left unknown)")
            .ToList();
        List<string> lines = flags.Count == 0 ? ["no spawn flags"] : Pack("flags: ", flags);
        lines.Add("charges: " + BossSpawnsRead.Describe(_spawns.Charges, _now()));
        return lines;
    }

    // The flags, comma-joined, over as few lines as fit.
    private static List<string> Pack(string lead, List<string> items)
    {
        List<string> lines = new();
        string current = lead;
        foreach (string item in items)
        {
            string next = current.Length == lead.Length ? current + item : current + ", " + item;
            if (next.Length > MaxLineChars && current.Length > lead.Length)
            {
                lines.Add(current);
                next = lead + item;
            }
            current = next;
        }
        lines.Add(current);
        return lines;
    }
}
