using MudPlay.Services;
using MudPlay.Terminal;

namespace MudPlay.Game.Quests;

// On Stock nothing reads a quest flag without sys-god powers, so the guide (what Quest
// Status has on record) is the quest's state (user, 2026-12-03), and the quest's own
// responses keep it current: a step's response seen on the wire records the flag value
// that step sets, which ticks the step off the quest's card as a flag read would. A
// response only one step prints is recorded wherever it is seen, a quest done by hand
// included; one several steps share is recorded only for the step a quest run is doing
// (Expect).
public sealed class StockQuestResponseWatcher
{
    private readonly QuestResponseTable _table;
    private readonly Func<bool> _onStock;
    private readonly Action<IReadOnlyDictionary<int, int>> _record;
    private readonly LogService? _log;
    private LineExtractor? _lines;
    private (int Flag, int Value)? _expected;

    // record: the flag values a response showed, handed to the quest log
    // (QuestFlagSyncManager.MarkObserved).
    public StockQuestResponseWatcher(QuestResponseTable table, Func<bool> onStock,
        Action<IReadOnlyDictionary<int, int>> record, LogService? log = null)
    {
        _table = table ?? throw new ArgumentNullException(nameof(table));
        _onStock = onStock ?? throw new ArgumentNullException(nameof(onStock));
        _record = record ?? throw new ArgumentNullException(nameof(record));
        _log = log;
    }

    // Bound per connection, so the previous extractor is let go.
    public void AttachLineExtractor(LineExtractor lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (ReferenceEquals(_lines, lines)) return;
        if (_lines is not null) _lines.LineEmitted -= OnEmitted;
        _lines = lines;
        _lines.LineEmitted += OnEmitted;
    }

    // The step a quest run is doing: a response it shares with other steps counts for it.
    public void Expect(int flag, int value) => _expected = flag > 0 ? (flag, value) : null;

    public void ClearExpectation() => _expected = null;

    private void OnEmitted(LineExtractor.EmittedLine line) => OnLine(line.Text);

    public void OnLine(string text)
    {
        // The table first: it misses on nearly every line, and the realm check is the dearer.
        IReadOnlyList<(int Flag, int Value)> steps = _table.StepsFor(text);
        if (steps.Count == 0 || !_onStock()) return;
        (int Flag, int Value)? step = steps.Count == 1 ? steps[0]
            : _expected is { } expected && steps.Contains(expected) ? expected
            : null;
        if (step is not { } done)
        {
            _log?.Debug("QuestFlags", $"a quest response several steps print was seen with no run expecting one of them: {text.Trim()}");
            return;
        }
        _log?.Info("QuestFlags", $"Stock quest response seen: flag {done.Flag} reached {done.Value}.");
        _record(new Dictionary<int, int> { [done.Flag] = done.Value });
    }
}
