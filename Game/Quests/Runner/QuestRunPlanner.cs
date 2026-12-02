using System.Globalization;
using System.Text.RegularExpressions;
using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.Game.Quests.Runner;

// Turns the quest graph's drafted steps (QuestStepGraph.Build, the structured records
// behind the journal) into the steps a quest run carries out. It never reads the
// journal's checklist text or the user's guide edits: what the run does has to be what
// the game data says sets the flag.
//
// A step is resolved to something a run can set off — a room command in its room, an
// `ask` of an NPC in the NPC's room, a kill of a placed monster — or to Unsupported with
// the reason, and the run pauses there rather than guess. Two lines that land the flag
// on the same value are alternatives: lines that agree on what to do and what they need
// merge (the same command in several rooms, two records of one boss); lines that don't
// are ambiguous. Before that, each line's own gates (QuestStep.Script) leave out the
// lines that aren't this character's way to the value: another class's or race's line,
// and a line that checks another quest's flag (an alignment pledge copying the other
// chain's progress) when one that doesn't lands on the same value.
public static partial class QuestRunPlanner
{
    // classId / raceId: the character's, or null when not known (no line is left out for it).
    public static QuestRunPlan Build(
        GameDataCache cache,
        CrawledQuest quest,
        string questName,
        int? completeValue,
        Func<int, IReadOnlyList<RoomKey>> monsterRooms,
        int? classId = null,
        int? raceId = null)
    {
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(quest);
        ArgumentNullException.ThrowIfNull(monsterRooms);

        Dictionary<int, IReadOnlyList<QuestItemSource>> noGives = new();
        // A value ladder's steps are every line that checks or moves the flag, ordered by
        // the value each lands on, so lines that only gate on a value sit among the steps.
        if (quest.ProgressByValue)
            return new(quest.Flag, quest.Step, questName, completeValue ?? 0, 0, Array.Empty<QuestRunStep>(), noGives,
                "the quest climbs by adding to its flag, and a run only follows quests whose steps set it");
        if (completeValue is not int complete || complete <= 0)
            return new(quest.Flag, quest.Step, questName, 0, 0, Array.Empty<QuestRunStep>(), noGives,
                "the quest has no complete value to run to (set one in Edit Quests)");

        IReadOnlyList<QuestStep> drafted = QuestStepGraph.Build(cache, quest.Flag);
        int floor = FirstValueOf(quest);
        List<QuestRunStep> steps = drafted
            .Where(s => !s.Gathers && s.Order > floor && s.Order <= complete)
            .GroupBy(s => s.Order)
            .OrderBy(g => g.Key)
            .Select(g => Merge(g.Key, OneWordingPerScript(ThisCharactersLines(g.ToList(), quest.Flag, classId, raceId))
                .Select(s => Resolve(cache, s, monsterRooms)).ToList()))
            .ToList();

        Dictionary<int, IReadOnlyList<QuestItemSource>> gives = new();
        foreach (QuestStep gather in drafted.Where(s => s.Gathers))
            foreach (QuestItemSource source in GiveSources(cache, gather, monsterRooms)
                         .Concat(KillSources(cache, gather, quest.Flag, monsterRooms, classId, raceId)))
            {
                if (!gives.TryGetValue(source.ItemId, out IReadOnlyList<QuestItemSource>? list))
                    gives[source.ItemId] = list = new List<QuestItemSource>();
                if (!list.Contains(source)) ((List<QuestItemSource>)list).Add(source);
            }

        return new(quest.Flag, quest.Step, questName, complete, floor, steps, gives,
            steps.Count == 0
                ? string.Create(CultureInfo.InvariantCulture, $"the quest graph has no step that sets flag {quest.Flag}")
                : null);
    }

    // The flag value a tier's own steps start above: a later tier of a give-step ladder
    // opens once the tier before it has handed in, which sets its first value.
    public static int FirstValueOf(CrawledQuest quest)
    {
        ArgumentNullException.ThrowIfNull(quest);
        return quest.BandOrdinal > 1 ? quest.StepRangeStart : 0;
    }

