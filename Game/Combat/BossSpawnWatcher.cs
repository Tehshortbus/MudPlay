using MudPlay.Services;
using MudPlay.Terminal;

namespace MudPlay.Game.Combat;

// Reads what a realm with personal boss spawns prints at a boss kill (GAME_MECHANICS
// "Personal boss spawns, marks and lootboxes"): the lootbox lines, the mark line and
// the natural-kill line, and the summon-charge lines. The mark and natural-kill lines
// are word-wrapped at 80 columns, so a row that opens one is held until the row that
// ends it. The refusal lines are single rows and read through the router
// (KnownPatterns.BossEngageRefused, BossHealingBlocked).
public sealed class BossSpawnWatcher : IDisposable
{
    public const string LogCategory = "BossSpawn";

    // A wrapped line runs to two rows, three with a long name; more than that is not
    // one of these lines.
    private const int MaxRows = 3;

    private readonly MessageRouter _router;
    private readonly LogService? _log;
    private string? _held;
    private int _heldRows;
    private bool _disposed;

    // The monster as the line names it, and the time it gave.
    public event Action<string, TimeSpan>? Marked;
    public event Action<string, TimeSpan>? NaturalKill;
    // The lootbox's owner by first name.
    public event Action<string>? LootboxAppeared;

    public BossSpawnWatcher(MessageRouter router, LogService? log = null)
    {
        _router = router ?? throw new ArgumentNullException(nameof(router));
        _log = log;
        _router.LineDispatched += OnLine;
    }

    private void OnLine(LineExtractor.EmittedLine line)
    {
        if (line.IsPromptLine)
        {
            _held = null;
            return;
        }
        string text = line.Text.Trim();
        if (text.Length == 0) return;
        if (_held is not null)
        {
            text = _held + " " + text;
            _heldRows++;
            _held = null;
        }
        else
        {
            _heldRows = 1;
        }
        if (BossSpawnLines.OpensWrapped(text) && _heldRows < MaxRows)
        {
            _held = text;
            return;
        }
        Read(text);
    }

    private void Read(string text)
    {
        if (BossSpawnLines.TryMarked(text, out string monster, out TimeSpan left))
        {
            _log?.Info(LogCategory, $"marked by the death of '{monster}' for {BossSpawnLines.Describe(left)}");
            Marked?.Invoke(monster, left);
        }
        else if (BossSpawnLines.TryNaturalKill(text, out monster, out left))
        {
            _log?.Info(LogCategory, $"natural kill: '{monster}' can respawn in {BossSpawnLines.Describe(left)}");
            NaturalKill?.Invoke(monster, left);
        }
        else if (BossSpawnLines.TryLootboxAppeared(text, out string owner))
        {
            _log?.Info(LogCategory, $"a lootbox for {owner} materialized");
            LootboxAppeared?.Invoke(owner);
        }
        else if (BossSpawnLines.IsSummonCharge(text))
        {
            _log?.Info(LogCategory, $"summon charge: {text}");
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _router.LineDispatched -= OnLine;
    }
}
