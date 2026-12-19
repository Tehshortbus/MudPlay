namespace MudPlay.Services;

// A line-capped append log persisted to a single file. Retains only the last
// MaxLines lines on disk — the tail rolls forward as new lines arrive, so a
// long-lived log can't grow without bound. Content survives process restarts:
// Open reloads the existing tail and appends continue from there.
//
// Thread-safe behind a single lock. Append does only the in-memory bookkeeping
// (add + trim) on the caller's thread, then hands the actual file write to a
// coalesced BACKGROUND flush — the whole file is still rewritten so the on-disk
// count can't overshoot the cap, but that rewrite no longer runs on the caller's
// thread. The chat / transaction pump runs on the UI thread, and a full rewrite
// per line stalled the Conversation window under heavy chat; off-loading it keeps
// the window smooth. A single-flight writer serializes writes and always persists
// the LATEST tail, so a burst of appends collapses to one rewrite and no two
// writes race. Rare operations that must be immediately visible (Close, Truncate,
// SetMaxLines) wait for the write via Flush. I/O failures (a locked file, a
// permission flap) are swallowed — a log that can't be written must never take
// down the feature it's recording — and a locked file's rewrite is tried again
// after _retryDelay. Any other write failure is logged and still
// frees the writer. Flush runs on the UI thread (profile swap, Clear chatlog, the
// line-count picker), so it hands the write to the same background writer and
// waits at most _flushWait: a stuck disk or a dead writer must never freeze the
// client.
public sealed class RollingLogFile
{
    // Long enough for any healthy rewrite of a few thousand lines, short enough
    // that a stuck disk costs a pause rather than a hang.
    private static readonly TimeSpan DefaultFlushWait = TimeSpan.FromSeconds(3);

    // How soon a rewrite another program's hold on the file refused is tried again.
    private static readonly TimeSpan DefaultRetryDelay = TimeSpan.FromSeconds(1);

    private readonly LogService _log;
    private readonly Action<string, string[]> _write;
    private readonly TimeSpan _flushWait;
    private readonly TimeSpan _retryDelay;
    private readonly object _gate = new();       // guards _lines / _path / _unwrittenPath / the flush flags
    private readonly List<string> _lines = new();
    private string? _path;
    private int _maxLines = 1;

    // The file a Close left lines unwritten for (its flush timed out), guarded by
    // _gate. _lines keeps that tail until the next Open, so reopening the same file
    // (a reload of the same character) carries on from it instead of re-reading a
    // file the stuck write may already have emptied.
    private string? _unwrittenPath;

    // True after a write failed with a non-IO error, until one succeeds: a disk
    // that keeps failing logs once, not once per line. Touched only by the
    // single-flight writer, one run at a time.
    private bool _writeFailing;

    // Single-flight flush state (guarded by _gate). _flushRunning is true while a
    // background flush is queued or running; _flushAgain records that more appends
    // landed during a write, so the writer loops once more with the newer tail.
    private bool _flushRunning;
    private bool _flushAgain;

    // Set (signalled) whenever no background flush is queued or running. Reset when a
    // flush is scheduled, set again when the writer finishes, however it ends. Flush()
    // waits on it, for at most _flushWait, so a caller that reads the file right after
    // Flush()/Close() can't race a background write that was still queued (the app
    // reads the in-memory Snapshot, so this only matters for a direct-file reader).
    private readonly System.Threading.ManualResetEventSlim _idle = new(initialState: true);

    public RollingLogFile(LogService log) : this(log, File.WriteAllLines, DefaultFlushWait) { }