    // The step after a fresh flag value: the first whose value is above it.
    public static QuestRunNext Next(QuestRunPlan plan, int stage)
    {
        ArgumentNullException.ThrowIfNull(plan);
        foreach (QuestRunStep step in plan.Steps)
        {
            if (step.SetsValue <= stage) continue;
            return step.Kind == QuestRunStepKind.Unsupported
                ? new QuestRunNext(null, step.Text)
                : new QuestRunNext(step, null);
        }
        return new QuestRunNext(null, string.Create(CultureInfo.InvariantCulture,
            $"no step of the quest's script moves flag {plan.Flag} past {stage} (it completes at {plan.CompleteValue})"));
    }

    // Board, bounty and ledger verbs are only mirrored into the exported game data for
    // the map editors; typed live they do nothing, and a run must never take one for a
    // step or a source.
    public static bool IsMirrorCommand(string command)
    {
        ArgumentNullException.ThrowIfNull(command);
        string c = command.Trim().ToLowerInvariant();
        string first = c.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
        if (first is "hunt" or "bounty" or "claim" or "quest") return true;
        if (c.StartsWith("read board", StringComparison.Ordinal)) return true;
        if (first != "ask") return false;
        // `ask <giver> daily|weekly|<task>` and the rift guide's `rift N to M` keywords.
        string[] words = c.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string last = words.Length > 0 ? words[^1] : string.Empty;
        return last is "daily" or "weekly" || (words.Length >= 3 && Array.IndexOf(words, "rift", 2) >= 0);
    }

    private static QuestRunStep Resolve(GameDataCache cache, QuestStep s, Func<int, IReadOnlyList<RoomKey>> monsterRooms)
    {
        int[] needs = s.RequiredItems.Concat(s.TurnInItems).Distinct().ToArray();
        QuestRunStep Make(QuestRunStepKind kind, string? command, IReadOnlyList<RoomKey> rooms, IReadOnlyList<int> monsters)
            => new(s.Order, kind, StepText(cache, kind, command, rooms, monsters, s.TurnInItems), command, rooms, monsters,
                needs, s.TurnInItems, s.GrantedItems);
        QuestRunStep Unsupported(string why)
            => new(s.Order, QuestRunStepKind.Unsupported, CannotRun(s.Order, why), s.Command, Array.Empty<RoomKey>(),
                Array.Empty<int>(), needs, s.TurnInItems, s.GrantedItems, why);

        string? command = string.IsNullOrWhiteSpace(s.Command) ? null : s.Command.Trim();
        if (command is not null)
        {
            if (IsMirrorCommand(command))
                return Unsupported($"`{command}` is an export-only mirror keyword that does nothing live");
            if (MonsterRef(s.Location) is int npc && command.StartsWith("ask ", StringComparison.OrdinalIgnoreCase))
            {
                IReadOnlyList<RoomKey> npcRooms = monsterRooms(npc);
                return npcRooms.Count == 0
                    ? Unsupported(string.Create(CultureInfo.InvariantCulture, $"no known room for monster #{npc}, who `{command}` asks"))
                    : Make(QuestRunStepKind.Ask, command, npcRooms, new[] { npc });
            }
            IReadOnlyList<RoomKey> rooms = RoomRefs(s.Location);
            return rooms.Count == 0
                ? Unsupported($"no room traced for `{command}` (called from {s.Location ?? "nothing"})")
                : Make(QuestRunStepKind.RoomCommand, command, rooms, Array.Empty<int>());
        }

        List<int> killers = KillTargets(cache, s);
        if (killers.Count > 0)
        {
            RoomKey[] rooms = killers.SelectMany(monsterRooms).Distinct().ToArray();
            return rooms.Length == 0
                ? Unsupported($"no known room for the kill of monster {string.Join("/", killers)}")
                : Make(QuestRunStepKind.Kill, null, rooms, killers);
        }

        if (MonsterRef(s.Location) is int monster)
            return Unsupported(string.Create(CultureInfo.InvariantCulture,
                $"runs off monster #{monster} with nothing to type: a keyword the NPC shows by itself"));
        if (s.TurnInItems.Count > 0) return Unsupported("a hand-in with no traced command");
        if (s.GrantedItems.Count > 0) return Unsupported("an item hand-over with no traced command");
        return Unsupported("a flag move with nothing traced that sets it off");
    }

