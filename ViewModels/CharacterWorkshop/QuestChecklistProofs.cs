using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MudPlay.ViewModels.CharacterWorkshop;

// What proves each checkbox line of a quest's checklist done, worked out once from the
// checklist's text and asked again whenever the quest's flag or the pack changes.
//
// A drafted line is done when the flag has reached its give-step. A gather line moves no
// flag (the kill that hands over what a hand-in takes), so it is also done while the pack
// holds what it brings, as many as the step it fetches for takes, or a fetch that took
// those in trade is done. That is what a quest run goes by when it moves on from a
// fetch, or skips one whose item is already held.
//
// A written checklist (a shipped guide, or the user's own) has no give-steps of its own,
// so each line stands for the drafted line it names: a quoted command the data lists for
// the step, in any of its wordings or as a player shortens it (Shortens), or a kill of
// the same monster. A line with no command that names neither stands for the fetch of an
// item it names: a gather line's, or what a step wants on hand ("collect 10 elf-heads"
// for the hand-in that takes ten), done while the pack holds that many.
//
// A guide runs in the quest's order, so a line names a step only at or past the value
// the lines above it have reached, and a step the draft lists at several values is taken
// in that order; a name that would point back is a helper used again (`ask jorah
// transport`) or another NPC's keyword, and names nothing here. A fetch is often written
// well ahead of the step it is for ("obtain dwarven ale", bought long before it is asked
// for), so it says nothing of how far the guide has got, and an item names only a step
// still to come.
//
// A line that names nothing is preparation for the next line that does. It is done when
// that one is, once every step before that one's is done: the pack alone never ticks a
// line that may be an earlier step in the guide's own words. It is also done when the
// flag reaches the next step the guide names. A line after the last one named is never
// proven.
//
// Such a line often gets what opens the way to a step, which the quest's own lines never
// mention: "kill dark bishop (cross key)", "`put keys in slot` (dark temple key)",
// "obtain darkwood ring{s}". It names an item of the game data in one of two ways (a
// bracket that holds nothing but item names, or an acquiring verb in a line with no
// command), and is done while the pack holds that item, or holds what a hand-over made
// of it: the Dark Temple's device takes the three keys for its one.
internal sealed partial class QuestChecklistProofs
{
    // What a checkbox line stands for: a drafted line, or, with Want at 0 or more, the
    // fetch of that one of its Needs.
    private readonly record struct Claim(int Line, int Want);

    private const string KillOf = "kill ";
    private const string ItemOf = "item ";

    // A checkbox line: what it stands for, and for one that stands for nothing the next
    // line down that does (Next) and the give-step of the next one down that names a step
    // that moves the flag (Step); null when none follows.
    //
    // Brings is what a line with no claim gets that the draft doesn't know: each item and
    // how many (WayItems).
    private readonly record struct Proof(IReadOnlyList<Claim> Claims, int? Next, int? Step, IReadOnlyList<(int Item, int Count)> Brings);

    private static readonly IReadOnlyList<(int Item, int Count)> BringsNothing = Array.Empty<(int, int)>();

    private readonly IReadOnlyList<QuestDraftLine> _draft;
    private readonly List<Proof> _lines = new();
    // An item a line brings → the items a line of the same guide brings that a hand-over
    // makes of it.
    private readonly Dictionary<int, List<int>> _madeInto = new();

    private QuestChecklistProofs(IReadOnlyList<QuestDraftLine> draft) => _draft = draft;

    // How many checkbox lines the checklist has.
    public int Count => _lines.Count;

    // The waits a written guide puts ahead of a step ("-----wait 10 minutes or go die in
    // arena-----" before `ask morukai return`), by the value of the step the next line
    // naming one stands for. Something the game data doesn't show holds that step back
    // (Morukai's unseen spell), and only the guide says how long.
    public IReadOnlyDictionary<int, TimeSpan> Waits => _waits;
    private readonly Dictionary<int, TimeSpan> _waits = new();

    // "wait 10 minutes", "wait 1 hour", "wait 30 secs": a wait the guide asks for.
    private static TimeSpan? WaitOf(string text)
    {
        Match m = Wait().Match(text);
        if (!m.Success || !int.TryParse(m.Groups["n"].Value, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out int n) || n <= 0) return null;
        return char.ToLowerInvariant(m.Groups["unit"].Value[0]) switch
        {
            'h' => TimeSpan.FromHours(n),
            's' => TimeSpan.FromSeconds(n),
            _ => TimeSpan.FromMinutes(n),
        };
    }

    // The auto-draft itself: each line is its own proof.
    public static QuestChecklistProofs OfDraft(IReadOnlyList<QuestDraftLine> draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var proofs = new QuestChecklistProofs(draft);
        for (int i = 0; i < draft.Count; i++) proofs._lines.Add(new Proof(new[] { new Claim(i, -1) }, null, null, BringsNothing));
        return proofs;
    }

