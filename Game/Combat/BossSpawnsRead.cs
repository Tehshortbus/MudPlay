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
// The charge part after the marks (the bank, what is available, the timed charge's
// countdown) is kept as Charges, and ListingDone fires once a listing has been read
// to its end, for a remote request (Ask) that waits on a fresh one.
public sealed class BossSpawnsRead : IDisposable
{
    public const string Command = "spawns";

    private readonly MessageRouter _router;
    private readonly Func<bool> _personalSpawns;
    private readonly Func<bool> _held;
    private readonly Action<string> _send;
    private readonly LogService? _log;
    private readonly Func<DateTimeOffset> _now;
    private readonly List<(string Monster, TimeSpan Left)> _rows = new();
    private bool _owed;
    private bool _collecting;
    private bool _listing;
    private SummonCharges? _reading;
    private bool _disposed;

    // Every mark the listing showed; a mark it leaves out has ended.
    public event Action<IReadOnlyList<(string Monster, TimeSpan Left)>>? Listed;

    // A listing has been read to its end, the charge part included.
    public event Action? ListingDone;

    // The charge part of the last listing read; null until one is.
    public SummonCharges? Charges { get; private set; }

    // held: nothing may be sent now (not in the game, the send gate held, info polls
    // blocked); the read stays owed until Retry.
    public BossSpawnsRead(MessageRouter router, Func<bool> personalSpawns, Func<bool> held, Action<string> send,
        LogService? log = null, Func<DateTimeOffset>? now = null)
    {
        _router = router ?? throw new ArgumentNullException(nameof(router));
        _personalSpawns = personalSpawns ?? throw new ArgumentNullException(nameof(personalSpawns));
        _held = held ?? throw new ArgumentNullException(nameof(held));
        _send = send ?? throw new ArgumentNullException(nameof(send));
        _log = log;
        _now = now ?? (() => DateTimeOffset.UtcNow);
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

    // A fresh listing for a remote request: sent now if it may be, and false when it
    // can't go out (the read at entering the game is held the same way).
    public bool Ask(string why)
    {
        if (!_personalSpawns() || _held()) return false;
        _log?.Info(BossSpawnWatcher.LogCategory, $"reading the marks and charges with `spawns` ({why})");
        _send(Command);
        return true;
    }

    private void OnLine(LineExtractor.EmittedLine line)
    {
        if (line.IsPromptLine)
        {
            if (_collecting) Finish();
            // The listing ended with no charge part: the realm has none.
            if (_listing) Done(_reading ?? new SummonCharges(Offered: false, ReadAt: _now()));
            return;
        }
        string text = line.Text;
        if (BossSpawnLines.IsSpawnsHeader(text))
        {
            _collecting = true;
            _listing = true;
            _reading = null;
            _rows.Clear();
            return;
        }
        if (BossSpawnLines.IsSpawnsNone(text))
        {
            _listing = true;
            _reading = null;
            _rows.Clear();
            Finish();
            return;
        }
        if (BossSpawnLines.IsSpawnsCharges(text))
        {
            if (_collecting) Finish();
            _listing = true;
            _reading = new SummonCharges(Offered: true, ReadAt: _now());
            return;
        }
        if (_reading is { } charges)
        {
            ReadCharges(charges, text);
            return;
        }
        if (!_collecting) return;
        if (text.Trim().Length == 0) Finish();
        else if (BossSpawnLines.TrySpawnsRow(text, out string monster, out TimeSpan left)) _rows.Add((monster, left));
    }

    // The charge part's rows; `Total available summon charges:` is its last.
    private void ReadCharges(SummonCharges charges, string text)
    {
        if (BossSpawnLines.TryNextTimedCharge(text, out TimeSpan? next, out string note))
        {
            _reading = charges with { TimedRow = true, NextTimed = next, NextTimedNote = note };
        }
        else if (BossSpawnLines.TryChargeCount(text, out bool banked, out int have, out int max))
        {
            if (banked)
            {
                _reading = charges with { Banked = have, BankSize = max };
                return;
            }
            Done(charges with { Available = have, AvailableMax = max });
        }
    }

    private void Done(SummonCharges charges)
    {
        _listing = false;
        _reading = null;
        Charges = charges;
        _log?.Info(BossSpawnWatcher.LogCategory, "`spawns` charges: " + Describe(charges, charges.ReadAt));
        ListingDone?.Invoke();
    }

    // The charges as the game gave them, the timed charge's countdown run on to now:
    // for the log, the bug report and @spawns.
    public static string Describe(SummonCharges? charges, DateTimeOffset now)
    {
        if (charges is null) return "not read yet";
        if (!charges.Offered) return "none on this realm";
        List<string> parts = new();
        if (charges.Banked is { } banked) parts.Add($"{banked}/{charges.BankSize} banked");
        if (charges.Available is { } available) parts.Add($"{available}/{charges.AvailableMax} available");
        if (charges.TimedRow)
        {
            string note = charges.NextTimedNote.Length > 0 ? $" ({charges.NextTimedNote})" : "";
            // `Now!` is a charge finished and waiting; a countdown run out since the
            // listing is one the game has given or is about to.
            TimeSpan? left = charges.NextTimed - (now - charges.ReadAt);
            parts.Add(charges.NextTimed is null ? $"next timed charge now{note}"
                : left is { } l && l > TimeSpan.Zero ? $"next timed charge in {BossSpawnLines.Describe(l)}{note}"
                : "next timed charge due");
        }
        return parts.Count == 0 ? "no charge rows" : string.Join(", ", parts);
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
