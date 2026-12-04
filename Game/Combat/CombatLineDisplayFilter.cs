using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using MudPlay.Terminal;
using static MudPlay.Terminal.LineExtractor;

namespace MudPlay.Game.Combat;

// Decides which finished terminal rows are left off the screen (Settings → Combat,
// "Hide combat lines"). Display only: the emulator asks after every reader of the line
// has had it, so combat, triggers, the logs and the Wire Inspector see exactly what
// they would have.
//
// CombatLineClassifier splits a line by outcome and by whether it addresses us, but
// reads every other fighter's swing as a monster's. These boxes are by who swung, so
// the leading name is read here against the party and the known players.
public sealed class CombatLineDisplayFilter : IDisposable
{
    private readonly MessageRouter _router;
    private readonly Func<IReadOnlyCollection<string>> _partyNames;
    private readonly Func<string, bool> _isPlayer;
    private readonly Func<bool> _lastLineUnrecognized;
    private readonly Func<string, bool> _isDeathText;
    private readonly Func<IReadOnlyCollection<string>> _roomMonsterNames;
    private readonly Func<string, bool> _isListingRow;
    private readonly LogService? _log;

    private HashSet<CombatLineCategory> _hidden = new();
    private readonly Dictionary<CombatLineCategory, int> _hiddenCounts = new();
    private bool _inCombatWindow;
    // Inside a room display's "You notice …" list that wrapped onto the next row.
    private bool _inRoomList;

    // The row being finished: what its line read as, and whether a prompt shares it.
    private CombatLineCategory? _rowCategory;
    private bool _rowHasPrompt;

    public CombatLineDisplayFilter(
        MessageRouter router,
        Func<IReadOnlyCollection<string>> partyNames,
        Func<string, bool> isPlayer,
        Func<bool> lastLineUnrecognized,
        Func<string, bool> isDeathText,
        Func<IReadOnlyCollection<string>> roomMonsterNames,
        Func<string, bool> isListingRow,
        LogService? log = null)
    {
        ArgumentNullException.ThrowIfNull(router);
        ArgumentNullException.ThrowIfNull(partyNames);
        ArgumentNullException.ThrowIfNull(isPlayer);
        ArgumentNullException.ThrowIfNull(lastLineUnrecognized);
        ArgumentNullException.ThrowIfNull(isDeathText);
        ArgumentNullException.ThrowIfNull(roomMonsterNames);
        ArgumentNullException.ThrowIfNull(isListingRow);
        _router = router;
        _partyNames = partyNames;
        _isPlayer = isPlayer;
        _lastLineUnrecognized = lastLineUnrecognized;
        _isDeathText = isDeathText;
        _roomMonsterNames = roomMonsterNames;
        _isListingRow = isListingRow;
        _log = log;
        _router.LineDispatched += OnLine;
    }

    // Either box needs an unrecognized line told apart: a death text the realm's data
    // doesn't carry reads as unknown until our exp line follows it.
    public bool ReadsUnknownLines => HidesUnknown || HidesDeaths;

    private bool HidesUnknown => _hidden.Contains(CombatLineCategory.Unknown);
    private bool HidesDeaths => _hidden.Contains(CombatLineCategory.DeathMessages);

    // The client is printing to the terminal itself: nothing it says is the game's.
    public bool ClientIsWriting { get; set; }

    public void SetHidden(IEnumerable<CombatLineCategory>? categories)
    {
        HashSet<CombatLineCategory> now = categories is null ? new() : new(categories);
        if (now.SetEquals(_hidden)) return;
        _hidden = now;
        _log?.Info("CombatLines", now.Count == 0
            ? "Every combat line is shown."
            : $"Hiding combat lines from the terminal: {string.Join(", ", now.Order())}.");
    }

