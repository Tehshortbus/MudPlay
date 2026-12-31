using MudPlay.Services;
using MudPlay.Terminal;

namespace MudPlay.Game.Combat;

// `spawns` on a realm with personal boss spawns lists every boss mark the character
// holds, with its time left (GAME_MECHANICS "Personal boss spawns, marks and
// lootboxes"). It is sent once each time the character enters the game on a realm
// ticked Experimental, so the marks are known before any boss is met; a listing is
// read whenever it comes, typed or sent, and `You have no active boss spawn flags.`
// is a listing of none. Only there: elsewhere the word falls through to `say`. Lines
// are read on the UI thread.
public sealed class BossSpawnsRead : IDisposable
{
    public const string Command = "spawns";

    private readonly MessageRouter _router;
    private readonly Func<bool> _personalSpawns;
    private readonly Func<bool> _held;
    private readonly Action<string> _send;
    private readonly LogService? _log;
    private readonly List<(string Monster, TimeSpan Left)> _rows = new();
    private bool _owed;
    private bool _collecting;
    private bool _disposed;

    // Every mark the listing showed; a mark it leaves out has ended.
    public event Action<IReadOnlyList<(string Monster, TimeSpan Left)>>? Listed;

    // held: nothing may be sent now (not in the game, the send gate held, info polls
    // blocked); the read stays owed until Retry.
    public BossSpawnsRead(MessageRouter router, Func<bool> personalSpawns, Func<bool> held, Action<string> send,
        LogService? log = null)
    {
        _router = router ?? throw new ArgumentNullException(nameof(router));
        _personalSpawns = personalSpawns ?? throw new ArgumentNullException(nameof(personalSpawns));
        _held = held ?? throw new ArgumentNullException(nameof(held));
        _send = send ?? throw new ArgumentNullException(nameof(send));
        _log = log;
        _router.LineDispatched += OnLine;
    }

    public bool Owed => _owed;

    public void OnEnteredGame()
    {
        if (!_personalSpawns()) return;
        _owed = true;
        Retry();
    }

    public void Retry()
    {
        if (!_owed || _held()) return;
        if (!_personalSpawns())
        {
            _owed = false;
            return;
        }
        _owed = false;
        _log?.Info(BossSpawnWatcher.LogCategory, "entered the game on a realm with personal boss spawns: reading the marks with `spawns`");
        _send(Command);
    }

    private void OnLine(LineExtractor.EmittedLine line)
    {
        if (line.IsPromptLine)
        {
            if (_collecting) Finish();
            return;
        }
        string text = line.Text;
        if (BossSpawnLines.IsSpawnsHeader(text))
        {
            _collecting = true;
            _rows.Clear();
            return;
        }
        if (BossSpawnLines.IsSpawnsNone(text))
        {
            _rows.Clear();
            Finish();
            return;
        }
        if (!_collecting) return;
        if (text.Trim().Length == 0 || BossSpawnLines.IsSpawnsCharges(text)) Finish();
        else if (BossSpawnLines.TrySpawnsRow(text, out string monster, out TimeSpan left)) _rows.Add((monster, left));
    }

    private void Finish()
    {
        _collecting = false;
        List<(string, TimeSpan)> rows = new(_rows);
        _rows.Clear();
        _log?.Info(BossSpawnWatcher.LogCategory, rows.Count == 0
            ? "`spawns` listed no marks"
            : $"`spawns` listed {rows.Count} mark(s): " + string.Join(", ", rows.Select(r => $"{r.Item1} {BossSpawnLines.Describe(r.Item2)}")));
        Listed?.Invoke(rows);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _router.LineDispatched -= OnLine;
    }
}