    // The checkbox lines that get something the draft doesn't know (Proof.Brings).
    public IReadOnlyList<int> WayLines => Enumerable.Range(0, _lines.Count).Where(i => _lines[i].Brings.Count > 0).ToList();

    // A written checklist over the draft its quest would get. itemNamed gives the game
    // data's item of a name, and takenFor the items a hand-over that gives an item takes
    // for it; without them no line is read for an item the draft doesn't know.
    public static QuestChecklistProofs OfWritten(string written, IReadOnlyList<QuestDraftLine> draft,
        Func<string, int?>? itemNamed = null, Func<int, IReadOnlyCollection<int>>? takenFor = null)
    {
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(draft);
        var proofs = new QuestChecklistProofs(draft);

        // Each drafted line by what a guide would call it.
        var named = new Dictionary<string, List<Claim>>(StringComparer.OrdinalIgnoreCase);
        List<string> commands = new(), monsters = new(), items = new();
        void Know(string key, Claim claim, List<string> kind)
        {
            if (!named.TryGetValue(key, out List<Claim>? claims))
            {
                named[key] = claims = new List<Claim>();
                kind.Add(key);
            }
            claims.Add(claim);
        }
        for (int i = 0; i < draft.Count; i++)
        {
            foreach (string command in draft[i].Commands
                         .Concat(QuestTextFormatter.SplitStepLinks(draft[i].Line).Select(s => s.Command).OfType<string>())
                         .Select(Squeeze).Distinct(StringComparer.OrdinalIgnoreCase))
                Know(command, new Claim(i, -1), commands);
            foreach (string name in DraftKill().Match(draft[i].Line).Groups["names"].Value.Split(" or ", StringSplitOptions.RemoveEmptyEntries))
                if (Squeeze(name) is { Length: > 0 } monster) Know(KillOf + monster, new Claim(i, -1), monsters);
            foreach ((_, string name, _) in draft[i].Fetches) Know(ItemOf + Squeeze(name), new Claim(i, -1), items);
            for (int want = 0; want < draft[i].Needs.Count; want++)
                Know(ItemOf + Squeeze(draft[i].Needs[want].Name), new Claim(i, want), items);
        }

        var used = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        // The highest give-step a line of the guide has named so far: a step that moves
        // the flag, not a fetch for one.
        int reached = int.MinValue;
        // Per checkbox line, the give-step it names that way (null: a fetch, or nothing).
        var steps = new List<int?>();
        // A wait the guide wrote and no step named since has taken up.
        TimeSpan? waiting = null;
        foreach ((bool checkable, string text) in QuestTextFormatter.ParseStepLines(written))
        {
            List<string> quoted = QuestTextFormatter.SplitStepLinks(text).Select(s => s.Command).OfType<string>().Select(Squeeze).ToList();
            if (quoted.Count == 0 && WaitOf(text) is { } wait)
                waiting = waiting is { } before && before > wait ? before : wait;
            if (!checkable) continue;
            string label = Squeeze(text);
            List<string> keys = quoted.SelectMany(c => named.ContainsKey(c) ? new[] { c } : commands.Where(d => Shortens(c, d))).ToList();
            if (KillWord().IsMatch(label)) keys.AddRange(monsters.Where(m => HasWords(label, m[KillOf.Length..], plural: false)));
            bool byItem = keys.Count == 0 && quoted.Count == 0;
            if (byItem) keys.AddRange(items.Where(i => HasWords(label, i[ItemOf.Length..], plural: true)));

            var claims = new List<Claim>();
            foreach (string key in keys.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                // The first of the name's lines no earlier guide line has been given: at or
                // past where the guide has got to, and for an item past it.
                int after = used.TryGetValue(key, out int last) ? last : int.MinValue;
                if (named[key].Where(c => draft[c.Line].Order > after && (byItem ? draft[c.Line].Order > reached : draft[c.Line].Order >= reached))
                        .OrderBy(c => draft[c.Line].Order).Cast<Claim?>().FirstOrDefault() is not { } claim) continue;
                used[key] = draft[claim.Line].Order;
                if (!claims.Contains(claim)) claims.Add(claim);
            }
            proofs._lines.Add(new Proof(claims, null, null,
                claims.Count == 0 && itemNamed is not null ? WayItems(text, quoted.Count > 0, itemNamed) : BringsNothing));
            // A line that names two steps has got as far as the later one.
            int? step = claims.Where(c => c.Want < 0 && draft[c.Line].Fetches.Count == 0).Select(c => (int?)draft[c.Line].Order).Max();
            steps.Add(step);
            if (step is int given && given > reached) reached = given;
            if (step is int held && waiting is { } pending)
            {
                proofs._waits[held] = pending;
                waiting = null;
            }
        }

        int? next = null, nextStep = null;
        for (int i = steps.Count - 1; i >= 0; i--)
        {
            if (proofs._lines[i].Claims.Count == 0)
            {
                proofs._lines[i] = proofs._lines[i] with { Next = next, Step = nextStep };
                continue;
            }
            next = i;
            if (steps[i] is int step) nextStep = step;
        }

        if (takenFor is not null)
        {
            HashSet<int> brought = proofs._lines.SelectMany(l => l.Brings).Select(b => b.Item).ToHashSet();
            foreach (int made in brought)
                foreach (int taken in takenFor(made).Where(t => t != made && brought.Contains(t)))
                {
                    if (!proofs._madeInto.TryGetValue(taken, out List<int>? into)) proofs._madeInto[taken] = into = new List<int>();
                    if (!into.Contains(made)) into.Add(made);
                }
        }
        return proofs;
    }