    // The lines landing on one value that are this character's way there. A line with no
    // script (an older data shape) is always kept; if the gates would leave none, all
    // stay, and Merge says what differs.
    private static List<QuestStep> ThisCharactersLines(List<QuestStep> lines, int flag, int? classId, int? raceId)
    {
        if (lines.Count < 2) return lines;
        List<(QuestStep Step, QuestScriptLine? Line)> parsed = lines
            .Select(s => (s, s.Script is { Length: > 0 } script ? QuestScriptLine.Parse(script) : null))
            .ToList();
        List<(QuestStep Step, QuestScriptLine? Line)> mine = parsed.Where(p => p.Line is not { } l
            || ((classId is not int c || l.Classes.Count == 0 || l.Classes.Contains(c))
                && (raceId is not int r || l.Races.Count == 0 || l.Races.Contains(r)))).ToList();
        if (mine.Count == 0) return lines;
        if (mine.Any(p => p.Line is not { } l || !ChecksAnotherFlag(l, flag)))
            mine = mine.Where(p => p.Line is not { } l || !ChecksAnotherFlag(l, flag)).ToList();
        return mine.Select(p => p.Step).ToList();
    }

    // A room lists several wordings for one script ("pray", "pray at shrine", "pray to
    // shrine"): lines in the same place whose steps after the typed words are the same
    // run the same script, so any wording will do. Each such group takes one wording —
    // one they all share when there is one, so lines that differ only in their checks
    // then read as one command (Merge) — and a real choice between scripts stays two.
    private static List<QuestStep> OneWordingPerScript(List<QuestStep> lines)
    {
        if (lines.Count < 2) return lines;
        static string? Body(QuestStep s) =>
            s.Command is { } c && s.Script is { } script && script.StartsWith(c, StringComparison.OrdinalIgnoreCase)
                ? script[c.Length..].TrimStart(':', ' ') : null;

        var groups = lines.Where(s => Body(s) is not null)
            .GroupBy(s => (Body(s)!, s.Location ?? string.Empty))
            .Select(g => g.Select(s => s.Command!).Distinct(StringComparer.OrdinalIgnoreCase).ToList())
            .ToList();
        if (groups.Count == 0 || groups.All(g => g.Count == 1)) return lines;

        string? shared = groups[0].FirstOrDefault(w => groups.All(g => g.Contains(w, StringComparer.OrdinalIgnoreCase)));
        return lines.Select(s =>
        {
            if (Body(s) is null) return s;
            List<string> wordings = groups.First(g => g.Contains(s.Command!, StringComparer.OrdinalIgnoreCase));
            string wording = shared ?? wordings[0];
            return string.Equals(wording, s.Command, StringComparison.OrdinalIgnoreCase) ? s : s with { Command = wording };
        }).ToList();
    }

    // The line asks for progress on another flag (checkability / testability). Not
    // holding another flag (failability) is the alignment chains' exclusivity, which
    // every line of a chain carries.
    private static bool ChecksAnotherFlag(QuestScriptLine line, int flag) =>
        line.Steps.Any(st => st.Verb is "checkability" or "testability" && st.Int(0) is int other && other != flag);

    // The monsters whose death runs a command-less step: its death-spell chain and the
    // engine's kill hooks.
    private static List<int> KillTargets(GameDataCache cache, QuestStep s) => QuestKillTargets.Of(cache, s);

