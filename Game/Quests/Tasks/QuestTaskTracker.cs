using System.Text;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Terminal;

namespace MudPlay.Game.Quests.Tasks;

// Keeps the character's Anomaly task ledger (CharacterProfile.QuestTasks) from the
// server's own `quest` reply (GAME_MECHANICS "Anomaly daily and weekly tasks"): the
// task under way and its counts, the dailies left today, and the resets, which the
// server states as countdowns. A task is seen turned in when a read after `turn in`
// (or one whose count of dailies left has dropped) no longer shows it, and given up when
// a read after `abandon daily` / `abandon weekly` no longer shows it. The client may
// send `quest` by itself (user, 2026-12-03): on entering the game, when Quest Status
// asks, and a moment after an `accept` or a `turn in`. Only for game data that has task
// givers, which only Anomaly's has.
public sealed class QuestTaskTracker
{
    public const string LogCategory = "QuestTasks";
    // Five dailies a day across every giver (user, 2026-12-03).
    public const int DailiesPerDay = 5;

    // After an accept or a turn-in, before the read: the game's own reply lands first.
    public TimeSpan ReadDelay { get; set; } = TimeSpan.FromSeconds(2);
    // How long after `quest` goes out its reply is read as one.
    public TimeSpan ReplyWindow { get; set; } = TimeSpan.FromSeconds(6);
    // A reply whose last line never comes (a wording not yet seen) is read this long after
    // its first, or at MaxReplyLines.
    public TimeSpan ReplyIdle { get; set; } = TimeSpan.FromSeconds(1);
    private const int MaxReplyLines = 30;

    private readonly GameDataCache _gameData;
    private readonly ProfileService _profile;
    private readonly Action<string> _send;
    private readonly Func<bool> _inGame;
    private readonly Func<DateTimeOffset> _now;
    private readonly Func<TimeSpan, Action, IDisposable> _schedule;
    private readonly LogService? _log;
    private LineExtractor? _lines;

    private DateTimeOffset _armedUntil = DateTimeOffset.MinValue;
    private List<string>? _reply;
    private bool _turnInSent;
    private bool _abandonSent;
    private bool _readPending;

    public QuestTaskTracker(GameDataCache gameData, ProfileService profile, Action<string> send, Func<bool> inGame,
        Func<DateTimeOffset> now, Func<TimeSpan, Action, IDisposable>? schedule = null, LogService? log = null)
    {
        _gameData = gameData ?? throw new ArgumentNullException(nameof(gameData));
        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        _send = send ?? throw new ArgumentNullException(nameof(send));
        _inGame = inGame ?? throw new ArgumentNullException(nameof(inGame));
        _now = now ?? throw new ArgumentNullException(nameof(now));
        _schedule = schedule ?? DispatcherTicks.Once;
        _log = log;
    }

    public IReadOnlyList<QuestTaskGiver> Givers => QuestTaskCatalog.Read(_gameData);

    public bool HasTasks => Givers.Count > 0;

    // The ledger changed: a read, a count, a reset.
    public event Action? Changed;

    // A giver turned an ask, an accept or a turn-in away: the line as the game printed it.
    public event Action<string>? Refused;

    // Bound per connection, so the previous extractor is let go.
    public void AttachLineExtractor(LineExtractor lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (ReferenceEquals(_lines, lines)) return;
        if (_lines is not null) _lines.LineEmitted -= OnEmitted;
        _lines = lines;
        _lines.LineEmitted += OnEmitted;
    }

    // The character's ledger, its resets applied; null with no character loaded.
    public QuestTaskLedger? Ledger()
    {
        if (_profile.Current is not { } character || character.QuestTasks is not { } ledger) return null;
        if (Expire(ledger)) Save();
        return ledger;
    }

    // The loop this character runs for a task in place of the run's own steps
    // (CharacterProfile.QuestTaskLoops), null for the run's own.
    public string? LoopFor(QuestTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        return _profile.Current?.QuestTaskLoops is { } loops && loops.TryGetValue(LoopKey(task), out string? loop)
            && !string.IsNullOrWhiteSpace(loop) ? loop : null;
    }