    // The file write and the Flush bound are injectable so a failing or stuck disk
    // can be reproduced; the client always uses File.WriteAllLines and DefaultFlushWait.
    internal RollingLogFile(LogService log, Action<string, string[]> write, TimeSpan flushWait)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(write);
        _log = log;
        _write = write;
        _flushWait = flushWait;
        _retryDelay = DefaultRetryDelay;
    }

    public bool IsOpen
    {
        get { lock (_gate) { return _path is not null; } }
    }

    // A point-in-time copy of the retained tail, oldest line first — the same
    // lines an Open reloaded from disk. Lets a caller replay the persisted
    // history back into an in-memory store on reconnect without re-reading the
    // file itself. Always current (the in-memory tail is updated synchronously on
    // Append, even though the disk write is deferred).
    public IReadOnlyList<string> Snapshot()
    {
        lock (_gate) { return _lines.ToArray(); }
    }

    // Point the log at path with the given cap, loading any existing tail so
    // appends continue across restarts. Re-opening at a different path drops the
    // previous file's in-memory tail first. maxLines <= 0 is clamped to 1. Reopening
    // the file a timed-out Close left unwritten keeps that tail and queues its write.
    public void Open(string path, int maxLines)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        bool schedule = false;
        lock (_gate)
        {
            bool keepUnwritten = string.Equals(_unwrittenPath, path, StringComparison.Ordinal);
            _unwrittenPath = null;
            _path = path;
            _maxLines = Math.Max(1, maxLines);
            if (keepUnwritten)
            {
                TrimLocked();
                schedule = RequestFlushLocked();
            }
            else
            {
                _lines.Clear();
                try
                {
                    if (File.Exists(path))
                    {
                        foreach (string line in File.ReadLines(path)) _lines.Add(line);
                        TrimLocked();
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        if (schedule) Task.Run(BackgroundFlush);
    }

    // Stop writing; the file keeps its content on disk for the next session. Flush
    // the pending tail first, waiting for it, so a swap / disconnect never drops the
    // last appends that were still queued for the background writer.
    public void Close()
    {
        bool written = TryFlush();
        lock (_gate)
        {
            // Already closed: keep the tail an earlier timed-out Close left.
            if (_path is null) return;
            _unwrittenPath = written ? null : _path;
            _path = null;
            if (written) _lines.Clear();
        }
    }

    // Adjust the cap live (the shared line-count picker changed). Trims + flushes
    // only when the new cap actually sheds rows, waiting for the write — a settings
    // change is rare and the user expects the file trimmed at once.
    public void SetMaxLines(int maxLines)
    {
        bool trimmed;
        lock (_gate)
        {
            _maxLines = Math.Max(1, maxLines);
            trimmed = TrimLocked();
        }
        if (trimmed) Flush();
    }

    public void Append(string line)
    {
        bool schedule = false;
        lock (_gate)
        {
            if (_path is null) return;
            _lines.Add(line);
            TrimLocked();
            schedule = RequestFlushLocked();
        }
        if (schedule) Task.Run(BackgroundFlush);
    }

    // Coalesced single-flight: if a background flush is already in flight, just
    // mark that it must run again with the newer tail; otherwise claim the slot and
    // tell the caller to queue one. Only the false→true transition schedules work,
    // so there is never more than one background flush at a time.
    private bool RequestFlushLocked()
    {
        if (_flushRunning) { _flushAgain = true; return false; }
        _flushRunning = true;
        _idle.Reset();
        return true;
    }

    // Wipe the file and the in-memory tail. Driven by the user's explicit Clear
    // (Clear chatlog menu / Transaction-history Clear button), never by a session
    // boundary — the whole point of the log is to persist across those. Waits for
    // the write, as Flush does.
    public void Truncate()
    {
        // Closed: nothing to wipe, and a tail a timed-out Close kept stays for its reopen.
        lock (_gate)
        {
            if (_path is null) return;
            _lines.Clear();
        }
        Flush();
    }

    // Block until the current tail is on disk, or until _flushWait runs out. Appends
    // persist asynchronously (off the caller's thread); Flush requests a write of the
    // current tail and waits for it — used by Close / Truncate / SetMaxLines and
    // available to callers that need the file current now. The write itself runs on
    // the background writer, so the wait is the only thing that can hold the caller.
    public void Flush() => TryFlush();

    // Flush, reporting false when the wait ran out with the write still pending.
    private bool TryFlush()
    {
        string path;
        bool schedule;
        lock (_gate)
        {
            if (_path is null) return true;
            path = _path;
            schedule = RequestFlushLocked();
        }
        if (schedule) Task.Run(BackgroundFlush);
        if (_idle.Wait(_flushWait)) return true;

        // The request stays queued and the next write replaces the whole file, so a
        // still-open file catches up to the current tail once the disk answers. A
        // Close carrying on drops what was not yet written, unless the same file is
        // reopened (see Open).
        _log.Warn("SessionLog",
            $"Writing {Path.GetFileName(path)} did not finish within {_flushWait.TotalSeconds:0.#}s; " +
            "carrying on, recent lines may be unwritten");
        return false;
    }

    // The background writer. Single-flight (RequestFlushLocked) means only one runs
    // at a time; it takes _gate only briefly to snapshot the tail and check the
    // re-run flag, so an Append or a Flush (which need only _gate) is never blocked
    // by the disk I/O itself. Loops while appends keep arriving mid-write, then
    // releases the single-flight slot. The normal exits release under the same _gate
    // hold that saw no re-run pending, so an Append can't slip between the check and
    // the release; the finally frees the slot on any other way out, since a slot
    // left claimed would stall every later Flush.
    private void BackgroundFlush()
    {
        bool released = false;
        string? retry = null;
        try
        {
            while (true)
            {
                string path;
                string[] snapshot;
                lock (_gate)
                {
                    if (_path is null) { ReleaseFlushLocked(); released = true; return; }
                    path = _path;
                    snapshot = _lines.ToArray();
                    _flushAgain = false;
                }
                bool refused = !WriteToDisk(path, snapshot);
                lock (_gate)
                {
                    if (!_flushAgain)
                    {
                        ReleaseFlushLocked();
                        released = true;
                        if (refused) retry = path;
                        break;
                    }
                }
            }
        }
        finally
        {
            if (!released) lock (_gate) { ReleaseFlushLocked(); }
        }
        if (retry is not null) _ = RetryAsync(retry);
    }

    // On Windows a program reading the file (an editor, a virus scanner) can refuse
    // the rewrite. The next line would carry the missed tail, but the last lines of a
    // quiet chat may have no next line for a long time, so the rewrite is tried again
    // shortly, for as long as the file stays open and keeps refusing.
    private async Task RetryAsync(string path)
    {
        await Task.Delay(_retryDelay).ConfigureAwait(false);
        bool schedule;
        lock (_gate)
        {
            if (!string.Equals(_path, path, StringComparison.Ordinal)) return;
            schedule = RequestFlushLocked();
        }
        if (schedule) BackgroundFlush();
    }

    private void ReleaseFlushLocked()
    {
        _flushRunning = false;
        _flushAgain = false;
        _idle.Set();
    }

    // Every write replaces the whole file, so the next one carries whatever a failed
    // one missed. False when the file was busy (an IOException), the one failure
    // worth trying again by itself.
    private bool WriteToDisk(string path, string[] lines)
    {
        try
        {
            _write(path, lines);
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return true; }
        catch (Exception ex)
        {
            if (_writeFailing) return true;
            _writeFailing = true;
            _log.Error("SessionLog",
                $"Writing {Path.GetFileName(path)} failed ({ex.GetType().Name}: {ex.Message}); " +
                "recent lines may be unwritten, and further failures are not logged until a write succeeds");
            return true;
        }
        if (!_writeFailing) return true;
        _writeFailing = false;
        _log.Info("SessionLog", $"Writing {Path.GetFileName(path)} works again");
        return true;
    }

    private bool TrimLocked()
    {
        bool trimmed = false;
        while (_lines.Count > _maxLines)
        {
            _lines.RemoveAt(0);
            trimmed = true;
        }
        return trimmed;
    }
}
