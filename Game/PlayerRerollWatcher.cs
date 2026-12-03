using MudPlay.Services;
using MudPlay.Services.Patterns;

namespace MudPlay.Game;

// Anomaly's "<name> has rerolled and left the Realm." means the character was deleted,
// and the name may come back as another race and class (user, 2026-12-03). What we
// had stored about that character is then wrong: its record is cleared, keeping how we
// stand with the person and our settings for them, and it leaves the toplist captures.
public sealed class PlayerRerollWatcher : IDisposable
{
    private const string LogCategory = "Players";

    private readonly IDisposable _sub;
    private readonly PlayerDatabase _players;
    private readonly LeaderboardSnapshotStore _leaderboards;
    private readonly Func<DateTime> _utcNow;
    private readonly LogService? _log;

    public PlayerRerollWatcher(MessageRouter router, PlayerDatabase players, LeaderboardSnapshotStore leaderboards,
        Func<DateTime>? utcNow = null, LogService? log = null)
    {
        ArgumentNullException.ThrowIfNull(router);
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(leaderboards);
        _players = players;
        _leaderboards = leaderboards;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
        _log = log;
        _sub = router.Subscribe(KnownPatterns.PlayerRerolled, OnRerolled);
    }

    private void OnRerolled(MatchResult match)
    {
        if (match.Groups.Count < 1 || match.Groups[0] is not { Length: > 0 } name) return;
        bool forgot = _players.ForgetCharacter(name, _utcNow());
        int rows = _leaderboards.RemoveHero(name);
        _log?.Info(LogCategory, $"'{name}' rerolled: "
            + (forgot ? "their character's record cleared (relationship and settings kept)" : "no record of them")
            + $", {rows} toplist row(s) removed");
    }

    public void Dispose() => _sub.Dispose();
}
