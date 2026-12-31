using System.Text;
using MudPlay.Game.Inventory;
using MudPlay.Services;
using MudPlay.Terminal;

namespace MudPlay.Game.Recovery;

// Collects our own lootbox on a realm with lootboxes (GAME_MECHANICS "Personal boss
// spawns, marks and lootboxes"): a boss's drops go into a box for each player who
// fought it instead of onto the floor, so floor pickup alone would get nothing from a
// boss. A box is ours when the room's floor list shows `lootbox for <our name>`, or the
// kill printed `A lootbox for <our name> materializes on the ground!` here. Once the
// room's fight is over, one `collect lootbox for <name>` goes out per box, and the
// walker is held for it as for a pickup. A box that answers `remains` (something too
// heavy) or refuses is not asked again until we come back to the room.
public sealed class LootboxCollector : IDisposable
{
    public const string LogCategory = "Lootbox";

    private readonly MessageRouter _router;
    private readonly GroundItemTracker _ground;
    private readonly Func<string?> _ourName;
    private readonly Func<bool> _enabled;
    private readonly Func<bool> _fightGoingOn;
    private readonly Func<bool> _isPeek;
    private readonly LogService? _log;
    private Action<byte[]>? _send;
    private AcquisitionGate? _gate;
    private int _owed;
    private bool _inFlight;
    private bool _givenUpHere;
    private bool _disposed;

    // ourName: our first name, as a box is labelled. enabled: Auto-Get Items and the
    // lootbox setting. fightGoingOn: the room still holds something we fight. isPeek: the
    // floor list now read is a `look <dir>` into the next room.
    public LootboxCollector(MessageRouter router, GroundItemTracker ground, Func<string?> ourName,
        Func<bool> enabled, Func<bool> fightGoingOn, Func<bool>? isPeek = null, LogService? log = null)
    {
        _router = router ?? throw new ArgumentNullException(nameof(router));
        _ground = ground ?? throw new ArgumentNullException(nameof(ground));
        _ourName = ourName ?? throw new ArgumentNullException(nameof(ourName));
        _enabled = enabled ?? throw new ArgumentNullException(nameof(enabled));
        _fightGoingOn = fightGoingOn ?? throw new ArgumentNullException(nameof(fightGoingOn));
        _isPeek = isPeek ?? (static () => false);
        _log = log;
        _router.LineDispatched += OnLine;
        _ground.SurveyUpdated += OnSurvey;
    }

    public void SetWireSender(Action<byte[]> send) => _send = send ?? throw new ArgumentNullException(nameof(send));

    public void SetAcquisitionGate(AcquisitionGate gate) => _gate = gate;

    // For the bug report: null when no box of ours is owed or in hand here.
    public string? DescribePending() => _owed == 0 && !_inFlight && !_givenUpHere
        ? null
        : $"{_owed} box(es) of ours owed here, {(_inFlight ? "a collect in flight" : "none in flight")}"
          + (_givenUpHere ? ", given up on in this room" : string.Empty);

    // `A lootbox for <Name> materializes on the ground!`
    public void NoteAppeared(string owner)
    {
        if (!IsOurs(owner)) return;
        _owed++;
        _givenUpHere = false;
        _log?.Info(LogCategory, "a lootbox of ours materialized here — collected once the fight is over");
    }

    // A room display read after the combat tracker's: collect when the fight is over.
    public void OnRoomObserved() => TryCollect();

    public void OnRoomChanged()
    {
        _owed = 0;
        _inFlight = false;
        _givenUpHere = false;
    }

    private void OnSurvey()
    {
        if (_isPeek() || string.IsNullOrEmpty(_ourName())) return;
        _owed = _ground.Lootboxes.Count(IsOurs);
        TryCollect();
    }

    private void TryCollect()
    {
        if (_owed <= 0 || _inFlight || _givenUpHere || _send is null) return;
        if (!_enabled() || _fightGoingOn()) return;
        if (_ourName() is not { Length: > 0 } us) return;
        _inFlight = true;
        _gate?.NoteGetSent();
        _log?.Info(LogCategory, $"collecting our lootbox: collect lootbox for {us}");
        _send(Encoding.Latin1.GetBytes($"collect lootbox for {us}\r"));
    }

    private void OnLine(LineExtractor.EmittedLine line)
    {
        if (line.IsPromptLine) return;
        LootboxLines.Outcome outcome = LootboxLines.Read(line.Text, out string owner);
        if (outcome is LootboxLines.Outcome.None or LootboxLines.Outcome.Begun) return;
        if (!_inFlight) return;
        // With no box of ours left here, the game takes our name for a password and
        // tries another player's box, which refuses: still the answer to our collect.
        if (owner.Length > 0 && !IsOurs(owner) && outcome is not LootboxLines.Outcome.Refused) return;
        _inFlight = false;
        _gate?.NoteGetConfirmed();
        switch (outcome)
        {
            case LootboxLines.Outcome.Collected:
                _owed = Math.Max(0, _owed - 1);
                _log?.Info(LogCategory, $"our lootbox collected{(_owed > 0 ? $"; {_owed} more of ours here" : string.Empty)}");
                TryCollect();
                break;
            case LootboxLines.Outcome.Remains:
                _givenUpHere = true;
                _log?.Info(LogCategory, "our lootbox remains: what's left is more than we can carry — not asked again in this room");
                break;
            default:
                _givenUpHere = true;
                _log?.Warn(LogCategory, $"collect refused: '{line.Text.Trim()}' — not asked again in this room");
                break;
        }
    }

    private bool IsOurs(string owner) =>
        _ourName() is { Length: > 0 } us
        && string.Equals(CorpseRecoveryLines.GivenName(owner), CorpseRecoveryLines.GivenName(us), StringComparison.OrdinalIgnoreCase);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _router.LineDispatched -= OnLine;
        _ground.SurveyUpdated -= OnSurvey;
    }
}