    // Asked by the emulator as a row is finished; answers for that row only.
    public RowFate TakeRowFate()
    {
        CombatLineCategory? category = _rowCategory;
        bool hasPrompt = _rowHasPrompt;
        _rowCategory = null;
        _rowHasPrompt = false;
        // The statline and what was typed after it are never a fight's output.
        if (ClientIsWriting || hasPrompt || category is not { } read) return RowFate.Show;
        if (read == CombatLineCategory.Unknown)
            // A death text the realm's data doesn't carry reads as unknown until our exp
            // line follows it (GAME_MECHANICS "Kill detection and monster-kill message
            // order"), so the next line decides it.
            return ReadsUnknownLines && _lastLineUnrecognized() ? RowFate.Hold : RowFate.Show;
        if (!_hidden.Contains(read)) return RowFate.Show;
        Count(read);
        return RowFate.Hide;
    }

    // Asked about a held unknown line as the next row finishes, before that row's own
    // fate. Our exp line makes it a kill's death text; any other line leaves it
    // unknown. Each goes if its box is ticked. A blank row or the client's own notice
    // settles nothing.
    public bool? HeldRowHidden()
    {
        if (_rowHasPrompt) return Settle(CombatLineCategory.Unknown);
        if (ClientIsWriting || _rowCategory is not { } read) return null;
        return Settle(read == CombatLineCategory.Experience ? CombatLineCategory.DeathMessages : CombatLineCategory.Unknown);
    }

    private bool Settle(CombatLineCategory read)
    {
        if (!_hidden.Contains(read)) return false;
        Count(read);
        return true;
    }

    private void Count(CombatLineCategory read) => _hiddenCounts[read] = _hiddenCounts.GetValueOrDefault(read) + 1;

    // For the bug report, whose scrollback is missing whatever this hid.
    public string Summary()
    {
        if (_hidden.Count == 0 && _hiddenCounts.Count == 0) return "Every combat line is shown.";
        string hidden = _hidden.Count == 0 ? "(nothing now)" : string.Join(", ", _hidden.Order());
        string counts = _hiddenCounts.Count == 0
            ? "none yet"
            : string.Join(", ", _hiddenCounts.OrderBy(p => p.Key).Select(p => $"{p.Key} {p.Value}"));
        return $"Hidden from the terminal and scrollback (the wire sections still have them): {hidden}.\n\n"
            + $"Lines hidden this session: {counts}.";
    }

    private void OnLine(EmittedLine line)
    {
        bool engaged = line.Text.StartsWith("*Combat Engaged*", StringComparison.Ordinal);
        bool off = line.Text.StartsWith("*Combat Off*", StringComparison.Ordinal);
        if (line.IsPromptLine)
        {
            _rowHasPrompt = true;
            _rowCategory = null;
            _inRoomList = false;
        }
        else if (_hidden.Count > 0)
        {
            _rowCategory = engaged || off ? CombatLineCategory.CombatMarkers : Read(line);
        }
        if (engaged) _inCombatWindow = true;
        if (off) _inCombatWindow = false;
    }

    private CombatLineCategory? Read(EmittedLine line)
    {
        string text = line.Text.Trim();
        if (text.Length == 0 || ClientNotice.IsNotice(text)) return null;
        // A row of a listing the client reads (`spells`, `i`, `st`, `par`) is no fight's
        // line, whatever its colour: the spell table's rows are dark cyan, a miss's colour.
        if (_isListingRow(text)) return null;
        // What lies on the floor is dark cyan like a miss, and a long list wraps onto rows
        // of bare names (user, 2026-12-04: `You notice 2 bone key here.` went with the
        // misses box mid-fight).
        if (_inRoomList || BenignChatterMatcher.IsRoomListRow(text))
        {
            _inRoomList = BenignChatterMatcher.RoomListRowWraps(text);
            return null;
        }
        if (Matches(KnownPatterns.UserGainExperience, line)) return CombatLineCategory.Experience;
        if (Matches(KnownPatterns.CashFromKill, line)) return CombatLineCategory.CoinDrops;
        if (_isDeathText(text)) return CombatLineCategory.DeathMessages;
        if (Matches(KnownPatterns.PartyAttackAnnounce, line)
            || Matches(KnownPatterns.PlayerAttacksYou, line)
            || Matches(KnownPatterns.PartyCastAnnounce, line))
            return CombatLineCategory.AttackStarts;

        CombatLineKind kind = CombatLineClassifier.ClassifyAsCombat(line);
        // A monster can hit someone who isn't fighting back, so damage counts with no
        // window open. A colour alone doesn't: dark cyan text outside a fight is no miss.
        if (kind != CombatLineKind.None
            && (_inCombatWindow || LandedOutsideAFight(kind) || RoomMonsterMissedUs(text, kind)))
            return ByWhoActed(text, kind);
        return _inCombatWindow ? CombatLineCategory.Unknown : null;
    }

