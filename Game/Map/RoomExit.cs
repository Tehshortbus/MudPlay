using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace MudPlay.Game.Map;

// One outgoing exit from a room: the target RoomKey plus a parsed RoomExitHint
// and the raw parenthetical text from the MDB cell (preserved so an unknown
// hint can still be surfaced for diagnostics or rendered on the map legend).
//
// The optional integer / list fields encode the requirement detail the walker
// needs to act:
//   - StatRequirement — picklock/bash skill needed for Door and KeyLocked
//     exits. 0 means no stat requirement.
//   - CanBash — true when the modifier reads "picklocks/strength" (both verbs
//     work); false when it reads "picklocks" alone (pick-only, bash
//     impossible).
//   - KeyItemId — item id required for KeyLocked, Item, Ticket exits.
//   - TollGold — gold cost on Toll exits.
//   - FareCopper — the copper price an NPC ask-transport (a greet teleport) charges
//     each person who asks it. Unlike a toll it isn't parsed from the exit cell;
//     the graph stamps it on the synthesised Teleport edge. 0 means free.
//   - TextCommands — comma-separated alternatives on Text exits. Any one of
//     them moves the player.
//   - MinLevel / MaxLevel — character level window on a level-gated exit
//     ("(Level: 40 to 0)"). The exit is a plain cardinal step (Hint stays
//     None); the window only constrains who may traverse it. 0 in either slot
//     means "no bound on that side" (the MDB encodes both no-floor and no-cap
//     as 0, and also uses 999 as a no-cap sentinel — normalised to 0 here).
//   - ClassGate — the single class Number allowed through a class-gated exit
//     ("(Class: 13 OK, 0 NO)" → 13 = only Druids pass; confirmed from the
//     Crypt Shadowed Hall data where each hall exit gates to exactly one of
//     the 15 class Numbers, never a bitmask/sum). Like the level window the
//     exit stays a plain cardinal (Hint None); 0 means no class gate. The
//     trailing "N NO" count is always 0 in observed data and its non-zero
//     meaning is unconfirmed, so we don't act on it.
//   - RaceGate — the single race Number allowed through a race-gated exit
//     ("(Race: 13 OK, 0 NO)" → 13 = only Gaunt Ones pass). The class gate's twin:
//     the exit stays a plain cardinal and 0 means no race gate.
//   - PreCastSpell / PostCastSpell — the spell Numbers fired by a
//     "(Cast: pre-N, post-M)" exit. pre-N casts before the move is attempted,
//     post-M casts after stepping through; 0 in either slot means "no cast on
//     that side". The movement stays a plain cardinal (Hint None) — the cast
//     is a side effect, not a modifier the walker acts on at exit-parse time.
//     Confirmed on the Rhudaur Warped Asylum (map 9 rooms 1183-1206), where
//     every exit is "(Cast: pre-0, post-596)" and spell 596 random-teleports
//     the walker into rooms 1183-1206.
//   - CastTeleportRandom — set at graph-build time (not parse time, since it
//     needs the spell catalog): true when the post-cast spell is a teleport
//     with a random destination (TeleportRoom ability value 0 → a random room
//     in the spell's MinBase..MaxBase range). This is the "we can't predict
//     where this exit lands" signal: the walker's router refuses to plan
//     through it (a random landing can't be part of a deterministic route). It
//     does NOT change the map layout — the exit's nominal cardinal target is a
//     real adjacent room (the Warped Asylum is a fully-reciprocal grid whose
//     rooms connect almost entirely through these cast exits), so laying it out
//     normally is what lets the whole area render; the map just marks it with a
//     spell-wall glyph. A fixed (single-room) cast-teleport is deterministic,
//     so it needs no flag — it stays an ordinary cardinal that happens to cast.
//   - CastTeleportTargets — set alongside CastTeleportRandom at graph-build: the
//     pool of rooms the random teleport can actually land in (the spell's
//     MinBase..MaxBase range on its teleport map), NOT the nominal cardinal
//     Target. Null on a non-teleport exit. The maze solver scores these pools to
//     choose which reshuffle exit to walk — different cast exits fire different
//     teleport spells whose landing pools differ wildly in how many rooms are
//     useful (the asylum's 596 pool is a relocatable corridor with a shot at the
//     goal; its 597-600 "cell" pools are dead-ends you can't even relocalize in).
//   - CastPocketEntrance — set at graph-build time: true when this cast exit is
//     the ONE-WAY mouth of a sink pocket — its target cannot reach its source by
//     any route (no walk-back). The Rhudaur Warped Asylum is the case: room 1182
//     casts west into 1183 and the 108 asylum rooms have zero exits back out, so
//     a layout rooted OUTSIDE the pocket would pour all 108 rooms into the host
//     area's grid and overlay it. BuildLayout refuses to expand THROUGH a pocket
//     entrance, so from outside the pocket is left undrawn (the mouth still shows
//     as a spell-wall stub); from inside, the one-way mouth is never traversed
//     anyway, so the whole area still renders. Distinct from CastTeleportRandom:
//     a pocket entrance is about topology (can you get back?), not predictability
//     (where do you land?) — the asylum's INTERNAL cast exits are reciprocal, so
//     they're not entrances and the area stays whole when viewed from within.
//   - GatewayTeleport — set at graph-build time on a synthesised Direction.Teleport
//     edge whose crossing keyword lands NON-deterministically (a quest-gated portal
//     that's a fixed hop for flagged characters but a random dump for everyone
//     else — Paradigm's `go portal`, fixed → 9/1424 or random → the Caves of Chaos).
//     Unlike CastTeleportRandom (always non-routable), a gateway IS routable but only
//     as a LAST RESORT: BfsMapper.FindPath runs a deterministic pass first and only
//     crosses gateways in a fallback pass when nothing else reaches the goal. Every
//     landing of a benign gateway converges on the goal region, so crossing it makes
//     progress; the walker re-plans from wherever it actually lands. The nominal
//     Target is the fixed-branch landing (a real onward-connected room) so a flagged
//     character's route continues straight through without a re-plan.
//   - CastLandings — set at graph-build time on a cast-on-walk exit whose
//     post-cast spell teleports through a textblock (GAME_MECHANICS "Cast-on-walk
//     exits and random teleports"). The step first lands in Target, the room the
//     exit cell names, and the spell then moves the character on. CastLandings
//     lists where to, in the order of the spell's textblock lines: an entry with
//     an ItemId is taken when the character has that item, an entry with ItemId 0
//     always. Target is left alone — routes, the map and saved loops go on naming
//     the room the cell names — and RoomTracker settles the landing each character
//     really gets. When the first landing takes an item, the exit is an item gate
//     for routing (CastGateItemId). Everyone crosses on their own, so a party is
//     split on the way through.
//   - Assumed — an exit of a room discovered in play that nobody has walked yet, taken
//     to lead back to the room the room was first walked into from (user, 2026-12-20).
//     Routes take it; the map draws it as not walked; the first walk through settles it.
//   - AbilityGate — the ability and the window of its value an "(Ability: N w/value
//     LO to HI)" exit lets through (the Small Pyramid's entrance: the Sunstone quest's
//     flag at 2 or more). The exit stays a plain cardinal; MovementFilter closes it to
//     a character whose value is known to lie outside the window.
public readonly partial record struct RoomExit(
    RoomKey Target,
    RoomExitHint Hint,
    string? RawHint,
    int StatRequirement = 0,
    bool CanBash = true,
    int KeyItemId = 0,
    int TollGold = 0,
    IReadOnlyList<string>? TextCommands = null,
    MultiActionExitData? MultiAction = null,
    int TrapDamage = 0,
    int MinLevel = 0,
    int MaxLevel = 0,
    int ClassGate = 0,
    int PreCastSpell = 0,
    int PostCastSpell = 0,
    bool CastTeleportRandom = false,
    bool CastPocketEntrance = false,
    bool GatewayTeleport = false,
    bool MovesWholeParty = false,
    IReadOnlyList<RoomKey>? CastTeleportTargets = null,
    (int Lo, int Hi)? AlignmentGate = null,
    long FareCopper = 0,
    int RaceGate = 0,
    IReadOnlyList<(int ItemId, RoomKey Room)>? CastLandings = null,
    AbilityGate? AbilityGate = null,
    bool Assumed = false)
{
    // Where a step through this exit is expected to end: its target, or for a
    // cast-on-walk teleport the first landing, which is the one the route beyond
    // it counts on.
    public RoomKey Landing => CastLandings is { Count: > 0 } landings ? landings[0].Room : Target;

    // The item a cast-on-walk teleport asks for to reach that first landing, or 0.
    // Without it the spell sends the character somewhere else, so for routing the
    // exit is an item gate like any other: the way beyond it isn't there for a
    // character who lacks the item.
    public int CastGateItemId => CastLandings is { Count: > 0 } landings ? landings[0].ItemId : 0;

    // True when this exit carries a character-level window (either a floor, a
    // cap, or both).
    public bool HasLevelGate => MinLevel > 0 || MaxLevel > 0;

    // A hidden exit a plain step crosses (`Hidden/Passable`): it carries no hint of its
    // own, and only the cell's text says it is hidden.
    public bool IsWalkableHidden =>
        Hint == RoomExitHint.None && RawHint?.StartsWith("Hidden", StringComparison.OrdinalIgnoreCase) == true;

    // True when an `Action [on the X exit of …]` cell can be attached to this exit: a
    // hidden exit that needs actions, or a door or key door a lever opens. Any other
    // exit that an action cell happens to name keeps its own rule.
    public bool AcceptsActions => Hint is RoomExitHint.MultiActionHidden or RoomExitHint.Door or RoomExitHint.KeyLocked;

    // A key lock whose cell names no picklocks / strength alternative: `(Key: 475)`.
    // The game data writes it for a lock modifier of 0 on a door or gate and on a
    // key exit alike, two exit kinds the cell can't tell apart (GAME_MECHANICS
    // "Locked doors — picking, opening and bashing"). DoorPolicy.Openers says
    // what that leaves open.
    public bool IsBareKeyLock =>
        Hint == RoomExitHint.KeyLocked && KeyItemId > 0 && StatRequirement <= 0
        && RawHint?.Contains("picklocks", StringComparison.OrdinalIgnoreCase) != true;

    // On a bare key lock, whether it is known to bash (BareKeyLockBook). Stamped on
    // by the room map, which knows the side the exit leaves from; Unknown on a
    // parsed cell and on every other exit.
    public BareLockBash BareLockBash { get; init; }

    // On a bare key lock, whether this realm's game has answered a bash there as a
    // door, or the user set it one (BareKeyLockBook.AnsweredAsDoorHere). Stamped
    // beside BareLockBash. Any other bash there is a try, and no try is made on a PvP
    // realm, so a route there can count on a bash only at such a side.
    public bool BareLockAnsweredAsDoor { get; init; }

    // True when this exit only admits a single character class.
    public bool HasClassGate => ClassGate > 0;

    // True when this exit only admits a single race.
    public bool HasRaceGate => RaceGate > 0;

    // True when this exit only admits a numeric alignment window (an evil / good
    // entrance). The window's ends can be negative or zero, so this is an explicit
    // presence flag rather than a 0-sentinel.
    public bool HasAlignmentGate => AlignmentGate is not null;

    // True when the exit lets through only some of the characters who try it: an
    // item or ticket in hand, a toll or fare, a level, class, race, alignment or
    // ability window. A door is not one: opened, it is open to everybody behind the
    // opener.
    public bool AdmitsOnlySome =>
        ExitGateItems.Of(this).Count > 0
        || Hint == RoomExitHint.Toll || TollGold > 0 || FareCopper > 0
        || HasLevelGate || HasClassGate || HasRaceGate || HasAlignmentGate || AbilityGate is not null;

    // True when stepping this exit fires a spell (before or after the move).
    // Drives the map's per-exit spell-wall glyph: the user sees which direction
    // out of a room will trigger a cast on them.
    public bool CastsOnWalk => PreCastSpell > 0 || PostCastSpell > 0;

    // The spell a "(Spell Trap: N)" exit casts on whoever trips it, or 0. Read off
    // RawHint on demand: walking takes the exit for a trap like any other, and only
    // the index of who can cast a spell asks for the number.
    public int TrapSpell =>
        RawHint is { } raw && raw.StartsWith("Spell Trap", StringComparison.OrdinalIgnoreCase)
        && NumberAfterColon().Match(raw) is { Success: true } m
        && int.TryParse(m.Groups[1].ValueSpan, out int spell) ? spell : 0;

    // Render a level window as a friendly label: "Level 40+" (floor only),
    // "Level ≤3" (cap only), "Level 10–25" (both). Returns the empty string when
    // neither bound is set.
    public static string FormatLevelGate(int min, int max)
    {
        if (min > 0 && max > 0) return $"Level {min}–{max}";
        if (min > 0)            return $"Level {min}+";
        if (max > 0)            return $"Level ≤{max}";
        return string.Empty;
    }
    // Parse a single MDB exit cell. Returns false for the "0" sentinel
    // ("no exit"), for null/whitespace, and for malformed cells. The hint
    // vocabulary covers the full modifier set — see RoomExitHint for the matrix.
    // An unrecognised parenthetical round-trips through RawHint as a non-null
    // string while Hint stays None.
    public static bool TryParseWire(string? wire, out RoomExit exit)
    {
        exit = default;
        if (string.IsNullOrWhiteSpace(wire)) return false;

        string trimmed = wire.Trim();
        if (trimmed == "0") return false;

        string? rawHint = null;
        string keyPart = trimmed;

        int paren = trimmed.IndexOf('(');
        if (paren >= 0)
        {
            int close = trimmed.IndexOf(')', paren + 1);
            if (close > paren)
            {
                rawHint = trimmed.Substring(paren + 1, close - paren - 1).Trim();
                keyPart = trimmed[..paren].TrimEnd();
            }
        }

        if (!RoomKey.TryParseWire(keyPart, out RoomKey key)) return false;

        ClassifyHint(rawHint,
            out RoomExitHint hint,
            out int statReq,
            out bool canBash,
            out int keyItemId,
            out int toll,
            out IReadOnlyList<string>? textCommands,
            out int trapDamage,
            out int minLevel,
            out int maxLevel,
            out int classGate,
            out int preCast,
            out int postCast,
            out (int Lo, int Hi)? alignmentGate,
            out int raceGate,
            out AbilityGate? abilityGate);

        exit = new RoomExit(key, hint, rawHint,
            statReq, canBash, keyItemId, toll, textCommands,
            MultiAction: null, TrapDamage: trapDamage,
            MinLevel: minLevel, MaxLevel: maxLevel, ClassGate: classGate,
            PreCastSpell: preCast, PostCastSpell: postCast,
            AlignmentGate: alignmentGate, RaceGate: raceGate, AbilityGate: abilityGate);
        return true;
    }

    private static void ClassifyHint(
        string? raw,
        out RoomExitHint hint,
        out int statReq,
        out bool canBash,
        out int keyItemId,
        out int toll,
        out IReadOnlyList<string>? textCommands,
        out int trapDamage,
        out int minLevel,
        out int maxLevel,
        out int classGate,
        out int preCast,
        out int postCast,
        out (int Lo, int Hi)? alignmentGate,
        out int raceGate,
        out AbilityGate? abilityGate)
    {
        abilityGate = null;
        hint = RoomExitHint.None;
        statReq = 0;
        canBash = true;
        keyItemId = 0;
        toll = 0;
        textCommands = null;
        trapDamage = 0;
        minLevel = 0;
        maxLevel = 0;
        classGate = 0;
        preCast = 0;
        postCast = 0;
        alignmentGate = null;
        raceGate = 0;

        if (string.IsNullOrEmpty(raw)) return;

        // Prefix-tag match — order matters: more specific shapes first.
        // ----------------------------------------------------------------
        if (raw.StartsWith("Spell Trap", StringComparison.OrdinalIgnoreCase)
         || raw.StartsWith("Trap",       StringComparison.OrdinalIgnoreCase))
        {
            hint = RoomExitHint.Trap;
            // "(Trap, 36 damage)" → 36. Many trap cells carry no
            // damage figure (older exports); TrapDamage stays 0 and
            // the tooltip / walker treat the absence as "unknown".
            Match dmgM = TrapDamageRegex().Match(raw);
            if (dmgM.Success) int.TryParse(dmgM.Groups[1].ValueSpan, out trapDamage);
            return;
        }

        if (raw.StartsWith("Text:", StringComparison.OrdinalIgnoreCase))
        {
            hint = RoomExitHint.Text;
            string list = raw[5..].Trim();
            var cmds = new List<string>(4);
            foreach (string raw2 in list.Split(','))
            {
                string token = raw2.Trim();
                if (token.Length > 0) cmds.Add(token);
            }
            if (cmds.Count > 0) textCommands = cmds;
            return;
        }

        if (raw.StartsWith("Toll", StringComparison.OrdinalIgnoreCase))
        {
            hint = RoomExitHint.Toll;
            Match m = NumberAfterColon().Match(raw);
            if (m.Success) int.TryParse(m.Groups[1].ValueSpan, out toll);
            return;
        }

        if (raw.StartsWith("Ticket", StringComparison.OrdinalIgnoreCase))
        {
            hint = RoomExitHint.Ticket;
            Match m = NumberAfterColon().Match(raw);
            if (m.Success) int.TryParse(m.Groups[1].ValueSpan, out keyItemId);
            return;
        }

        if (raw.StartsWith("Item", StringComparison.OrdinalIgnoreCase))
        {
            // Distinguishing Item (inventory check) vs Teleport (room
            // CMD chain) requires the Room.Cmd field on the source room,
            // which isn't visible at exit-parse time. Classify as Item
            // here; RoomGraphManager promotes to Teleport in a second
            // pass after the source room's Cmd has been read.
            hint = RoomExitHint.Item;
            Match m = NumberAfterColon().Match(raw);
            if (m.Success) int.TryParse(m.Groups[1].ValueSpan, out keyItemId);
            return;
        }

        if (raw.StartsWith("Key", StringComparison.OrdinalIgnoreCase))
        {
            hint = RoomExitHint.KeyLocked;
            Match keyM = NumberAfterColon().Match(raw);
            if (keyM.Success) int.TryParse(keyM.Groups[1].ValueSpan, out keyItemId);
            // Optional stat-alt: "or N picklocks" / "or N picklocks/strength"
            (statReq, canBash) = ParsePicklocksClause(raw);
            return;
        }

        if (raw.StartsWith("Door", StringComparison.OrdinalIgnoreCase))
        {
            // "Door, Key: N" → key-locked even though the prefix says Door.
            if (raw.Contains("Key", StringComparison.OrdinalIgnoreCase))
            {
                hint = RoomExitHint.KeyLocked;
                Match keyM = NumberAfterColon().Match(raw);
                if (keyM.Success) int.TryParse(keyM.Groups[1].ValueSpan, out keyItemId);
            }
            else
            {
                hint = RoomExitHint.Door;
            }
            (statReq, canBash) = ParsePicklocksClause(raw);
            return;
        }

        if (raw.StartsWith("Hidden", StringComparison.OrdinalIgnoreCase))
        {
            // "Hidden/Passable" / "Hidden/Passage" — exit isn't shown
            // in "Obvious exits:" but a plain cardinal traverses it.
            // No special walker behaviour; classify as None so the
            // walker treats it as a normal step.
            string after = raw[6..].TrimStart('/', ' ', ',');
            if (after.StartsWith("Passable", StringComparison.OrdinalIgnoreCase)
             || after.StartsWith("Passage",  StringComparison.OrdinalIgnoreCase))
            {
                hint = RoomExitHint.None;
                return;
            }

            // "Hidden, Needs N Actions" → multi-action. "Hidden/Unknown" is the
            // import's label for a hidden exit whose opener it couldn't classify —
            // in the data it's revealed by an Action cell on the same room (the
            // Secret Library's `move rug`), never by a search, so treat it as
            // action-gated and let the graph's action pass attach the commands.
            if ((raw.Contains("Needs", StringComparison.OrdinalIgnoreCase)
                 && raw.Contains("Action", StringComparison.OrdinalIgnoreCase))
             || after.StartsWith("Unknown", StringComparison.OrdinalIgnoreCase))
            {
                hint = RoomExitHint.MultiActionHidden;
                return;
            }

            // Plain "(Hidden)" → searchable via sea <dir>.
            hint = RoomExitHint.SearchableHidden;
            return;
        }

        // "(Level: MIN to MAX)" — a level-gated cardinal step. The
        // movement stays a plain cardinal (hint = None); the window
        // captures who may traverse it. 0 in the min slot = no floor;
        // 0 or 999 in the max slot = no cap (both MDB no-cap sentinels).
        if (raw.StartsWith("Level", StringComparison.OrdinalIgnoreCase))
        {
            Match m = LevelRangeRegex().Match(raw);
            if (m.Success)
            {
                int.TryParse(m.Groups[1].ValueSpan, out minLevel);
                int.TryParse(m.Groups[2].ValueSpan, out int rawMax);
                maxLevel = rawMax is 0 or 999 ? 0 : rawMax;
            }
            return;  // hint stays None — movement is still a plain cardinal step
        }

        // "(Class: N OK, M NO)" — a class-gated cardinal step. Only class
        // Number N may traverse; the movement stays a plain cardinal (hint
        // None). The "M NO" count is always 0 in observed data and its
        // non-zero meaning is unconfirmed, so we parse only the allowed
        // class and leave the rest in RawHint.
        if (raw.StartsWith("Class", StringComparison.OrdinalIgnoreCase))
        {
            Match m = ClassGateRegex().Match(raw);
            if (m.Success) int.TryParse(m.Groups[1].ValueSpan, out classGate);
            return;  // hint stays None — movement is still a plain cardinal step
        }

        // "(Race: N OK, M NO)" — the class gate's twin: only race Number N may
        // traverse, and the movement stays a plain cardinal.
        if (raw.StartsWith("Race", StringComparison.OrdinalIgnoreCase))
        {
            Match m = RaceGateRegex().Match(raw);
            if (m.Success) int.TryParse(m.Groups[1].ValueSpan, out raceGate);
            return;
        }

        // "(Cast: pre-N, post-M)" — stepping this exit fires spell N before the
        // move and spell M after it (0 = no cast that side). The movement stays
        // a plain cardinal (hint None); the cast is captured on
        // PreCastSpell/PostCastSpell so the map can flag it and the graph-build
        // pass can promote a random-teleport post-cast to a portal. Whether the
        // post-cast spell teleports (and randomly) needs the spell catalog, so
        // that classification happens later in RoomGraphManager, not here.
        if (raw.StartsWith("Cast", StringComparison.OrdinalIgnoreCase))
        {
            Match preM = CastPreRegex().Match(raw);
            if (preM.Success) int.TryParse(preM.Groups[1].ValueSpan, out preCast);
            Match postM = CastPostRegex().Match(raw);
            if (postM.Success) int.TryParse(postM.Groups[1].ValueSpan, out postCast);
            return;  // hint stays None — movement is still a plain cardinal step
        }

        // "(Alignment: LOW to HIGH)" — an alignment-gated cardinal step (an evil /
        // good entrance). The movement stays a plain cardinal (hint None); the
        // numeric window captures who may traverse it. Parsed via the confirmed
        // band→value ladder; an unrecognised band leaves the exit ungated rather
        // than mis-gated.
        if (raw.StartsWith("Alignment", StringComparison.OrdinalIgnoreCase))
        {
            alignmentGate = Calculators.AlignmentBands.ParseGate(raw);
            return;  // hint stays None — movement is still a plain cardinal step
        }

        // "(Ability: N w/value LO to HI)" — a cardinal step open to a character whose
        // own value of ability N lies in LO..HI, both ends counted (GAME_MECHANICS
        // "Quest-gated exits"). The movement stays a plain cardinal. Ability 0 gates
        // nobody, and a top of 999 is the data's "no cap" beside a lower floor.
        if (raw.StartsWith("Ability", StringComparison.OrdinalIgnoreCase))
        {
            Match m = AbilityGateRegex().Match(raw);
            if (m.Success
                && int.TryParse(m.Groups[1].ValueSpan, out int ability) && ability > 0
                && int.TryParse(m.Groups[2].ValueSpan, out int lo)
                && int.TryParse(m.Groups[3].ValueSpan, out int hi))
                abilityGate = new AbilityGate(ability, lo, hi >= 999 && lo < hi ? int.MaxValue : hi);
            return;  // hint stays None — movement is still a plain cardinal step
        }

        // A Timed restriction is not gated: the walker treats it as None, and RawHint
        // carries the detail forward.
    }

    // Pull "N picklocks" / "N picklocks/strength" out of a modifier string. Used
    // by both Door and Key-with-alt branches. Returns (0, true) when no clause
    // is present.
    private static (int StatRequirement, bool CanBash) ParsePicklocksClause(string raw)
    {
        if (!raw.Contains("picklocks", StringComparison.OrdinalIgnoreCase))
            return (0, true);

        int statReq = 0;
        Match num = PicklockStatRx().Match(raw);
        if (num.Success) int.TryParse(num.Groups[1].ValueSpan, out statReq);
        // "picklocks/strength" → bashable, "picklocks" alone → pick only.
        bool canBash = raw.Contains("picklocks/strength", StringComparison.OrdinalIgnoreCase);
        return (statReq, canBash);
    }

    // Matches the first decimal number after a colon in a modifier
    // (key/item/ticket id, toll cost).
    [GeneratedRegex(@":\s*(\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex NumberAfterColon();

    // Matches the picklock skill number — "[N picklocks" or "or N picklocks".
    [GeneratedRegex(@"(?:\[|\bor\s+)(\d+)\s+picklocks", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PicklockStatRx();

    // Matches a trap-damage figure inside the trap modifier — "Trap, 36 damage".
    [GeneratedRegex(@"(\d+)\s+damage", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TrapDamageRegex();

    // Matches the level window in a "Level: MIN to MAX" modifier.
    [GeneratedRegex(@"Level:\s*(\d+)\s+to\s+(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LevelRangeRegex();

    // Matches the allowed class Number in a "Class: N OK, M NO" modifier.
    [GeneratedRegex(@"Class:\s*(\d+)\s*OK", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ClassGateRegex();

    // Matches the allowed race Number in a "Race: N OK, M NO" modifier.
    [GeneratedRegex(@"Race:\s*(\d+)\s*OK", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RaceGateRegex();

    // Matches the ability and its window in an "Ability: N w/value LO to HI" modifier.
    [GeneratedRegex(@"Ability:\s*(\d+)\s+w/value\s+(\d+)\s+to\s+(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AbilityGateRegex();

    // Matches the pre-move spell Number in a "Cast: pre-N, post-M" modifier.
    [GeneratedRegex(@"pre-(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CastPreRegex();

    // Matches the post-move spell Number in a "Cast: pre-N, post-M" modifier.
    [GeneratedRegex(@"post-(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CastPostRegex();
}
