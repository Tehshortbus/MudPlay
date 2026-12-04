using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MudPlay.Services;
using MudPlay.Terminal;

namespace MudPlay.Game.Quests;

// Reads the character's live quest-flag values off the wire so the completion sync can
// tell which quests are done. Two realm-specific shapes (see GAME_MECHANICS.md):
//   • Paradigm (built-in, ungated): `abil <flag>` → one line per flag, "GoodQuest(126)   8".
//     We iterate the target flags, paced, and parse each reply — the flag number is IN the
//     reply, so replies don't have to be correlated to sends by order.
//   • Stock (behind sys-god access): `sys god <name> abil` → one wrapped line dumping every
//     ability, "User abilities: 126(17) 2(1) …". LineExtractor reassembles the soft-wrap, so
//     one HandleLine sees the whole list.
// Collects into flag → value over a settle window and returns the map; row parsers are pure
// statics, with a per-read context for unlabelled bare-listing rows. The caller picks the
// realm path (and, for stock, has already confirmed sys-god powers).
public sealed partial class QuestFlagProbe : IDisposable
{
    private readonly Action<string> _send;
    private readonly LogService? _log;
    private LineExtractor? _lines;
    private readonly Dictionary<int, int> _collected = new();
    private readonly ReplyContext _replyContext = new();
    private bool _collecting;
    private bool _disposed;
    // One read gathers at a time: the login sync, `@quest`, `@quest update` and a quest
    // run all read through here, and a second read's start cleared the first's replies
    // while the first's end stopped the second's gathering.
    private readonly SemaphoreSlim _oneRead = new(1, 1);

    // True while a read of its own is gathering replies: QuestFlagReadout leaves those
    // lines to it.
    public bool IsCollecting => _collecting;

    // How long to keep collecting after the last command before returning.
    public TimeSpan SettleWindow { get; set; } = TimeSpan.FromSeconds(2);

    // Gap between paradigm per-flag sends, so a batch of `abil` queries doesn't trip a
    // "typing too fast" guard.
    public TimeSpan PerFlagPace { get; set; } = TimeSpan.FromMilliseconds(250);

    // Source-labelled replies count only the granted value; older replies have no source label.
    [GeneratedRegex(@"^\s*(?:(?<source>[^:]*):\s*)?(?<name>.+)\((?<flag>\d+)\)\s+(?<value>-?\d+)\s*$",
        RegexOptions.CultureInvariant)]
    private static partial Regex ParadigmLine();

    // A bare `abil` lists every ability under a heading for each source, its rows
    // unlabelled, and one ability can stand under several: only the character's own
    // (Race, Class, GrantedAbilities) are a quest's value, as a labelled reply's
    // granted row is. What gear or a spell adds is not.
    internal sealed class ReplyContext
    {
        private ListingSection _section;

        public void Reset() => _section = ListingSection.None;

        public bool TryParseLine(string line, out int flag, out int value)
        {
            flag = 0;
            value = 0;
            switch (line.Trim())
            {
                case "Race": _section = ListingSection.Race; return false;
                case "Class": _section = ListingSection.Class; return false;
                case "Worn Items": _section = ListingSection.WornItems; return false;
                case "Spell effects": _section = ListingSection.SpellEffects; return false;
                case "GrantedAbilities": _section = ListingSection.GrantedAbilities; return false;
            }

            if (line.Contains(':'))
                return TryParseParadigmLine(line, out flag, out value);
            if (_section is ListingSection.WornItems or ListingSection.SpellEffects) return false;
            return TryParseParadigmLine(line, out flag, out value);
        }

        private enum ListingSection { None, Race, Class, WornItems, SpellEffects, GrantedAbilities }
    }

    // Stock: each "flag(value)" pair inside "User abilities: 126(17) 2(1) …".
    [GeneratedRegex(@"(?<flag>\d+)\((?<value>-?\d+)\)", RegexOptions.CultureInvariant)]
    private static partial Regex StockPair();

    public QuestFlagProbe(Action<string> send, LogService? log = null)
    {
        ArgumentNullException.ThrowIfNull(send);
        _send = send;
        _log = log;
    }

    public void AttachLineExtractor(LineExtractor lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (_lines is not null) _lines.LineEmitted -= OnLine;
        _lines = lines;
        _lines.LineEmitted += OnLine;
    }