    // What a line with no claim gets, by the game data's own item names. A bracket that
    // holds nothing but item names says what the line yields ("(cross key)", "(get jade
    // amulet, black potion)"); one that holds anything else is a note ("(if alive)",
    // "(must have all 3 keys)"). A line with no command may also say it with a verb
    // ("obtain darkwood ring{s}", "collect 50 black diamonds"). A command's own words
    // name nothing: `use dark temple key e` is not done by holding the key.
    private static IReadOnlyList<(int Item, int Count)> WayItems(string text, bool hasCommand, Func<string, int?> itemNamed)
    {
        var brings = new List<(int Item, int Count)>();
        void Bring(int item, int count)
        {
            if (!brings.Exists(b => b.Item == item)) brings.Add((item, count));
        }
        string prose = Quoted().Replace(text, " ");
        foreach (Match bracket in Bracket().Matches(prose))
        {
            string inside = Squeeze(bracket.Groups["in"].Value);
            if (inside.StartsWith("get ", StringComparison.OrdinalIgnoreCase)) inside = inside[4..];
            List<int?> items = ListJoin().Split(inside).Select(Squeeze).Where(part => part.Length > 0)
                .Select(part => ItemOfName(part, itemNamed)).ToList();
            if (items.Count > 0 && items.All(i => i is not null))
                foreach (int? item in items) Bring(item!.Value, 1);
        }
        if (hasCommand) return brings;
        foreach (Match got in Acquire().Matches(Bracket().Replace(prose, " ")))
        {
            string[] words = Word().Matches(got.Groups["what"].Value).Select(m => m.Value).ToArray();
            for (int n = Math.Min(MaxItemWords, words.Length); n >= 1; n--)
            {
                if (ItemOfName(string.Join(' ', words, 0, n), itemNamed) is not int item) continue;
                Bring(item, got.Groups["count"].Success
                    && int.TryParse(got.Groups["count"].Value, System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture, out int count) && count > 0 ? count : 1);
                break;
            }
        }
        return brings;
    }

    private const int MaxItemWords = 5;

    // The item of a name as a guide writes it: the name itself, or its plural.
    private static int? ItemOfName(string name, Func<string, int?> itemNamed) =>
        name.Length == 0 || name.All(char.IsDigit) ? null
            : itemNamed(name) ?? (name.Length > 1 && name[^1] is 's' or 'S' ? itemNamed(name[..^1]) : null);

    // The checkbox lines proven done with the flag at flagValue (0: read, the quest not
    // begun, which proves no step) and, when the pack is known, held saying how many of
    // an item the character holds.
    public IReadOnlySet<int> Proven(int flagValue, Func<int, int>? held)
    {
        var fetched = new Dictionary<int, bool>();
        var proven = new HashSet<int>();
        // From the last line up: a line that names nothing asks after one below it.
        for (int i = _lines.Count - 1; i >= 0; i--)
        {
            Proof line = _lines[i];
            bool done = line.Claims.Count > 0
                ? line.Claims.All(c => Stands(c, flagValue, held, fetched))
                : (line.Next is int next && proven.Contains(next) && _lines[next].Claims.All(c => InTurn(c, flagValue)))
                    || (line.Step is int step && flagValue > 0 && step <= flagValue)
                    || (line.Brings.Count > 0 && held is not null && line.Brings.All(b => Got(b.Item, b.Count, held, 0)));
            if (done) proven.Add(i);
        }
        return proven;
    }

    private bool Stands(Claim claim, int flag, Func<int, int>? held, Dictionary<int, bool> fetched)
    {
        QuestDraftLine line = _draft[claim.Line];
        if (flag > 0 && line.Order <= flag) return true;
        if (held is null) return false;
        return claim.Want >= 0 ? Holds(line.Needs[claim.Want], held) : Fetched(claim.Line, held, fetched);
    }

