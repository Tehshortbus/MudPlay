using MudPlay.Services;

namespace MudPlay.Game.Quests;

// The server's own word on a quest flag: what its checks read for the character now.
// Two sources, neither of them anything the client saved (a Complete box, a step tick):
//   • the ability package (Anomaly.Char.Abilities) while it is Active and in hand, the
//     granted part of each ability, sent whenever it changes;
//   • an `abil <flag>` asked for on demand, when the package isn't the client's to read.
// Shadow stays a comparison: its package is never read here. The package's total isn't
// either: it folds in what gear and spells add, and the game's quest checks don't.
public sealed class QuestFlagAuthority
{
    private readonly QuestFlagProbe _probe;
    private readonly Func<bool> _onAnomaly;
    private readonly Func<IReadOnlyDictionary<int, int>, bool> _mark;
    private readonly LogService? _log;
    private readonly Func<DateTimeOffset> _now;
    // One read at a time: the probe keeps a single collection.
    private readonly SemaphoreSlim _reading = new(1, 1);
    // Ability → granted value (null: carried, but not granted), as the owned package
    // last gave them. Null while the package isn't owned.
    private IReadOnlyDictionary<int, int?>? _server;
    private DateTimeOffset _serverAt;
    // Granted values not yet handed on for marking: the character wasn't known yet.
    private readonly Dictionary<int, int> _unmarked = new();

    // A flag's value as the package now has it, or as a text read just found it.
    public event Action<QuestFlagReading>? Changed;

    // What was held stopped being current.
    public event Action? Invalidated;

    // Goes up each time what was held stops being current (a lost connection, a new
    // session, another character, realm or game-data set), so a run begun before can
    // tell its readings are no longer about the same thing.
    public int Epoch { get; private set; }

    // An Anomaly server is on the other end, in the game. Nothing is asked otherwise.
    public bool OnAnomaly => _onAnomaly();

    // For the bug report.
    public string? LastFreshRead { get; private set; }

    // mark: hands granted values on to be marked on the quest log (one way), false
    // when it can't yet (no character known), so they are offered again.
    public QuestFlagAuthority(QuestFlagProbe probe, Func<bool> onAnomaly,
        Func<IReadOnlyDictionary<int, int>, bool> mark, LogService? log = null, Func<DateTimeOffset>? now = null)
    {
        _probe = probe ?? throw new ArgumentNullException(nameof(probe));
        _onAnomaly = onAnomaly ?? throw new ArgumentNullException(nameof(onAnomaly));
        _mark = mark ?? throw new ArgumentNullException(nameof(mark));
        _log = log;
        _now = now ?? (static () => DateTimeOffset.Now);
    }

    // True while a read of its own is gathering replies: QuestFlagReadout leaves
    // those lines to it.
    public bool IsReading => _probe.IsCollecting;

    // True while the package is the source.
    public bool FollowsServerPackage => _server is not null;

    // What the server last said, with nothing sent. Unknown unless the package is owned.
    public QuestFlagReading Current(int flag) => _server is null ? QuestFlagReading.Unknown(flag, _now()) : FromPackage(flag, _serverAt);

    // Asks the server now. The `abil` it sends is answered after every command sent
    // before it. A change one of those commands made is in the package ahead of the
    // answer; a change made for the character (a kill's credit, a sysop's hand) is
    // pushed on the server's next once-a-second tick, which the probe's wait for the
    // answer outlasts. So the package read once that wait is over is at least as late
    // as the answer. The package's value when it is owned, else the reply's granted
    // row, else Unknown.
    public async Task<QuestFlagReading> ReadFreshAsync(int flag, CancellationToken ct = default)
    {
        if (flag <= 0 || !OnAnomaly) return QuestFlagReading.Unknown(flag, _now());
        try { await _reading.WaitAsync(ct).ConfigureAwait(true); }
        catch (OperationCanceledException) { return QuestFlagReading.Unknown(flag, _now()); }
        try
        {
            int epoch = Epoch;
            IReadOnlyDictionary<int, int> answered = await _probe.ReadParadigmAsync([flag], ct).ConfigureAwait(true);
            DateTimeOffset at = _now();
            if (epoch != Epoch || !OnAnomaly || ct.IsCancellationRequested)
                return Note(QuestFlagReading.Unknown(flag, at), "the connection or character changed while it was read");

            bool said = answered.TryGetValue(flag, out int text);
            if (_server is not null)
            {
                QuestFlagReading held = FromPackage(flag, at);
                // Later than the answer, so a difference is a change since it was given.
                if (said && held.Stage != text)
                    _log?.Warn("QuestFlags", $"flag {flag}: the server's package has {held.Stage}, its abil reply had {text}; the package, the later of the two, stands");
                return Note(held, null);
            }
            if (!said) return Note(QuestFlagReading.Unknown(flag, at), "abil gave no granted row");
            Offer(new Dictionary<int, int> { [flag] = text });
            QuestFlagReading read = new(flag, QuestFlagReadKind.Granted, text, QuestFlagReadSource.TextRead, at);
            Changed?.Invoke(read);
            return Note(read, null);
        }
        finally { _reading.Release(); }
    }