    // A monster that attacks on sight swings as we walk in, before our *Combat Engaged*
    // (GAME_MECHANICS "Monster aggression — who opens on you unprovoked"). Its miss has
    // only the colour to go on, so the room's roster has to list the monster it leads with.
    private bool RoomMonsterMissedUs(string text, CombatLineKind kind) =>
        kind is CombatLineKind.MonsterMissYou or CombatLineKind.DodgeYou or CombatLineKind.ArmorBlockYou
        && text.StartsWith("The ", StringComparison.Ordinal)
        && DamageLineAttributor.LeadingActor(text, _roomMonsterNames()) is not null;

    private static bool LandedOutsideAFight(CombatLineKind kind) => kind is
        CombatLineKind.PlayerHit or CombatLineKind.DamageYou or CombatLineKind.MonsterHitYou
        or CombatLineKind.MonsterHitOther or CombatLineKind.Reflect
        or CombatLineKind.SmashedYou or CombatLineKind.SmashedOther;

    private CombatLineCategory ByWhoActed(string text, CombatLineKind kind)
    {
        if (kind == CombatLineKind.DamageYou) return CombatLineCategory.DamageNoAttacker;
        if (kind == CombatLineKind.SmashedYou) return CombatLineCategory.MonsterHitsOnYou;

        bool landed = kind is CombatLineKind.PlayerHit or CombatLineKind.MonsterHitYou
            or CombatLineKind.MonsterHitOther or CombatLineKind.SmashedOther or CombatLineKind.Reflect;
        if (text.StartsWith("You ", StringComparison.Ordinal) || text.StartsWith("Your ", StringComparison.Ordinal))
            return landed ? CombatLineCategory.YourHits : CombatLineCategory.YourMisses;
        if (DamageLineAttributor.LeadingActor(text, _partyNames()) is not null)
            return landed ? CombatLineCategory.PartyHits : CombatLineCategory.PartyMisses;
        if (!text.StartsWith("The ", StringComparison.Ordinal) && _isPlayer(text.Split(' ')[0]))
            return landed ? CombatLineCategory.PlayerHits : CombatLineCategory.PlayerMisses;

        if (kind == CombatLineKind.Reflect) return CombatLineCategory.Reflects;
        bool onUs = kind is CombatLineKind.MonsterHitYou or CombatLineKind.MonsterMissYou
            or CombatLineKind.ArmorBlockYou or CombatLineKind.DodgeYou;
        return (onUs, landed) switch
        {
            (true, true)   => CombatLineCategory.MonsterHitsOnYou,
            (true, false)  => CombatLineCategory.MonsterMissesOnYou,
            (false, true)  => CombatLineCategory.MonsterHitsOnOthers,
            (false, false) => CombatLineCategory.MonsterMissesOnOthers,
        };
    }

    private bool Matches(string patternId, EmittedLine line) =>
        _router.TryGetPattern(patternId, out IMessagePattern pattern) && pattern.TryMatch(line, out _);

    public void Dispose() => _router.LineDispatched -= OnLine;
}