    // Sets it; null or blank puts the run's own steps back.
    public void SetLoop(QuestTask task, string? loop)
    {
        ArgumentNullException.ThrowIfNull(task);
        if (_profile.Current is not { } character) return;
        string key = LoopKey(task);
        if (string.IsNullOrWhiteSpace(loop))
        {
            if (character.QuestTaskLoops?.Remove(key) != true) return;
            if (character.QuestTaskLoops.Count == 0) character.QuestTaskLoops = null;
            _log?.Info(LogCategory, $"{task.Name} ({task.Giver}) runs on the run's own steps again.");
        }
        else
        {
            loop = loop.Trim();
            (character.QuestTaskLoops ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase))[key] = loop;
            _log?.Info(LogCategory, $"{task.Name} ({task.Giver}) runs on the loop '{loop}' in place of the run's own steps.");
        }
        Save();
    }

    // The giver with the task: two givers' tasks may share a name.
    private static string LoopKey(QuestTask task) => $"{task.Giver}|{task.Name}";

    // Asks the server for the ledger now. Nothing outside the game or on data with no tasks.
    public void Refresh(string why)
    {
        if (!HasTasks || !_inGame()) return;
        _log?.Debug(LogCategory, $"Reading the task ledger (`quest`): {why}.");
        _armedUntil = _now() + ReplyWindow;
        _send("quest");
    }

    public void OnEnteredGame() => ReadSoon("entered the game");

    // Every line that goes out: `quest` (anyone's) arms the reply; `accept` and `turn in`
    // have the ledger read again once the game has answered.
    public void ObserveOutbound(ReadOnlySpan<byte> data)
    {
        if (data.Length is 0 or > 128 || !HasTasks) return;
        foreach (string raw in Encoding.Latin1.GetString(data).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            string line = raw.Trim();
            if (line.Equals("quest", StringComparison.OrdinalIgnoreCase)) _armedUntil = _now() + ReplyWindow;
            else if (line.Equals("turn in", StringComparison.OrdinalIgnoreCase))
            {
                _turnInSent = true;
                ReadSoon("a turn-in");
            }
            else if (line.StartsWith("accept ", StringComparison.OrdinalIgnoreCase)) ReadSoon("a task accepted");
            else if (line.StartsWith("abandon ", StringComparison.OrdinalIgnoreCase))
            {
                _abandonSent = true;
                ReadSoon("a task given up");
            }
        }
    }

    private void OnEmitted(LineExtractor.EmittedLine line) => OnLine(line.Text);

    public void OnLine(string text)
    {
        string line = text.TrimEnd();
        if (_reply is { } reply)
        {
            reply.Add(line);
            if (QuestTaskReplyParser.EndsReply(line) || reply.Count >= MaxReplyLines) Finish();
            return;
        }
        if (_now() <= _armedUntil && QuestTaskReplyParser.StartsReply(line))
        {
            List<string> started = new() { line };
            _reply = started;
            _schedule(ReplyIdle, () =>
            {
                if (ReferenceEquals(_reply, started)) Finish();
            });
            return;
        }
        if (QuestTaskReplyParser.TryParseProgress(line, out string label, out int done, out int wanted)) Count(label, done, wanted);
        else if (QuestTaskReplyParser.TryParseTaskDone(line, out string name)) Completed(name);
        else if (QuestTaskReplyParser.IsRefusal(line))
        {
            _log?.Info(LogCategory, $"A giver refused: {line}");
            Refused?.Invoke(line);
            // What the ledger holds may be behind the game's (five dailies done before
            // the client read them): read it again.
            ReadSoon("a giver refused");
        }
    }

    private void ReadSoon(string why)
    {
        if (_readPending || !HasTasks) return;
        _readPending = true;
        _schedule(ReadDelay, () =>
        {
            _readPending = false;
            Refresh(why);
        });
    }

    private void Finish()
    {
        if (_reply is not { } lines) return;
        _reply = null;
        _armedUntil = DateTimeOffset.MinValue;
        if (_profile.Current is not { } character) return;
        QuestTaskReading reading = QuestTaskReplyParser.Parse(lines);
        QuestTaskLedger ledger = character.QuestTasks ??= new QuestTaskLedger();
        Expire(ledger);
        bool turnedIn = _turnInSent, abandoned = _abandonSent;
        _turnInSent = _abandonSent = false;

        // The daily under way is gone: given up after an abandon; else, after a turn-in or
        // with one fewer left, done.
        if (ledger.Daily is { } was && !SameTask(was, reading.Daily))
        {
            if (abandoned)
            {
                if (!ledger.AbandonedToday.Contains(was.Name)) ledger.AbandonedToday.Add(was.Name);
                _log?.Info(LogCategory, $"Daily task given up: {was.Name} ({was.Giver}).");
            }
            else if ((turnedIn || reading.DailiesLeft < ledger.DailiesLeft) && !ledger.DoneToday.Contains(was.Name))
            {
                ledger.DoneToday.Add(was.Name);
                _log?.Info(LogCategory, $"Daily task done: {was.Name} ({was.Giver}).");
            }
        }
        if (ledger.Weekly is { } weekly && !SameTask(weekly, reading.Weekly) && (turnedIn || abandoned))
        {
            if (abandoned) ledger.WeeklyAbandoned = weekly.Name;
            else ledger.WeeklyDone = weekly.Name;
            _log?.Info(LogCategory, $"Weekly task {(abandoned ? "given up" : "done")}: {weekly.Name} ({weekly.Giver}).");
        }

        DateTimeOffset now = _now();
        ledger.Daily = reading.Daily;
        ledger.Weekly = reading.Weekly;
        if (reading.DailiesLeft is int left) ledger.DailiesLeft = left;
        if (reading.DailyReset is { } daily) ledger.DailyResetAt = now + daily;
        if (reading.WeeklyReset is { } week) ledger.WeeklyResetAt = now + week;
        ledger.ReadAt = now;
        _log?.Info(LogCategory, $"Task ledger read: {Summary(ledger)}.");
        Save();
        Changed?.Invoke();
    }

    // A step of the task under way counted (`giant rats killed: 19 of 25.`).
    private void Count(string label, int done, int wanted)
    {
        if (_profile.Current?.QuestTasks is not { } ledger) return;
        foreach (QuestTaskProgress task in new[] { ledger.Daily, ledger.Weekly }.OfType<QuestTaskProgress>())
            if (task.Goals.FirstOrDefault(g => g.Label.Equals(label, StringComparison.OrdinalIgnoreCase)) is { } goal)
            {
                goal.Done = done;
                goal.Wanted = wanted;
                _log?.Debug(LogCategory, $"{task.Name}: {label} {done} of {wanted}.");
                Changed?.Invoke();
                return;
            }
    }

    // Every goal of the task under way is met (`Vermin Control is done. Return to … and
    // type TURN IN.`): the run goes to turn it in without waiting on a read.
    private void Completed(string name)
    {
        if (_profile.Current?.QuestTasks is not { } ledger) return;
        if (new[] { ledger.Daily, ledger.Weekly }.OfType<QuestTaskProgress>()
                .FirstOrDefault(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is not { } task)
            return;
        foreach (QuestTaskGoal goal in task.Goals) goal.Done = Math.Max(goal.Done, goal.Wanted);
        _log?.Info(LogCategory, $"{task.Name}: every goal done; it's to be turned in.");
        Save();
        Changed?.Invoke();
    }

    // The resets that have come since the ledger was read: the dailies done are cleared
    // and five are left again; the weekly done is cleared. Each reset rolls on to the
    // next (a day, a week), so a client not connected at the reset still applies it.
    private bool Expire(QuestTaskLedger ledger)
    {
        DateTimeOffset now = _now();
        bool changed = false;
        if (ledger.DailyResetAt is { } daily && daily <= now)
        {
            ledger.DoneToday.Clear();
            ledger.AbandonedToday.Clear();
            ledger.DailiesLeft = DailiesPerDay;
            ledger.Daily = null;
            while (daily <= now) daily = daily.AddDays(1);
            ledger.DailyResetAt = daily;
            _log?.Info(LogCategory, "Daily tasks reset.");
            changed = true;
        }
        if (ledger.WeeklyResetAt is { } weekly && weekly <= now)
        {
            ledger.WeeklyDone = null;
            ledger.WeeklyAbandoned = null;
            ledger.Weekly = null;
            while (weekly <= now) weekly = weekly.AddDays(7);
            ledger.WeeklyResetAt = weekly;
            _log?.Info(LogCategory, "Weekly tasks reset.");
            changed = true;
        }
        if (changed) Changed?.Invoke();
        return changed;
    }

    private static bool SameTask(QuestTaskProgress a, QuestTaskProgress? b) =>
        b is not null && a.Name.Equals(b.Name, StringComparison.OrdinalIgnoreCase)
        && a.Giver.Equals(b.Giver, StringComparison.OrdinalIgnoreCase);

    private void Save() => _profile.Save();

    // One line for the bug report.
    public string Describe()
    {
        if (!HasTasks) return "no task givers in this game data";
        string loops = _profile.Current?.QuestTaskLoops is { Count: > 0 } picked
            ? "; your loops: " + string.Join(", ", picked.Select(kv => $"{kv.Key} → {kv.Value}"))
            : string.Empty;
        return (Ledger() is { } ledger ? Summary(ledger) : "not read yet") + loops;
    }

    private static string Summary(QuestTaskLedger ledger)
    {
        static string Task(QuestTaskProgress? t) => t is null ? "none"
            : $"{t.Name} ({string.Join(", ", t.Goals.Select(g => $"{g.Label} {g.Done}/{g.Wanted}"))})";
        return $"daily {Task(ledger.Daily)}; weekly {Task(ledger.Weekly)}; dailies left {ledger.DailiesLeft?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "?"}; "
            + $"done today {(ledger.DoneToday.Count == 0 ? "none" : string.Join(", ", ledger.DoneToday))}; "
            + $"given up today {(ledger.AbandonedToday.Count == 0 ? "none" : string.Join(", ", ledger.AbandonedToday))}; "
            + $"weekly done {ledger.WeeklyDone ?? "none"}; weekly given up {ledger.WeeklyAbandoned ?? "none"}; "
            + $"daily reset {ledger.DailyResetAt:yyyy-MM-dd HH:mm zzz}; weekly reset {ledger.WeeklyResetAt:yyyy-MM-dd HH:mm zzz}";
    }
}