    // What a line brings is in the pack, or what a hand-over made of it is: got, and
    // spent on the way.
    private bool Got(int item, int count, Func<int, int> held, int depth) =>
        held(item) >= count
        || (depth < 3 && _madeInto.TryGetValue(item, out List<int>? into) && into.Exists(made => Got(made, 1, held, depth + 1)));

    // Whether every step before the one a line stands for is done.
    private bool InTurn(Claim claim, int flag) => !_draft.Any(l => l.Order < _draft[claim.Line].Order && l.Order > flag);

    // A gather line's fetch is done: each item it brings is held, or was handed over for
    // what another fetch of the same step brought, that one done.
    private bool Fetched(int line, Func<int, int> held, Dictionary<int, bool> known)
    {
        if (known.TryGetValue(line, out bool answer)) return answer;
        // Asked of itself through a trade both ways round: not done by that.
        known[line] = false;
        QuestDraftLine fetch = _draft[line];
        return known[line] = fetch.Fetches.Count > 0 && fetch.Fetches.All(brought => Holds(brought, held)
            || Enumerable.Range(0, _draft.Count).Any(other => other != line && _draft[other].Order == fetch.Order
                && _draft[other].Takes.Contains(brought.Item) && Fetched(other, held, known)));
    }

    // A count of 0 isn't known, so the pack can't show it met.
    private static bool Holds((int Item, string Name, int Count) want, Func<int, int> held) =>
        want.Count > 0 && held(want.Item) >= want.Count;

    // Whether a guide's command is the drafted one as a player types it short: the same
    // verb, then each word of the guide's begins a word of the draft's, in order, down
    // to the draft's last word (the keyword an `ask` ends in). `ask annora head` is
    // `ask chancellor annora head`. Words the guide adds past the keyword are let be
    // once it has named two of the draft's words, the NPC and the keyword:
    // `ask grey code word` is `ask the grey lord code`, but `ask balthazar reconcile`
    // is not `ask enigma lord balthazar`.
    private static bool Shortens(string guide, string draft)
    {
        string[] g = guide.Split(' '), d = draft.Split(' ');
        if (g.Length < 2 || d.Length < 2 || !g[0].Equals(d[0], StringComparison.OrdinalIgnoreCase)) return false;
        int at = 1;
        for (int i = 1; i < g.Length; i++)
        {
            int found = Array.FindIndex(d, at, w => w.StartsWith(g[i], StringComparison.OrdinalIgnoreCase));
            if (found < 0) return i > 2 && at == d.Length;
            at = found + 1;
        }
        return at == d.Length;
    }

    // Whether a label holds a name as whole words ("orc" is not in "sorcerer"); an item's
    // may have an s after it ("elf-heads").
    private static bool HasWords(string label, string name, bool plural)
    {
        // An item or monster the data names with nothing is in no label (and an empty
        // search would walk off the label's end).
        if (name.Length == 0) return false;
        for (int at = label.IndexOf(name, StringComparison.OrdinalIgnoreCase); at >= 0;
             at = label.IndexOf(name, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            int end = at + name.Length;
            if (plural && end < label.Length && label[end] is 's' or 'S') end++;
            if ((at == 0 || !char.IsLetterOrDigit(label[at - 1])) && (end == label.Length || !char.IsLetterOrDigit(label[end])))
                return true;
        }
        return false;
    }

    // One space between words, none round them: a guide's spacing isn't the draft's.
    private static string Squeeze(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // The monsters a drafted line kills, as QuestTextFormatter.StepOrNull writes them:
    // "kill a or b (drop)".
    [GeneratedRegex(@"\bkill (?<names>[^()`]+)")]
    private static partial Regex DraftKill();

    [GeneratedRegex(@"\bkill\b", RegexOptions.IgnoreCase)]
    private static partial Regex KillWord();

    [GeneratedRegex(@"`[^`]*`")]
    private static partial Regex Quoted();

    [GeneratedRegex(@"\((?<in>[^()]*)\)")]
    private static partial Regex Bracket();

    [GeneratedRegex(@"\s*,\s*|\s+and\s+", RegexOptions.IgnoreCase)]
    private static partial Regex ListJoin();

    // "obtain darkwood ring", "Collect 50 black diamonds", "buy a waterskin".
    [GeneratedRegex(@"\b(?:obtain|collect|gather|get|buy|purchase|acquire|grab|bring|find|farm|loot)\s+(?:(?:(?<count>\d+)|an?|the|some)\s+)?(?<what>[A-Za-z][^,;.(){}`]*)",
        RegexOptions.IgnoreCase)]
    private static partial Regex Acquire();

    [GeneratedRegex(@"[A-Za-z0-9'\-]+")]
    private static partial Regex Word();

    [GeneratedRegex(@"\bwait\s+(?:for\s+)?(?:about\s+)?(?<n>\d+)\s*(?<unit>minutes?|mins?|hours?|hrs?|seconds?|secs?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Wait();
}