    // Stock bulk read: one `sys god <name> abil`, then wait the settle window. The caller has
    // already confirmed sys-god powers; without them the command yields nothing and this
    // returns an empty map (→ no auto-marks).
    public async Task<IReadOnlyDictionary<int, int>> ReadStockAsync(string characterName, CancellationToken ct = default)
    {
        if (_disposed || string.IsNullOrWhiteSpace(characterName)) return new Dictionary<int, int>();
        if (!await WaitForTurnAsync(ct).ConfigureAwait(true)) return new Dictionary<int, int>();
        try
        {
            BeginCollect();
            _send($"sys god {characterName} abil");
            try { await Task.Delay(SettleWindow, ct).ConfigureAwait(true); }
            catch (OperationCanceledException) { /* return whatever arrived */ }
            return EndCollect();
        }
        finally { _oneRead.Release(); }
    }

    // Paradigm per-flag read: `abil <flag>` for each target flag, paced, then a settle window.
    public async Task<IReadOnlyDictionary<int, int>> ReadParadigmAsync(IReadOnlyList<int> flags, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(flags);
        if (_disposed || flags.Count == 0) return new Dictionary<int, int>();
        if (!await WaitForTurnAsync(ct).ConfigureAwait(true)) return new Dictionary<int, int>();
        try
        {
            BeginCollect();
            try
            {
                foreach (int flag in flags)
                {
                    if (ct.IsCancellationRequested) break;
                    _send($"abil {flag}");
                    await Task.Delay(PerFlagPace, ct).ConfigureAwait(true);
                }
                await Task.Delay(SettleWindow, ct).ConfigureAwait(true);
            }
            catch (OperationCanceledException) { /* return whatever arrived */ }
            return EndCollect();
        }
        finally { _oneRead.Release(); }
    }

    // False when the read was cancelled while waiting for the one before it.
    private async Task<bool> WaitForTurnAsync(CancellationToken ct)
    {
        try
        {
            await _oneRead.WaitAsync(ct).ConfigureAwait(true);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    // ----- pure parsers -----

    // Every flag→value pair in a stock `sys god … abil` dump line. Returns nothing for a line
    // that isn't the ability dump.
    public static IEnumerable<(int Flag, int Value)> ParseStockBulk(string line)
    {
        if (string.IsNullOrWhiteSpace(line)
            || line.IndexOf("abilities", StringComparison.OrdinalIgnoreCase) < 0)
            yield break;
        foreach (Match m in StockPair().Matches(line))
            if (int.TryParse(m.Groups["flag"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int f)
                && f > 0
                && int.TryParse(m.Groups["value"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
                yield return (f, v);
    }

    // One quest-value `abil` reply line → (flag, value); false for non-granted source rows.
    public static bool TryParseParadigmLine(string line, out int flag, out int value)
    {
        flag = 0; value = 0;
        if (string.IsNullOrWhiteSpace(line)) return false;
        Match m = ParadigmLine().Match(line);
        if (!m.Success) return false;
        if (m.Groups["source"].Success
            && !string.Equals(m.Groups["source"].Value.Trim(), "granted", StringComparison.OrdinalIgnoreCase))
            return false;
        return int.TryParse(m.Groups["flag"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out flag)
            && flag > 0
            && int.TryParse(m.Groups["value"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_lines is not null) _lines.LineEmitted -= OnLine;
        _oneRead.Dispose();
    }

    private void OnLine(LineExtractor.EmittedLine emitted)
    {
        if (!_collecting) return;
        string line = emitted.Text;
        // Try the stock bulk shape first (its own distinctive header); fall back to a
        // single paradigm reply line. A given line is only ever one shape.
        bool anyStock = false;
        foreach ((int flag, int value) in ParseStockBulk(line)) { _collected[flag] = value; anyStock = true; }
        if (!anyStock && _replyContext.TryParseLine(line, out int f, out int v)) _collected[f] = v;
    }

    private void BeginCollect()
    {
        _collected.Clear();
        _replyContext.Reset();
        _collecting = true;
    }

    private IReadOnlyDictionary<int, int> EndCollect()
    {
        _collecting = false;
        _log?.Info("QuestFlags", $"read {_collected.Count} flag value(s) from the game");
        return Snapshot();
    }

    private IReadOnlyDictionary<int, int> Snapshot() => new Dictionary<int, int>(_collected);
}
