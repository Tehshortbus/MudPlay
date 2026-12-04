using System.Collections.Generic;
using MudPlay.Services;

namespace MudPlay.Game.Map;

// Resolves a TBInfo CMD chain into the player-typed keywords for a remoteaction
// directive. Sibling to TBInfoTeleportResolver — same Action-string parse shape,
// different terminal directive.
//
// A remoteaction line looks like this (verified against the v1.11p data for map
// 9 / room 1012, CMD 1422):
//
//     clear rubble:testskill strength 0 1423:remoteaction 1012 1840 0 0
//     move rubble:testskill strength 0 1423:remoteaction 1012 1840 0 0
//     push rubble:testskill strength 0 1423:remoteaction 1012 1840 0 0
//
// Each line's first colon-separated token is the keyword the player types. The
// middle testskill may gate success on a stat check; the final remoteaction
// describes what changes in the world when the check passes. For the hover
// tooltip we only care about surfacing the keyword candidates — the user wants
// to know what to type. The walker's prerequisite-action expander owns the full
// semantics (skill check + remote-action firing).
public static class TBInfoActionResolver
{
    // Yields the player-typed keyword from each line in the CMD's Action chain
    // that ends with a remoteaction directive. Skips lines without such a
    // directive (teleport / message-only branches are not action
    // prerequisites). Duplicates preserved because the order in the Action chain
    // may be meaningful to the user (recognised verbs first, synonyms second).
    public static IEnumerable<string> EnumerateRemoteActionKeywords(TBInfoStore store, int roomCmd)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (roomCmd <= 0) yield break;

        TBInfoEntry? entry = store.GetEntry(roomCmd);
        if (entry is null || string.IsNullOrWhiteSpace(entry.Action)) yield break;