    private static QuestRunStep Merge(int value, List<QuestRunStep> alternatives)
    {
        List<QuestRunStep> runnable = alternatives.Where(a => a.Kind != QuestRunStepKind.Unsupported).ToList();
        if (runnable.Count == 0)
        {
            string reasons = string.Join("; ", alternatives.Select(a => a.Unsupported).Distinct());
            return alternatives[0] with { Unsupported = reasons, Text = CannotRun(value, reasons) };
        }

        QuestRunStep first = runnable[0];
        bool sameAction = runnable.All(a =>
            a.Kind == first.Kind && string.Equals(a.Command, first.Command, StringComparison.OrdinalIgnoreCase));
        if (!sameAction)
        {
            string why = string.Create(CultureInfo.InvariantCulture,
                $"ambiguous: {runnable.Count} different lines set flag value {value} ({string.Join(" | ", runnable.Select(a => a.Text))})");
            return new QuestRunStep(value, QuestRunStepKind.Unsupported, CannotRun(value, why), null, Array.Empty<RoomKey>(),
                Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(), why);
        }

        if (runnable.Count == 1) return first;
        RoomKey[] rooms = runnable.SelectMany(a => a.Rooms).Distinct().ToArray();
        int[] monsters = runnable.SelectMany(a => a.Monsters).Distinct().ToArray();
        QuestRunStep merged = first with
        {
            Rooms = rooms,
            Monsters = monsters,
            GivesItems = runnable.SelectMany(a => a.GivesItems).Distinct().ToArray(),
            Text = MergedText(first, rooms),
        };

        // The same command, lines that want different items: the game runs the first
        // whose checks pass, and every one lands on this value.
        List<int[]> sets = runnable.Select(a => a.NeedsItems.Order().ToArray())
            .DistinctBy(set => string.Join(',', set)).ToList();
        if (sets.Count == 1 && runnable.All(a => a.TakesItems.Order().SequenceEqual(first.TakesItems.Order())))
            return merged;
        int[] smallest = sets.MinBy(set => set.Length)!;
        int[] takes = runnable.SelectMany(a => a.TakesItems).Distinct().ToArray();
        return merged with
        {
            NeedsItems = smallest,
            TakesItems = takes,
            NeedsOneOf = sets,
            Text = string.Create(CultureInfo.InvariantCulture,
                $"{merged.Text} (any of {sets.Count} item sets{(takes.Length > 0 ? ", may take " + string.Join("/", takes) : string.Empty)})"),
        };
    }

    // ----- Plain words ------------------------------------------------------

    // "kill fire giant king (12/345)", "hand over 1 orc head: ask chancellor annora head (1/5)",
    // "sit throne (1/2)".
    private static string StepText(GameDataCache cache, QuestRunStepKind kind, string? command,
        IReadOnlyList<RoomKey> rooms, IReadOnlyList<int> monsters, IReadOnlyList<int> takes)
    {
        string what = kind == QuestRunStepKind.Kill
            ? "kill " + string.Join(" or ", monsters.Select(m => MonsterName(cache, m)).Distinct())
            : command ?? string.Empty;
        string handIn = takes.Count == 0 ? string.Empty
            : "hand over " + string.Join(", ", takes.Select(i => "1 " + ItemName(cache, i))) + ": ";
        return handIn + what + RoomsText(rooms);
    }

    private static string MergedText(QuestRunStep first, IReadOnlyList<RoomKey> rooms)
    {
        int paren = first.Text.LastIndexOf(" (", StringComparison.Ordinal);
        string head = paren > 0 ? first.Text[..paren] : first.Text;
        return head + RoomsText(rooms);
    }

    private static string RoomsText(IReadOnlyList<RoomKey> rooms) => rooms.Count switch
    {
        0 => string.Empty,
        1 => $" ({rooms[0]})",
        _ => string.Create(CultureInfo.InvariantCulture, $" ({rooms[0]} or {rooms.Count - 1} other room(s))"),
    };

    private static string CannotRun(int value, string why) =>
        string.Create(CultureInfo.InvariantCulture, $"step to {value} can't be run: {why}");

    private static string MonsterName(GameDataCache cache, int id) =>
        cache.FindNameByNumber("Monsters", id)?.ToLowerInvariant()
        ?? string.Create(CultureInfo.InvariantCulture, $"monster #{id}");

    private static string ItemName(GameDataCache cache, int id) =>
        cache.FindNameByNumber("Items", id) ?? string.Create(CultureInfo.InvariantCulture, $"item #{id}");

