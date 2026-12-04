using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Services;

namespace MudPlay.ViewModels.GameData.Edit;

// Decodes a room spell's effect TextBlock (its Abil-148 record) into the expandable
// effect tree shown on the spell's Game Data tab. Two block shapes recur:
//   • a CONDITIONAL block whose lines lead with gates (minlevel/maxlevel/checkitem/
//     failitem) then a terminal random/effect — each becomes a tinted branch header;
//   • a WEIGHTED block whose lines lead with a cumulative threshold — each becomes an
//     outcome with its own percentage.
// Effects resolve to linked runs (summon → Monster record, cast → Spell record,
// teleport → map room). A random block that is nothing but teleports collapses to a
// one-line summary ("a random room — N destinations") so a 100-entry sweep table
// doesn't flood the tree. Pure read of the active set's tables; cycle- and depth-
// guarded. AppServices openers are touched only inside deferred link commands.
public static class SpellEffectTreeDecoder
{
    private const int MaxDepth = 7;
    // A random block with at least this many teleport-only outcomes collapses to a
    // summary line instead of listing every destination.
    private const int TeleportCollapseThreshold = 4;

    private static readonly HashSet<string> ConditionVerbs = new(StringComparer.OrdinalIgnoreCase)
        { "minlevel", "maxlevel", "checkitem", "failitem", "checkability", "class", "race" };

    public static IReadOnlyList<SpellEffectNode> Decode(GameDataCache cache, int textblockNumber)
    {
        ArgumentNullException.ThrowIfNull(cache);
        if (textblockNumber <= 0) return Array.Empty<SpellEffectNode>();
        if (cache.GetTable("TBInfo") is not { } tbDoc) return Array.Empty<SpellEffectNode>();

        var tb = new Dictionary<int, GameRow>();
        foreach (GameRow e in tbDoc.Rows)
        {
            int n = ReadInt(e, "Number");
            if (n > 0) tb.TryAdd(n, e);
        }
        var ctx = new Ctx(cache, tb);
        return DecodeBlock(ctx, textblockNumber, 0, new HashSet<int>());
    }

    private sealed record Ctx(GameDataCache Cache, Dictionary<int, GameRow> Tb)
    {
        // The room's name, trimmed: the Rooms table's, or the one learned for a room
        // the table leaves unnamed. False when it has neither.
        public bool TryRoomName((int Map, int Room) key, out string name)
        {
            string found = Game.GameData.RoomNameIndex.NameOf(Cache, key.Map, key.Room);
            name = found.Trim();
            return name.Length > 0 && found[0] != '\0';
        }
    }

