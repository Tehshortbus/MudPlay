using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using MudPlay.Services;

namespace MudPlay.Game.Quests;

// The Called-From provenance walk over a set's TBInfo table: which monsters, rooms and spells
// a textblock hangs off, hopping up through the textblocks that call it. The quest flag index
// (who reaches a script line) reads provenance here. A deliberately small copy of the Called-From grammar ItemSourceIndex owns:
// unlike the item walk, a Spell root is reported (a flag set/checked by a cast is a real
// source), not dead-ended.
internal static class QuestCalledFrom
{
    // Provenance-walk safety cap — a Called-From chain is a small acyclic tree in practice, but
    // the visited-set plus this bound keeps a malformed cycle from spinning.
    internal const int MaxWalkSteps = 512;

    internal enum CfKind { Monster, Room, Spell, Textblock }
    internal readonly record struct TbRow(string? Action, string? CalledFrom);
    internal readonly record struct CalledFromRef(CfKind Kind, int Number, int Map, int Room);
    internal readonly record struct SourceRoot(QuestFlagSourceKind Kind, int Number, int Map, int Room);

    // Number → (Action, Called-From) so the walk can hop between blocks; a number the table
    // repeats keeps its last row.
    internal static Dictionary<int, TbRow> Rows(GameTable tbinfo)
    {
        Dictionary<int, TbRow> tb = new();
        foreach (GameRow el in tbinfo.Rows)
        {
            if (!el.TryGetProperty("Number", out GameValue numEl)
                || numEl.ValueKind != JsonValueKind.Number || !numEl.TryGetInt32(out int num))
                continue;
            tb[num] = new TbRow(ReadString(el, "Action"), ReadString(el, "Called From"));
        }
        return tb;
    }

    // Walk the block's Called-From graph upward, collecting the distinct monster / room / spell
    // roots. Textblock refs recurse. When nothing roots (an orphan or a textblock-only chain),
    // attribute to the originating block itself so the flag reference still surfaces.
    internal static List<SourceRoot> ResolveRoots(int startNumber, Dictionary<int, TbRow> tb)
    {
        List<SourceRoot> roots = new();
        if (!tb.TryGetValue(startNumber, out TbRow start)) return roots;

        HashSet<int> seenTb = new() { startNumber };
        Queue<TbRow> pending = new();
        pending.Enqueue(start);

        int steps = 0;
        while (pending.Count > 0 && steps++ < MaxWalkSteps)
        {
            TbRow block = pending.Dequeue();
            foreach (CalledFromRef r in ParseCalledFrom(block.CalledFrom))
            {
                switch (r.Kind)
                {
                    case CfKind.Monster:
                        AddRoot(roots, new SourceRoot(QuestFlagSourceKind.Monster, r.Number, 0, 0));
                        break;
                    case CfKind.Room:
                        AddRoot(roots, new SourceRoot(QuestFlagSourceKind.Room, 0, r.Map, r.Room));
                        break;
                    case CfKind.Spell:
                        AddRoot(roots, new SourceRoot(QuestFlagSourceKind.Spell, r.Number, 0, 0));
                        break;
                    case CfKind.Textblock:
                        if (r.Number > 0 && seenTb.Add(r.Number) && tb.TryGetValue(r.Number, out TbRow parent))
                            pending.Enqueue(parent);
                        break;
                }
            }
        }

        if (roots.Count == 0)
            roots.Add(new SourceRoot(QuestFlagSourceKind.Textblock, startNumber, 0, 0));
        return roots;
    }

    private static void AddRoot(List<SourceRoot> roots, SourceRoot root)
    {
        if (!roots.Contains(root)) roots.Add(root);
    }

    // Comma-separated provenance tokens: "Monster #61", "Room 7/1008", "Textblock #349",
    // "Textblock(rndm) #868", "Spell #559". Unknown / malformed tokens are skipped.
    // The Called-From without its last token when the data cut the list short: a list
    // longer than 250 characters is truncated mid-token and ends in `+`, so the token it
    // stops on (`Monster #221+` for `Monster #2210`) names nothing reliably.
    internal static string Intact(string? calledFrom)
    {
        string text = (calledFrom ?? string.Empty).Replace("\0", string.Empty).Trim();
        if (!text.EndsWith('+')) return text;
        int comma = text.LastIndexOf(',');
        return comma < 0 ? string.Empty : text[..comma];
    }

    internal static IEnumerable<CalledFromRef> ParseCalledFrom(string? calledFrom)
    {
        string intact = Intact(calledFrom);
        if (intact.Length == 0) yield break;
        foreach (string raw in intact.Split(','))
        {
            string part = raw.Trim();
            if (part.Length == 0) continue;

            if (part.StartsWith("Monster", StringComparison.OrdinalIgnoreCase))
            {
                int n = IntAfterHash(part);
                if (n > 0) yield return new CalledFromRef(CfKind.Monster, n, 0, 0);
            }
            else if (part.StartsWith("Room", StringComparison.OrdinalIgnoreCase))
            {
                if (TryRoom(part, out int map, out int room))
                    yield return new CalledFromRef(CfKind.Room, 0, map, room);
            }
            else if (part.StartsWith("Textblock", StringComparison.OrdinalIgnoreCase))
            {
                int n = IntAfterHash(part);
                if (n > 0) yield return new CalledFromRef(CfKind.Textblock, n, 0, 0);
            }
            else if (part.StartsWith("Spell", StringComparison.OrdinalIgnoreCase))
            {
                int n = IntAfterHash(part);
                if (n > 0) yield return new CalledFromRef(CfKind.Spell, n, 0, 0);
            }
        }
    }

    internal static string? ReadString(GameRow row, string property)
        => row.TryGetProperty(property, out GameValue el) && el.ValueKind == JsonValueKind.String
            ? el.GetString()
            : null;

    private static int IntAfterHash(string s)
    {
        int hash = s.IndexOf('#');
        return hash < 0 ? 0 : LeadingInt(s[(hash + 1)..]);
    }

    private static bool TryRoom(string s, out int map, out int room)
    {
        map = 0; room = 0;
        int slash = s.IndexOf('/');
        if (slash < 0) return false;
        map = TrailingInt(s[..slash]);
        room = LeadingInt(s[(slash + 1)..]);
        return map > 0 && room > 0;
    }

    private static int LeadingInt(string s)
    {
        int i = 0;
        while (i < s.Length && s[i] == ' ') i++;
        int start = i;
        while (i < s.Length && s[i] is >= '0' and <= '9') i++;
        return i > start
            && int.TryParse(s.AsSpan(start, i - start), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)
            ? n : 0;
    }

    private static int TrailingInt(string s)
    {
        int i = s.Length;
        while (i > 0 && s[i - 1] == ' ') i--;
        int end = i;
        while (i > 0 && s[i - 1] is >= '0' and <= '9') i--;
        return end > i
            && int.TryParse(s.AsSpan(i, end - i), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)
            ? n : 0;
    }
}
