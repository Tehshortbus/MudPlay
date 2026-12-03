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
    private readonly record struct Proof(IReadOnlyList<Claim> Claims, int? Next, int? Step);

    private readonly IReadOnlyList<QuestDraftLine> _draft;
    private readonly List<Proof> _lines = new();

    private QuestChecklistProofs(IReadOnlyList<QuestDraftLine> draft) => _draft = draft;

    // How many checkbox lines the checklist has.
    public int Count => _lines.Count;

    // The auto-draft itself: each line is its own proof.
    public static QuestChecklistProofs OfDraft(IReadOnlyList<QuestDraftLine> draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var proofs = new QuestChecklistProofs(draft);
        for (int i = 0; i < draft.Count; i++) proofs._lines.Add(new Proof(new[] { new Claim(i, -1) }, null, null));
        return proofs;
    }

    // A written checklist over the draft its quest would get.
    public static QuestChecklistProofs OfWritten(string written, IReadOnlyList<QuestDraftLine> draft)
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
        foreach ((bool checkable, string text) in QuestTextFormatter.ParseStepLines(written))
        {
            if (!checkable) continue;
            string label = Squeeze(text);
            List<string> quoted = QuestTextFormatter.SplitStepLinks(text).Select(s => s.Command).OfType<string>().Select(Squeeze).ToList();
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
            proofs._lines.Add(new Proof(claims, null, null));
            // A line that names two steps has got as far as the later one.
            int? step = claims.Where(c => c.Want < 0 && draft[c.Line].Fetches.Count == 0).Select(c => (int?)draft[c.Line].Order).Max();
            steps.Add(step);
            if (step is int given && given > reached) reached = given;
        }

        int? next = null, nextStep = null;
        for (int i = steps.Count - 1; i >= 0; i--)
        {
            if (proofs._lines[i].Claims.Count == 0)
            {
                proofs._lines[i] = new Proof(proofs._lines[i].Claims, next, nextStep);
                continue;
            }
            next = i;
            if (steps[i] is int step) nextStep = step;
        }
        return proofs;
    }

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
                    || (line.Step is int step && flagValue > 0 && step <= flagValue);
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
}