    private static IReadOnlyList<SpellEffectNode> DecodeBlock(Ctx ctx, int tbNum, int depth, HashSet<int> ancestors)
    {
        if (tbNum <= 0 || depth > MaxDepth || !ancestors.Add(tbNum)) return Array.Empty<SpellEffectNode>();
        try
        {
            if (!ctx.Tb.TryGetValue(tbNum, out GameRow entry)) return Array.Empty<SpellEffectNode>();
            string action = entry.TryGetProperty("Action", out GameValue a) && a.ValueKind == JsonValueKind.String
                ? a.GetString() ?? string.Empty : string.Empty;

            var nodes = new List<SpellEffectNode>();
            int prevThreshold = 0;
            foreach (string rawLine in action.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0) continue;
                var cmds = new List<string>();
                foreach (string c in line.Split(':')) { string t = c.Trim(); if (t.Length > 0) cmds.Add(t); }
                if (cmds.Count == 0) continue;

                if (IsThreshold(cmds[0], out int threshold))
                {
                    int pct = Math.Max(0, threshold - prevThreshold);
                    prevThreshold = threshold;
                    nodes.Add(BuildSequenceNode(ctx, pct, cmds.GetRange(1, cmds.Count - 1), depth, ancestors));
                }
                else
                {
                    nodes.Add(BuildBranch(ctx, cmds, depth, ancestors));
                }
            }
            return nodes;
        }
        finally { ancestors.Remove(tbNum); }
    }

    // A conditional line: its LEADING gate commands form the (tinted) branch header;
    // the rest is the terminal effect / random rolled when the gate passes.
    private static SpellEffectNode BuildBranch(Ctx ctx, List<string> cmds, int depth, HashSet<int> ancestors)
    {
        int i = 0;
        var gates = new List<string>();
        bool hasFail = false, hasCheck = false;
        while (i < cmds.Count && TryGate(ctx, cmds[i], out string phrase))
        {
            (string verb, _) = Parse(cmds[i]);
            if (verb == "failitem") hasFail = true;
            else if (verb == "checkitem") hasCheck = true;
            gates.Add(phrase);
            i++;
        }
        string tone = hasFail && !hasCheck ? "danger" : hasCheck ? "accent" : "neutral";
        var rest = cmds.GetRange(i, cmds.Count - i);
        return new SpellEffectNode
        {
            Runs = new[] { new MdbInline(gates.Count > 0 ? string.Join(", ", gates) : "on entry") },
            Children = BuildTerminalChildren(ctx, rest, depth, ancestors),
            IsBranch = true,
            Tone = tone,
            IsExpanded = true,
        };
    }

    // The terminal of a branch (after its leading gates): a bare `random` redirects
    // straight to that block's weighted outcomes (no wrapper node); anything else is a
    // single ordered sequence node.
    private static IReadOnlyList<SpellEffectNode> BuildTerminalChildren(Ctx ctx, List<string> cmds, int depth, HashSet<int> ancestors)
    {
        if (cmds.Count == 0) return Array.Empty<SpellEffectNode>();
        if (cmds.Count == 1 && Parse(cmds[0]).Verb == "random")
        {
            int random = ArgInt(Parse(cmds[0]).Args, 0);
            if (TryCollapseTeleports(ctx, random) is { } tele)
                return new[] { new SpellEffectNode { Runs = tele.Summary, Children = tele.Rooms, IsExpanded = false } };
            return DecodeBlock(ctx, random, depth + 1, ancestors);
        }
        return new[] { BuildSequenceNode(ctx, null, cmds, depth, ancestors) };
    }

    // A weighted outcome — or any effect sequence — built in COMMAND ORDER. Leading
    // gates prefix this node; effects up to the next gate are its own line; a `random`
    // redirect fills its children; and a gate that appears AFTER an effect nests the
    // remainder as a child (the game runs the line top-down and a failed gate aborts the
    // rest, so `summon A : nomonsters : summon B` means "A always, then B only if the
    // room is empty" — not "A and B when empty").
    private static SpellEffectNode BuildSequenceNode(Ctx ctx, int? pct, List<string> cmds, int depth, HashSet<int> ancestors)
    {
        int i = 0;
        var gates = new List<string>();
        while (i < cmds.Count && TryGate(ctx, cmds[i], out string phrase)) { gates.Add(phrase); i++; }

        var effectCmds = new List<string>();
        var randoms = new List<int>();
        for (; i < cmds.Count; i++)
        {
            if (TryGate(ctx, cmds[i], out _)) break;   // a gate after effects → nested tail child
            (string verb, string[] args) = Parse(cmds[i]);
            if (verb == "random") randoms.Add(ArgInt(args, 0));
            else effectCmds.Add(cmds[i]);
        }
        // A line that rolls several tables (a chest: `random 871:random 871:random 874`)
        // gets every roll, each as its own node; one roll stays inline as before.
        int random = randoms.Count == 1 ? randoms[0] : 0;
        int tailStart = i;

        IReadOnlyList<MdbInline> effectRuns = BuildEffectRuns(ctx, effectCmds);
        var runs = new List<MdbInline>();
        if (gates.Count > 0) runs.Add(new MdbInline($"if {string.Join(", ", gates)} — "));
        runs.AddRange(effectRuns);

        var children = new List<SpellEffectNode>();
        bool collapsedRandom = false, collapsedTeleport = false;
        if (random > 0)
        {
            if (TryCollapseTeleports(ctx, random) is { } tele)
            {
                // Summary on this line; the individual rooms become hidden children so
                // the "N destinations" can be expanded to see them.
                runs.AddRange(tele.Summary);
                children.AddRange(tele.Rooms);
                collapsedRandom = true;
                collapsedTeleport = true;
            }
            else children.AddRange(DecodeBlock(ctx, random, depth + 1, ancestors));
        }
        if (randoms.Count > 1)
            foreach (int table in randoms)
            {
                IReadOnlyList<SpellEffectNode> outcomes = TryCollapseTeleports(ctx, table) is { } t
                    ? new[] { new SpellEffectNode { Runs = t.Summary, Children = t.Rooms, IsExpanded = false } }
                    : DecodeBlock(ctx, table, depth + 1, ancestors);
                children.Add(new SpellEffectNode
                {
                    Runs = new[] { new MdbInline("one roll of:") },
                    Children = outcomes,
                    IsExpanded = depth < 1,
                });
            }
        if (tailStart < cmds.Count)
            children.Add(BuildSequenceNode(ctx, null, cmds.GetRange(tailStart, cmds.Count - tailStart), depth, ancestors));

        if (effectRuns.Count == 0 && !collapsedRandom && children.Count == 0)
            runs.Add(new MdbInline("nothing"));

        // A collapsed room sweep starts closed even at the top level; other nodes follow
        // the shallow-open rule.
        bool expanded = !collapsedTeleport && depth < 1;
        return new SpellEffectNode { Percent = pct, Runs = runs, Children = children, IsExpanded = expanded };
    }

    // A gate command (level / carry / no-NPCs) and its human phrase, or false for an
    // effect command. `nomonsters` is a CONDITION — the line fires only when the room
    // holds no NPCs — not an effect that clears the room.
    private static bool TryGate(Ctx ctx, string cmd, out string phrase)
    {
        (string verb, string[] args) = Parse(cmd);
        switch (verb)
        {
            case "nomonsters": phrase = "no NPCs in the room"; return true;
            case "minlevel": phrase = $"level ≥ {Arg(args, 0)}"; return true;
            case "maxlevel": phrase = $"level ≤ {Arg(args, 0)}"; return true;
            case "checkitem": phrase = "carrying " + ItemName(ctx, Arg(args, 0)); return true;
            case "failitem": phrase = "not carrying " + ItemName(ctx, Arg(args, 0)); return true;
            // GAME_MECHANICS "Textblock directives — the Stock interpreter's list" and "NPC
            // keyword hand-over detection": failability stops the line for a holder of the
            // flag; checkability passes at the value or above, testability at or below.
            case "failability": phrase = $"quest flag {Arg(args, 0)} not held yet"; return true;
            case "checkability": phrase = $"quest flag {Arg(args, 0)} ≥ {Arg(args, 1)}"; return true;
            case "testability": phrase = $"quest flag {Arg(args, 0)} ≤ {Arg(args, 1)}"; return true;
            case "roomitem": phrase = ItemName(ctx, Arg(args, 0)) + " in the room"; return true;
            case "failroomitem": phrase = ItemName(ctx, Arg(args, 0)) + " not in the room"; return true;
            case "checkitems": phrase = $"carrying {Arg(args, 1)} {ItemName(ctx, Arg(args, 0))}"; return true;
            case "evilaligned": phrase = $"evil points ≥ {Arg(args, 0)}"; return true;
            case "goodaligned": phrase = $"evil points ≤ {Arg(args, 0)}"; return true;
            case "checkspell": phrase = "under " + SpellName(ctx, ArgInt(args, 0)); return true;
            case "failspell": phrase = "not under " + SpellName(ctx, ArgInt(args, 0)); return true;
            case "testskill": phrase = $"{Arg(args, 0)} check against {Arg(args, 1)}"; return true;
            case "monsters": phrase = "monsters in the room"; return true;
            case "needmonster": phrase = MonsterName(ctx, ArgInt(args, 0)) + " in the room"; return true;
            case "monsteralive": phrase = MonsterName(ctx, ArgInt(args, 0)) + " alive somewhere"; return true;
            case "monsterdead": phrase = MonsterName(ctx, ArgInt(args, 0)) + " dead"; return true;
        }
        if (ConditionVerbs.Contains(verb))
        {
            phrase = args.Length > 0 ? $"{verb} {string.Join(" ", args)}" : verb;
            return true;
        }
        phrase = string.Empty;
        return false;
    }

    // Build the display runs for a set of effect commands (summon / cast / teleport),
    // resolving names to links. Consecutive identical summons collapse to "×N".
    // Conditions (nomonsters / level / carry) are split out upstream by the sequence walk.
    private static IReadOnlyList<MdbInline> BuildEffectRuns(Ctx ctx, List<string> cmds)
    {
        var runs = new List<MdbInline>();
        int i = 0;
        while (i < cmds.Count)
        {
            (string verb, string[] args) = Parse(cmds[i]);
            switch (verb)
            {
                case "summon":
                {
                    int mon = ArgInt(args, 0);
                    int count = 1;
                    while (i + 1 < cmds.Count && Parse(cmds[i + 1]) is var (v2, a2) && v2 == "summon" && ArgInt(a2, 0) == mon)
                    { count++; i++; }
                    AddSep(runs);
                    runs.Add(MonsterLink(ctx, mon));
                    if (count > 1) runs.Add(new MdbInline($" ×{count}"));
                    break;
                }
                case "cast":
                    AddSep(runs);
                    runs.Add(new MdbInline("casts "));
                    runs.Add(SpellLink(ctx, ArgInt(args, 0)));
                    break;
                case "teleport":
                {
                    int room = ArgInt(args, 0), map = ArgInt(args, 1);
                    AddSep(runs);
                    runs.Add(new MdbInline("→ "));
                    runs.Add(RoomLink(ctx, map, room));
                    break;
                }
                case "giveitem":
                    AddSep(runs);
                    runs.Add(new MdbInline("gives " + ItemName(ctx, Arg(args, 0))));
                    break;
                case "takeitem":
                    AddSep(runs);
                    runs.Add(new MdbInline("takes " + ItemName(ctx, Arg(args, 0))));
                    break;
                case "takeitems":
                    AddSep(runs);
                    runs.Add(new MdbInline($"takes {Arg(args, 1)} {ItemName(ctx, Arg(args, 0))}"));
                    break;
                case "hideitem":
                    AddSep(runs);
                    runs.Add(new MdbInline($"puts {ItemName(ctx, Arg(args, 0))} in the room, hidden"));
                    break;
                case "clearitem":
                    AddSep(runs);
                    runs.Add(new MdbInline(ArgInt(args, 0) > 0 ? $"removes {ItemName(ctx, Arg(args, 0))} from the room" : "clears the room's items"));
                    break;
                case "givecoins":
                    AddSep(runs);
                    runs.Add(new MdbInline($"gives {Arg(args, 0)} {Denomination(Arg(args, 1))}"));
                    break;
                case "price":
                    AddSep(runs);
                    runs.Add(new MdbInline("costs " + Game.Calculators.ShopPriceCalculator.FormatCopper(ArgInt(args, 0))));
                    break;
                // `addexp 0` is the data's filler for an outcome that does nothing (the
                // sea crossing's 30% roll).
                case "addexp":
                    if (ArgInt(args, 0) == 0) break;
                    AddSep(runs);
                    runs.Add(new MdbInline($"+{Arg(args, 0)} experience"));
                    break;
                case "addevil":
                    AddSep(runs);
                    runs.Add(new MdbInline($"evil points {(ArgInt(args, 0) >= 0 ? "+" : string.Empty)}{Arg(args, 0)}"));
                    break;
                case "learnspell":
                    AddSep(runs);
                    runs.Add(new MdbInline("teaches "));
                    runs.Add(SpellLink(ctx, ArgInt(args, 0)));
                    break;
                case "addability":
                    AddSep(runs);
                    runs.Add(new MdbInline($"adds {Arg(args, 1)} to quest flag {Arg(args, 0)}"));
                    break;
                case "removeability":
                    AddSep(runs);
                    runs.Add(new MdbInline($"removes quest flag {Arg(args, 0)}"));
                    break;
                // What the game prints and how it paces the line: no effect to show.
                case "message":
                case "text":
                case "roomtext":
                case "delay":
                case "adddelay":
                    break;
                case "giveability":
                {
                    int flag = ArgInt(args, 0), value = ArgInt(args, 1);
                    AddSep(runs);
                    runs.Add(new MdbInline($"sets quest flag {Arg(args, 0)} to {Arg(args, 1)}"));
                    // A mark the realm's other commands check before they teleport (a
                    // roost the fliers may then carry you to): name where it opens.
                    List<(int Map, int Room)> opens = TeleportsOpenedBy(ctx, flag, value);
                    if (opens.Count > 0)
                    {
                        runs.Add(new MdbInline(", which opens the way → "));
                        for (int k = 0; k < opens.Count; k++)
                        {
                            if (k > 0) runs.Add(new MdbInline(", "));
                            runs.Add(RoomLink(ctx, opens[k].Map, opens[k].Room, RoomLabel(ctx, opens[k].Map, opens[k].Room)));
                        }
                    }
                    break;
                }
                default:
                    // A step the tree doesn't phrase is shown as written, so a line never
                    // reads as "nothing" for doing something unrecognised: one GAME_MECHANICS
                    // doesn't define (failknownspell, droproomitem, setability) included. Stray bytes the
                    // data carries in place of a step (a NUL, "!!!") have no letters.
                    if (verb.Any(char.IsLetter))
                    {
                        AddSep(runs);
                        runs.Add(new MdbInline(cmds[i].Trim()));
                    }
                    break;
            }
            i++;
        }
        return runs;
    }

    // `givecoins N [R|P|G|S|C]`: copper when none is named (GAME_MECHANICS "Textblock
    // directives — the Stock interpreter's list").
    private static string Denomination(string letter) => letter.ToUpperInvariant() switch
    {
        "R" => "runic",
        "P" => "platinum",
        "G" => "gold",
        "S" => "silver",
        _ => "copper",
    };

    // The rooms a textblock line teleports to once it has checked the flag at or below
    // the value given: `checkability 241 1:…:teleport 1 112`.
    private static List<(int Map, int Room)> TeleportsOpenedBy(Ctx ctx, int flag, int value)
    {
        List<(int Map, int Room)> rooms = new();
        if (flag <= 0) return rooms;
        foreach (GameRow row in ctx.Tb.Values)
        {
            if (!row.TryGetProperty("Action", out GameValue a) || a.ValueKind != JsonValueKind.String) continue;
            foreach (string rawLine in (a.GetString() ?? string.Empty).Split('\n'))
            {
                bool gated = false;
                foreach (string c in rawLine.Split(':'))
                {
                    (string verb, string[] args) = Parse(c.Trim());
                    if (verb == "checkability" && ArgInt(args, 0) == flag && ArgInt(args, 1) <= value) gated = true;
                    else if (verb == "teleport" && gated && !rooms.Contains((ArgInt(args, 1), ArgInt(args, 0))))
                        rooms.Add((ArgInt(args, 1), ArgInt(args, 0)));
                }
            }
        }
        return rooms;
    }

    // If a random block is all teleports (a sweep / crossing table), collapse it to a
    // one-line summary whose hidden children are the individual destination rooms — so a
    // 99-room sweep reads as one line but still expands to every room. Null when the
    // block isn't a teleport-only table.
    private static (IReadOnlyList<MdbInline> Summary, IReadOnlyList<SpellEffectNode> Rooms)? TryCollapseTeleports(Ctx ctx, int tbNum)
    {
        if (!ctx.Tb.TryGetValue(tbNum, out GameRow entry)) return null;
        string action = entry.TryGetProperty("Action", out GameValue a) && a.ValueKind == JsonValueKind.String
            ? a.GetString() ?? string.Empty : string.Empty;

        var dests = new List<(int Map, int Room)>();
        foreach (string rawLine in action.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0) continue;
            var cmds = new List<string>();
            foreach (string c in line.Split(':')) { string t = c.Trim(); if (t.Length > 0) cmds.Add(t); }
            if (cmds.Count < 2 || !IsThreshold(cmds[0], out _)) return null;   // not a weighted block
            (string verb, string[] args) = Parse(cmds[1]);
            if (cmds.Count != 2 || verb != "teleport") return null;            // not teleport-only
            dests.Add((ArgInt(args, 1), ArgInt(args, 0)));
        }
        if (dests.Count < TeleportCollapseThreshold) return null;

        // The destinations are plain rooms (no per-room gate), so stack them as one
        // wrapped, comma-separated list of "name map/room" links — like the "Cast in
        // rooms" row — rather than a line per room. Hidden until the summary expands.
        var linkRuns = new List<MdbInline>();
        foreach ((int m, int r) in dests)
        {
            if (linkRuns.Count > 0) linkRuns.Add(new MdbInline(", "));
            linkRuns.Add(RoomLink(ctx, m, r, RoomLabel(ctx, m, r)));
        }
        var rooms = new[] { new SpellEffectNode { Runs = linkRuns } };

        string? common = ctx.TryRoomName(dests[0], out string n0) ? n0 : null;
        foreach ((int m, int r) in dests)
            if (!ctx.TryRoomName((m, r), out string nm) || nm != common) { common = null; break; }

        string count = dests.Count.ToString(CultureInfo.InvariantCulture);
        var summary = common is { Length: > 0 }
            ? new List<MdbInline> { new("→ "), RoomLink(ctx, dests[0].Map, dests[0].Room, common), new($" ({count} rooms)") }
            : new List<MdbInline> { new($"→ a random room ({count} destinations)") };
        return (summary, rooms);
    }

    // "name map/room" for a room, or bare "map/room" when the name is missing.
    private static string RoomLabel(Ctx ctx, int map, int room)
    {
        string mr = $"{map.ToString(CultureInfo.InvariantCulture)}/{room.ToString(CultureInfo.InvariantCulture)}";
        return ctx.TryRoomName((map, room), out string n) ? $"{n} {mr}" : mr;
    }

    // ----- link runs -----
    private static MdbInline MonsterLink(Ctx ctx, int number)
    {
        string name = number > 0 ? ctx.Cache.FindNameByNumber("Monsters", number) ?? $"monster #{number}" : "monster";
        return number > 0
            ? new MdbInline(name, new RelayCommand(() => AppServices.Current.OpenMonsterGameData(number)))
            : new MdbInline(name);
    }

    private static MdbInline SpellLink(Ctx ctx, int number)
    {
        string name = number > 0 ? ctx.Cache.FindNameByNumber("Spells", number) ?? $"spell #{number}" : "spell";
        return number > 0
            ? new MdbInline(name, new AsyncRelayCommand(() => AppServices.Current.OpenSpellRecordAsync(number)))
            : new MdbInline(name);
    }

    private static MdbInline RoomLink(Ctx ctx, int map, int room, string? name = null)
    {
        string label = name
            ?? (ctx.TryRoomName((map, room), out string n) ? n
                : $"{map.ToString(CultureInfo.InvariantCulture)}/{room.ToString(CultureInfo.InvariantCulture)}");
        if (map <= 0 || room <= 0) return new MdbInline(label);
        var key = new Game.Map.RoomKey(map, room);
        return new MdbInline(label, new RelayCommand(() => AppServices.Current.NavigateToRoom(key)));
    }

    private static string SpellName(Ctx ctx, int id) =>
        id > 0 ? ctx.Cache.FindNameByNumber("Spells", id) ?? $"spell #{id}" : "a spell";

    private static string MonsterName(Ctx ctx, int id) =>
        id > 0 ? ctx.Cache.FindNameByNumber("Monsters", id) ?? $"monster #{id}" : "a monster";

    private static string ItemName(Ctx ctx, string idText)
        => int.TryParse(idText, out int id) && id > 0
            ? ctx.Cache.FindNameByNumber("Items", id) ?? $"item #{id}"
            : idText;

    // ----- helpers -----
    private static void AddSep(List<MdbInline> runs) { if (runs.Count > 0) runs.Add(new MdbInline(", ")); }

    private static (string Verb, string[] Args) Parse(string cmd)
    {
        string[] tok = cmd.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return tok.Length == 0 ? (string.Empty, Array.Empty<string>()) : (tok[0].ToLowerInvariant(), tok[1..]);
    }

    private static bool IsThreshold(string cmd, out int value)
        => int.TryParse(cmd.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

    private static string Arg(string[] args, int i) => i < args.Length ? args[i] : string.Empty;
    private static int ArgInt(string[] args, int i) => i < args.Length && int.TryParse(args[i], out int v) ? v : 0;

    private static int ReadInt(GameRow row, string prop)
        => row.TryGetProperty(prop, out GameValue e) && e.ValueKind == JsonValueKind.Number
           && e.TryGetInt32(out int n) ? n : 0;
}