        foreach (string raw in entry.Action.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;

            string[] parts = line.Split(':', StringSplitOptions.TrimEntries);
            if (parts.Length < 2) continue;

            string keyword = parts[0];
            if (string.IsNullOrWhiteSpace(keyword)) continue;

            bool hasRemote = false;
            for (int i = 1; i < parts.Length; i++)
            {
                if (parts[i].StartsWith("remoteaction", StringComparison.OrdinalIgnoreCase))
                {
                    hasRemote = true;
                    break;
                }
            }
            if (hasRemote) yield return keyword;
        }
    }

    // One room-CMD remoteaction that reveals a hidden exit: the keyword the player
    // types, the room whose exit it opens, and the direction index of that exit
    // (0..9 = N,S,E,W,NE,NW,SE,SW,U,D — the RemoteAction arg order the game uses).
    // Rolled: a `testskill` stands between the keyword and the remoteaction.
    // Requires: the ability windows the line checks before it (`checkability`, at
    // least; `testability`, at most), null with none.
    public readonly record struct RemoteActionExit(string Keyword, int RoomNumber, int DirectionIndex, bool Rolled = false,
        IReadOnlyList<AbilityGate>? Requires = null);

    // Yields each `<keyword>:…:remoteaction <room> <msg> <var> <dir>` line in a
    // room's CMD chain as a RemoteActionExit. Unlike EnumerateRemoteActionKeywords
    // (tooltip-only — keyword alone), this carries the room + direction the action
    // reveals so the graph build can promote that hidden exit into a routable,
    // satisfiable action. A `testskill` ahead of the remoteaction doesn't change
    // what is typed, but its roll can miss (on Stock even at difficulty 0), so it
    // is reported as Rolled for the engines to retry on.
    public static IEnumerable<RemoteActionExit> EnumerateRemoteActions(TBInfoStore store, int roomCmd)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (roomCmd <= 0) yield break;

        TBInfoEntry? entry = store.GetEntry(roomCmd);
        if (entry is null || string.IsNullOrWhiteSpace(entry.Action)) yield break;

        foreach (string raw in entry.Action.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;

            string[] parts = line.Split(':', StringSplitOptions.TrimEntries);
            if (parts.Length < 2) continue;

            string keyword = parts[0];
            if (string.IsNullOrWhiteSpace(keyword)) continue;

            bool rolled = false;
            Dictionary<int, AbilityGate>? gates = null;
            for (int i = 1; i < parts.Length; i++)
            {
                if (parts[i].StartsWith("testskill", StringComparison.OrdinalIgnoreCase)) rolled = true;
                if (TryParseAbilityCheck(parts[i], out int ability, out int value, out bool atLeast))
                {
                    gates ??= new();
                    AbilityGate had = gates.TryGetValue(ability, out AbilityGate known) ? known : new AbilityGate(ability, 0);
                    gates[ability] = atLeast ? had with { Min = Math.Max(had.Min, value) } : had with { Max = Math.Min(had.Max, value) };
                }
                if (!parts[i].StartsWith("remoteaction", StringComparison.OrdinalIgnoreCase)) continue;
                if (TryParseRemoteAction(parts[i], out int room, out int dir) && room > 0 && dir is >= 0 and <= 9)
                    yield return new RemoteActionExit(keyword, room, dir, rolled, gates?.Values.ToList());
                break;
            }
        }
    }

    // `checkability <ability> <value> [failTB]` lets a line go on for a character whose
    // own value of the ability is at least value; `testability <ability> <value>
    // [failTB]` for one at most value (GAME_MECHANICS "Quest-gated exits").
    private static bool TryParseAbilityCheck(string token, out int ability, out int value, out bool atLeast)
    {
        ability = value = 0;
        atLeast = token.StartsWith("checkability ", StringComparison.OrdinalIgnoreCase);
        if (!atLeast && !token.StartsWith("testability ", StringComparison.OrdinalIgnoreCase)) return false;
        string[] w = token.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return w.Length >= 3 && int.TryParse(w[1], out ability) && ability > 0 && int.TryParse(w[2], out value);
    }

    // `remoteaction <room> <message> <var> <direction> …` — the room is the first
    // number, the direction index is the fourth (message + one variable sit
    // between). Mirrors TBInfoActionDecoder.ParseRemoteAction's arg positions.
    private static bool TryParseRemoteAction(string token, out int room, out int direction)
    {
        room = 0;
        direction = -1;
        string[] w = token.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (w.Length < 5) return false;                 // remoteaction room msg var dir
        return int.TryParse(w[1], out room) & int.TryParse(w[4], out direction);
    }

    // Yields the player-typed keyword from each line whose directive chain performs
    // an in-place effect — a `giveitem` or `random` directive — the mine / gather
    // commands in the Dwarven Mines ("mine ore", "mine vein", …, which yield ore
    // via a checkitem/testskill gate). Lines that teleport, cast, or fire a
    // remoteaction are surfaced by their own resolvers (TBInfoTeleportResolver /
    // TBInfoCastTeleportResolver / EnumerateRemoteActionKeywords), so they're
    // excluded here to keep a keyword from being listed twice. Order preserved
    // (recognised verbs first, synonyms second); duplicates left for the caller to
    // dedupe.
    public static IEnumerable<string> EnumerateRoomActionKeywords(TBInfoStore store, int roomCmd)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (roomCmd <= 0) yield break;

        TBInfoEntry? entry = store.GetEntry(roomCmd);
        if (entry is null || string.IsNullOrWhiteSpace(entry.Action)) yield break;

        foreach (string raw in entry.Action.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;

            string[] parts = line.Split(':', StringSplitOptions.TrimEntries);
            if (parts.Length < 2) continue;

            string keyword = parts[0];
            if (string.IsNullOrWhiteSpace(keyword)) continue;

            bool yieldsItem = false;
            bool routedElsewhere = false;
            for (int i = 1; i < parts.Length; i++)
            {
                string directive = parts[i];
                if (directive.StartsWith("giveitem", StringComparison.OrdinalIgnoreCase)
                 || directive.StartsWith("random", StringComparison.OrdinalIgnoreCase))
                    yieldsItem = true;
                else if (directive.StartsWith("teleport", StringComparison.OrdinalIgnoreCase)
                      || directive.StartsWith("cast", StringComparison.OrdinalIgnoreCase)
                      || directive.StartsWith("remoteaction", StringComparison.OrdinalIgnoreCase))
                    routedElsewhere = true;
            }
            if (yieldsItem && !routedElsewhere) yield return keyword;
        }
    }

    // What a room command demands of the player before it will work: the
    // keyword, the highest `price` it charges (in copper, the base coin, 0 when
    // it's free), whether the line carries several DISTINCT escalating prices,
    // and the `minlevel` floor (0 when it has none). The tiered case is the jail
    // "bribe guard" — its six powers-of-ten prices mean "the guard takes the
    // largest tier you can afford, up to the max" (confirmed by the user), so
    // only the ceiling is meaningful. A charge and a level floor travel together
    // often enough (a captain's passage carries both) that they share a row.
    public readonly record struct CommandRequirement(string Keyword, long MaxCopper, bool Tiered, int MinLevel = 0);

    // Yields the commands in a room's CMD chain that ask something of the player
    // — a `price <copper> [failTextblock]` charge (gambling, healer / summon
    // buys, passage fares, bribe guard), a `minlevel <N> [failTextblock]` floor,
    // or both, as a captain's passage carries. In each the first integer is the
    // value and a second is the refusal textblock, not part of it. MaxCopper is
    // the largest price on the line; Tiered is set when the line lists more than
    // one distinct price. A command demanding neither is not yielded.
    public static IEnumerable<CommandRequirement> EnumerateCommandRequirements(TBInfoStore store, int roomCmd)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (roomCmd <= 0) yield break;

        TBInfoEntry? entry = store.GetEntry(roomCmd);
        if (entry is null || string.IsNullOrWhiteSpace(entry.Action)) yield break;

        foreach (string raw in entry.Action.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;

            string[] parts = line.Split(':', StringSplitOptions.TrimEntries);
            if (parts.Length < 2) continue;

            string keyword = parts[0];
            if (string.IsNullOrWhiteSpace(keyword)) continue;

            long max = 0;
            int minLevel = 0;
            var distinct = new HashSet<long>();
            for (int i = 1; i < parts.Length; i++)
            {
                if (parts[i].StartsWith("minlevel ", StringComparison.OrdinalIgnoreCase))
                {
                    // `minlevel <N> [failTextblock]` — the second arg is the
                    // refusal text, not part of the level.
                    string[] lvl = parts[i][9..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (lvl.Length >= 1) int.TryParse(lvl[0], out minLevel);
                    continue;
                }
                if (!parts[i].StartsWith("price", StringComparison.OrdinalIgnoreCase)) continue;
                if (TryFirstAmount(parts[i], out long copper) && copper > 0)
                {
                    distinct.Add(copper);
                    if (copper > max) max = copper;
                }
            }
            // A level floor alone earns a row: the player still needs telling why
            // the command will refuse them, charge or no charge.
            if (distinct.Count == 0 && minLevel <= 0) continue;
            yield return new CommandRequirement(keyword, max, distinct.Count > 1, minLevel);
        }
    }

    // First whole number in a `price 100 1560` token (skips the `price` word,
    // returns 100 — the copper cost, not the trailing fail-textblock id).
    private static bool TryFirstAmount(string token, out long value)
    {
        foreach (string word in token.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (long.TryParse(word, out value)) return true;
        value = 0;
        return false;
    }

    // True when a room command only works in an empty room: a line it keys in the
    // room's CMD chain carries a `nomonsters` condition. The engine refuses that
    // line while any monster record stands in the room, an NPC as much as a
    // hostile, and prints nothing at all when the condition names no message. So
    // the rule is read from the data rather than recognised from the reply
    // (GAME_MECHANICS "Room-command refusals").
    public static bool NeedsEmptyRoom(TBInfoStore store, int roomCmd, string command)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (roomCmd <= 0 || string.IsNullOrWhiteSpace(command)) return false;

        TBInfoEntry? entry = store.GetEntry(roomCmd);
        if (entry is null || string.IsNullOrWhiteSpace(entry.Action)) return false;

        string typed = command.Trim();
        foreach (string raw in entry.Action.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = raw.Trim().Split(':', StringSplitOptions.TrimEntries);
            if (parts.Length < 2 || !parts[0].Equals(typed, StringComparison.OrdinalIgnoreCase)) continue;
            for (int i = 1; i < parts.Length; i++)
                if (StartsWithWord(parts[i], "nomonsters")) return true;
        }
        return false;
    }

    // What a room command does when none of the resolvers above explains it. The
    // four they cover (teleport, price, remoteaction, giveitem/random) are not the
    // whole directive vocabulary, so a room whose only command was one of these
    // rendered an empty tooltip — 8/461's "touch statue" summons the obsidian
    // statue carrying the town gate key and nothing surfaced it (report
    // paradigm-20260911-010954). Across the shipped sets that blind spot covers 25
    // summoning rooms, 13 ability-granting rooms, and each realm's spell-trainer
    // hall.
    public enum RoomEffectKind
    {
        Summon,         // `summon <monster>` — spawns a monster in the room.
        LearnSpell,     // `learnspell <spell>` — a trainer / totem turn-in teaches it.
        GrantAbility,   // `giveability` / `addability` — an ability or quest-flag award.
        PlaceRoomItem,  // `roomitem <item>` — drops an item on the floor to `get`.
        TakeItem,       // `takeitem <item>` — hands an item over with nothing returned.
        CastSpell,      // `cast <spell>` — a spell that doesn't move you (a teleport cast is shown as one).
    }

    // One room command explained by its effect. TargetId is the monster / spell /
    // item the directive names, or 0 for GrantAbility — an ability id has no table
    // to resolve against (quests.json ships empty in every set), so the caller
    // phrases that one without a name.
    public readonly record struct RoomEffectCommand(string Keyword, RoomEffectKind Kind, int TargetId);

    // Yields each keyword line whose effect only one of the directives above
    // explains. Lines already surfaced elsewhere (teleport / a teleporting cast /
    // remoteaction / giveitem / random) are skipped so a keyword never renders twice;
    // `price` lines are left in, and the caller drops them in favour of its own priced
    // row exactly as it does for the room-action keywords.
    //
    // castIsTeleport says whether a spell number moves its caster. A cast that
    // doesn't is an effect in its own right, and must not hide the line: every
    // `cast` used to count as "shown as a teleport", so a command that summons a
    // monster and casts a quest spell (2/12043's "lift latch") appeared nowhere
    // (report paradigm-20261007-194642). Without the predicate nothing can tell the
    // two apart, and a line with a cast is left out as before.
    //
    // One effect per keyword, highest-priority first: a summon outranks the rest
    // because a spawned monster is the consequence worth warning about before the
    // reward it guards ("touch hammer" both drops an item and summons a frost
    // hydra — the hydra is the part you want to read first).
    public static IEnumerable<RoomEffectCommand> EnumerateEffectCommands(
        TBInfoStore store, int roomCmd, Func<int, bool>? castIsTeleport = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (roomCmd <= 0) yield break;

        TBInfoEntry? entry = store.GetEntry(roomCmd);
        if (entry is null || string.IsNullOrWhiteSpace(entry.Action)) yield break;

        foreach (string raw in entry.Action.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;

            string[] parts = line.Split(':', StringSplitOptions.TrimEntries);
            if (parts.Length < 2) continue;

            string keyword = parts[0];
            if (!IsPlayerKeyword(keyword)) continue;

            bool routedElsewhere = false;
            RoomEffectKind? kind = null;
            int targetId = 0;

            for (int i = 1; i < parts.Length; i++)
            {
                string d = parts[i];
                bool cast = StartsWithWord(d, "cast");
                if (StartsWithWord(d, "teleport")
                    || (cast && (castIsTeleport is null || castIsTeleport(FirstArg(d))))
                    || StartsWithWord(d, "remoteaction") || StartsWithWord(d, "giveitem")
                    || StartsWithWord(d, "random"))
                {
                    routedElsewhere = true;
                    break;
                }
                TryTakeEffect(d, ref kind, ref targetId);
            }

            if (!routedElsewhere && kind is { } k)
                yield return new RoomEffectCommand(keyword, k, targetId);
        }
    }

    // Keep the highest-priority effect seen on a line. Priority is the declaration
    // order of RoomEffectKind, so a later-but-weaker directive can't displace one
    // already found.
    private static void TryTakeEffect(string directive, ref RoomEffectKind? kind, ref int targetId)
    {
        RoomEffectKind found;
        if (StartsWithWord(directive, "summon")) found = RoomEffectKind.Summon;
        else if (StartsWithWord(directive, "learnspell")) found = RoomEffectKind.LearnSpell;
        else if (StartsWithWord(directive, "giveability")
              || StartsWithWord(directive, "addability")) found = RoomEffectKind.GrantAbility;
        else if (StartsWithWord(directive, "roomitem")) found = RoomEffectKind.PlaceRoomItem;
        // Anomaly writes a quantity as one `takeitems <item> <count>` where Stock repeats
        // `takeitem`; either reads as the item the command takes.
        else if (StartsWithWord(directive, "takeitem") || StartsWithWord(directive, "takeitems")) found = RoomEffectKind.TakeItem;
        else if (StartsWithWord(directive, "cast") && FirstArg(directive) > 0) found = RoomEffectKind.CastSpell;
        else return;

        if (kind is { } existing && existing <= found) return;
        kind = found;
        // An ability id names nothing resolvable, so it stays 0 and the caller
        // phrases the row without a subject.
        targetId = found == RoomEffectKind.GrantAbility ? 0 : FirstArg(directive);
    }

    // True when the directive's first word is exactly `word` — `StartsWith` alone
    // would read `addability` as `add` or `takecoins` as `takeitem`'s neighbour.
    private static bool StartsWithWord(string directive, string word)
        => directive.StartsWith(word, StringComparison.OrdinalIgnoreCase)
           && (directive.Length == word.Length || directive[word.Length] == ' ');

    // First integer argument of a `<verb> <id> [failTextblock]` directive.
    private static int FirstArg(string directive)
    {
        string[] w = directive.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return w.Length >= 2 && int.TryParse(w[1], out int id) && id > 0 ? id : 0;
    }

    // A room CMD block is a keyword menu, but it can also carry directive-led
    // continuation lines and numeric d100 roll bands ("90:message 4063:summon
    // 2111"). Only a genuine player-typed keyword earns a tooltip row — without
    // this guard a roll band would surface as a command called "90".
    //
    // Sharing a first word with a directive is NOT enough to reject a line: the
    // player-house command is literally `summon healer`, and the ganghouses have
    // `summon guard` / `summon elite guard` / `summon spellbreaker`. What separates
    // them from a directive is the ARGUMENT — a directive's arguments are record
    // numbers (`summon 347`, `message 3216`, `evilaligned -50`) or further directive
    // heads (`check class`, which leads the per-race continuation lines the export
    // repeats under a trainer's keyword), while a keyword's are ordinary words. So a
    // directive head disqualifies the token only when it stands alone or its
    // argument is itself directive-shaped.
    private static bool IsPlayerKeyword(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword)) return false;

        bool allDigits = true;
        foreach (char c in keyword)
            if (!char.IsAsciiDigit(c)) { allDigits = false; break; }
        if (allDigits) return false;

        if (!EffectDirectiveHeads.Contains(FirstWord(keyword))) return true;
        string[] words = keyword.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length < 2) return false;
        return !int.TryParse(words[1], out _) && !EffectDirectiveHeads.Contains(words[1]);
    }

    private static string FirstWord(string s)
    {
        int space = s.IndexOf(' ');
        return space < 0 ? s : s[..space];
    }

    // The directive heads that can legitimately lead a line in a room CMD block.
    // A line starting with one of these is an engine continuation, not something
    // the player types.
    //
    // Shared with ItemSourceIndex: an award line that leads with a condition
    // ("failability 127:…:giveitem 1536") must not have that condition read as the
    // keyword the player types.
    internal static bool IsDirectiveHead(string word) => EffectDirectiveHeads.Contains(word);

    private static readonly HashSet<string> EffectDirectiveHeads =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "summon", "learnspell", "giveability", "addability", "roomitem", "takeitem",
            "giveitem", "teleport", "cast", "remoteaction", "price", "message", "text",
            "random", "checkitem", "clearitem", "checkability", "testability",
            "failability", "failitem", "failroomitem", "nomonsters", "needmonster",
            "minlevel", "maxlevel", "class", "race", "levelcheck", "goodaligned",
            "evilaligned", "addevil", "addgood", "check", "testskill", "givecoins",
            "takecoins", "adddelay", "delay", "addexp",
            // Anomaly's own (GAME_MECHANICS "Textblock directives — the Stock
            // interpreter's list"): Gurdal's hand-in leads with `checkitems 902 3 8625`.
            "checkitems", "takeitems", "monsteralive", "monsterdead", "failknownspell",
        };
}