    // GmcpIntegration: the owned package's granted values, or null once it is owned
    // no longer.
    public void ApplyServerAbilities(IReadOnlyDictionary<int, int?>? granted)
    {
        if (granted is null)
        {
            if (_server is null) return;
            _server = null;
            Invalidate("the server's ability package is no longer the client's to read");
            return;
        }

        IReadOnlyDictionary<int, int?>? before = _server;
        DateTimeOffset at = _now();
        _server = granted;
        _serverAt = at;
        if (before is null)
            _log?.Info("QuestFlags", $"quest flags now follow the server's ability package ({granted.Count} abilities carried)");

        Dictionary<int, int> moved = new();
        foreach ((int flag, int? value) in granted)
            if (value is int now && !(before is not null && before.TryGetValue(flag, out int? was) && was == now))
                moved[flag] = now;
        List<int> dropped = before is null
            ? []
            : before.Where(kv => kv.Value is not null && !(granted.TryGetValue(kv.Key, out int? still) && still is not null))
                .Select(kv => kv.Key).ToList();

        if (moved.Count > 0)
        {
            _log?.Debug("QuestFlags", $"server package: {string.Join(", ", moved.Select(kv => $"{kv.Key}={kv.Value}"))}");
            Offer(moved);
        }
        else OfferHeld();
        foreach ((int flag, int value) in moved)
            Changed?.Invoke(new(flag, QuestFlagReadKind.Granted, value, QuestFlagReadSource.ServerPackage, at));
        foreach (int flag in dropped)
            Changed?.Invoke(new(flag, QuestFlagReadKind.NotGranted, 0, QuestFlagReadSource.ServerPackage, at));
    }

    // A lost connection, another character, realm or game-data set: what is held is
    // about something else now.
    public void Invalidate(string why)
    {
        _server = null;
        _unmarked.Clear();
        Epoch++;
        _log?.Info("QuestFlags", $"quest flag readings set aside: {why}");
        Invalidated?.Invoke();
    }

    // Offers again what couldn't be marked when it came.
    public void OfferHeld()
    {
        if (_unmarked.Count == 0) return;
        Dictionary<int, int> held = new(_unmarked);
        if (_mark(held)) _unmarked.Clear();
    }

    // For the bug report.
    public string Describe()
    {
        string source = _server is null
            ? "text reads (the ability package is not Active, or not in hand)"
            : $"the server's ability package, {_server.Count} abilities carried, last change {_serverAt:HH:mm:ss}";
        return $"{source}; on Anomaly: {OnAnomaly}; epoch {Epoch}; waiting to be marked: {_unmarked.Count}; "
            + $"last fresh read: {LastFreshRead ?? "(none this session)"}";
    }

    private QuestFlagReading FromPackage(int flag, DateTimeOffset at) =>
        _server!.TryGetValue(flag, out int? granted) && granted is int value
            ? new(flag, QuestFlagReadKind.Granted, value, QuestFlagReadSource.ServerPackage, at)
            : new(flag, QuestFlagReadKind.NotGranted, 0, QuestFlagReadSource.ServerPackage, at);

    private void Offer(Dictionary<int, int> values)
    {
        foreach ((int flag, int value) in values) _unmarked[flag] = value;
        OfferHeld();
    }

    private QuestFlagReading Note(QuestFlagReading reading, string? why)
    {
        LastFreshRead = reading.IsKnown
            ? $"{reading.At:HH:mm:ss} flag {reading.Flag} = {reading.Stage} ({reading.Kind}, {reading.SourceText})"
            : $"{reading.At:HH:mm:ss} flag {reading.Flag}: nothing read ({why})";
        _log?.Info("QuestFlags", $"fresh read {LastFreshRead}");
        return reading;
    }
}