    // A line of the quest's own script that hands over an item while the quest is open,
    // as a source for each item it gives: an ask of its NPC in each room the NPC stands
    // in, or its room command in each of its rooms. A line that wants another item
    // checked first is left out (a fetch for a fetch isn't run); one that takes a single
    // item in trade says so, and that item is a disclosed hand-in.
    private static IEnumerable<QuestItemSource> GiveSources(GameDataCache cache, QuestStep gather,
        Func<int, IReadOnlyList<RoomKey>> monsterRooms)
    {
        if (string.IsNullOrWhiteSpace(gather.Command) || IsMirrorCommand(gather.Command)) yield break;
        if (gather.RequiredItems.Except(gather.TurnInItems).Any() || gather.TurnInItems.Count > 1) yield break;
        string command = gather.Command.Trim();
        int takes = gather.TurnInItems.Count == 1 ? gather.TurnInItems[0] : 0;

        IReadOnlyList<RoomKey> rooms;
        string label;
        if (MonsterRef(gather.Location) is int npc && command.StartsWith("ask ", StringComparison.OrdinalIgnoreCase))
        {
            rooms = monsterRooms(npc);
            label = cache.FindNameByNumber("Monsters", npc) ?? string.Create(CultureInfo.InvariantCulture, $"monster #{npc}");
        }
        else
        {
            rooms = RoomRefs(gather.Location);
            label = "the quest's room command";
        }

        foreach (int item in gather.GrantedItems)
            foreach (RoomKey room in rooms)
                yield return new QuestItemSource(QuestItemSourceKind.QuestGive, item, room, command, label,
                    TakesItemId: takes);
    }

    // A line of the quest's own script that a monster's death runs and that hands over an
    // item (QuestKillTargets: its death-spell chain or the engine's kill hook), as a source
    // for each item it gives in each room the monster stands in. A line for another class or
    // race is not this character's, and one that wants another item checked first is left
    // out, as a fetch for a fetch is.
    private static IEnumerable<QuestItemSource> KillSources(GameDataCache cache, QuestStep gather, int flag,
        Func<int, IReadOnlyList<RoomKey>> monsterRooms, int? classId, int? raceId)
    {
        if (!string.IsNullOrWhiteSpace(gather.Command) || gather.Script is not { Length: > 0 } script) yield break;
        if (gather.RequiredItems.Except(gather.TurnInItems).Any()) yield break;
        QuestScriptLine line = QuestScriptLine.Parse(script);
        if ((classId is int c && line.Classes.Count > 0 && !line.Classes.Contains(c))
            || (raceId is int r && line.Races.Count > 0 && !line.Races.Contains(r))) yield break;

        foreach (int monster in QuestKillTargets.Of(cache, gather))
        {
            QuestKillTerms terms = QuestKillTerms.Read(new[] { monster }, flag, line);
            string label = MonsterName(cache, monster);
            foreach (int item in gather.GrantedItems)
                foreach (RoomKey room in monsterRooms(monster))
                    yield return new QuestItemSource(QuestItemSourceKind.Kill, item, room, string.Empty, label, Kill: terms);
        }
    }

    // The rooms a Called-From location names ("Room 10/245", or a list of them); none
    // for a Monster / Spell / Textblock reference.
    private static IReadOnlyList<RoomKey> RoomRefs(string? location)
    {
        if (string.IsNullOrWhiteSpace(location) || !location.Contains("Room", StringComparison.OrdinalIgnoreCase))
            return Array.Empty<RoomKey>();
        List<RoomKey> rooms = new();
        int at = 0;
        while (RoomTokens.TryNext(location, ref at, out int map, out int room))
            if (map > 0 && room > 0 && !rooms.Contains(new RoomKey(map, room))) rooms.Add(new RoomKey(map, room));
        return rooms;
    }

    private static int? MonsterRef(string? location)
    {
        if (string.IsNullOrWhiteSpace(location)) return null;
        Match m = MonsterRefRe().Match(location);
        return m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)
            ? n : null;
    }

    [GeneratedRegex(@"Monster\s*#(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MonsterRefRe();
}
