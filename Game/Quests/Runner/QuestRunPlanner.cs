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
// the reason, and the run pauses there rather than guess.
//
// Several lines can land the flag on one value. Which of them a character gets is read
// the way the engine reads a textblock: its lines are tried in order and the first whose
// checks pass runs (GAME_MECHANICS "Quest dialogue steps — NPC keyword dispatch"). So
// each line carries the flag values it runs at (QuestRunStep.OpenStages):
// what its own `failability` / `checkability` / `testability` ask, less the values at
// which a line above it under the same trigger runs instead (`testability 223 2:message`
// ahead of a reset line keeps the reset to a finished quest). Lines that aren't this
// character's are left out first: another class's or race's, one whose alignment check
// the character's evil points fail (`evilaligned 40`), and one that checks another
// quest's flag (an alignment pledge copying the other chain's progress) when one that
// doesn't lands on the same value.
//
// What is left merges when it is the same action (the same command in several rooms, two
// records of one boss, lines that differ only in the items they check). Different actions
// stay apart as the step's Choices: Next narrows them to the ones that run at the flag's
// value, and when more than one still does, they either come to the same (the run takes
// the nearest) or differ in what they hand over, which is the player's choice and never
// the run's (Blood Champ's chalice goes to the bishop for gloves or, for an evil
// character, to the greasy thief for a potion).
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
        int? raceId = null,
        (double Lo, double Hi)? evilPoints = null)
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
            .Select(g => Merge(g.Key, WhoseIsUnknown(g, classId, raceId), OneWordingPerScript(ThisCharactersLines(g.ToList(), quest.Flag, classId, raceId, evilPoints))
                .Select(s => Resolve(cache, s, monsterRooms) with
                {
                    OpenStages = OpenStages(cache, s, quest.Flag, classId, raceId),
                    Effects = EffectsOf(s, quest.Flag),
                    Outcome = OutcomeOf(cache, s),
                }).ToList()))
            .ToList();

        Dictionary<int, IReadOnlyList<QuestItemSource>> gives = new();
        // A monster's death line is a source in each of its rooms, and one can stand in a
        // thousand: a set, not a list search, keeps each source once.
        HashSet<QuestItemSource> seen = new();
        // The quest's own hand-overs of what opens the way to a step (QuestStepGraph.WayGives)
        // are sources too: a walk shut by such an item gets it from them (QuestRunner.TravelTo).
        foreach (QuestStep gather in drafted.Where(s => s.Gathers).Concat(QuestStepGraph.WayGives(cache, quest.Flag)))
            foreach (QuestItemSource source in GiveSources(cache, gather, monsterRooms)
                         .Concat(KillSources(cache, gather, quest.Flag, monsterRooms, classId, raceId)))
            {
                if (!seen.Add(source)) continue;
                if (!gives.TryGetValue(source.ItemId, out IReadOnlyList<QuestItemSource>? list))
                    gives[source.ItemId] = list = new List<QuestItemSource>();
                ((List<QuestItemSource>)list).Add(source);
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

    // The step after a fresh flag value. Of the steps above it, the ones whose lines run
    // at this value; with none known to (checks the plan can't read), the next value up.
    // When several run from here (a shortcut that lands further, a wording that lands
    // short), the furthest one that needs nothing more fetched, and with none of those the
    // nearest value. carried says how many of an item are held; without it only a step
    // that needs no item counts as needing nothing.
    public static QuestRunNext Next(QuestRunPlan plan, int stage, Func<int, int>? carried = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        List<QuestRunStep> above = plan.Steps.Where(s => s.SetsValue > stage).ToList();
        if (above.Count == 0)
            return new QuestRunNext(null, string.Create(CultureInfo.InvariantCulture,
                $"no step of the quest's script moves flag {plan.Flag} past {stage} (it completes at {plan.CompleteValue})"));

        List<QuestRunStep> open = above.Where(s => s.Kind != QuestRunStepKind.Unsupported && s.OpenAt(stage)).ToList();
        QuestRunStep step;
        if (open.Count == 0) step = above[0];
        else if (open.Count == 1) step = open[0];
        else
        {
            List<QuestRunStep> ready = open.Where(s => Holds(s, carried)).ToList();
            step = ready.Count > 0 ? ready.MaxBy(s => s.SetsValue)! : open.MinBy(s => s.SetsValue)!;
        }
        if (step.Kind == QuestRunStepKind.Unsupported) return new QuestRunNext(null, step.Text, step);
        if (step.Choices is { } all)
        {
            // The ways that run at this value; the same words at two values are one way.
            List<QuestRunStep> now = all.Where(c => c.OpenAt(stage)).ToList();
            if (now.Count == 0) now = all.ToList();
            now = now.DistinctBy(c => c.ChoiceKey).ToList();
            step = now.Count == 1 ? now[0] : step with
            {
                Choices = now,
                PlayersChoice = now.Select(c => c.Effects).Distinct().Count() > 1,
                Text = ChoiceText(now),
            };
        }
        return new QuestRunNext(step, null);
    }

    // Whether everything the step needs is held (a step with choices: any of them).
    private static bool Holds(QuestRunStep step, Func<int, int>? carried)
    {
        if (step.Choices is { } ways) return ways.Any(w => Holds(w, carried));
        if (step.NeedsItems.Count == 0) return true;
        if (carried is null) return false;
        if (step.NeedsOneOf is { } sets) return sets.Any(set => set.All(i => carried(i) > 0));
        return step.NeedsItems.All(i => carried(i) >= step.Need(i));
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
        IReadOnlyDictionary<int, int>? counts = CountsOf(s);
        QuestRunStep Make(QuestRunStepKind kind, string? command, IReadOnlyList<RoomKey> rooms, IReadOnlyList<int> monsters)
            => new(s.Order, kind, StepText(cache, kind, command, rooms, monsters, s.TurnInItems, counts), command, rooms, monsters,
                needs, s.TurnInItems, s.GrantedItems)
            {
                Counts = counts, LandsIn = LandingOf(cache, s), Delay = DelayOf(s), Roll = RollOf(s),
            };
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

        List<int> killers = WithBringers(cache, KillTargets(cache, s));
        if (killers.Count > 0)
        {
            RoomKey[] rooms = killers.SelectMany(monsterRooms).Distinct().ToArray();
            // It stands nowhere, or only where a script line brings it, until that line runs.
            if (BroughtThere(cache, killers, rooms, monsterRooms) is { } brought)
                return Make(QuestRunStepKind.Kill, null, brought.Rooms, killers) with { Summon = brought.Command };
            return rooms.Length > 0
                ? Make(QuestRunStepKind.Kill, null, rooms, killers)
                : Unsupported($"no known room for the kill of monster {string.Join("/", killers)}");
        }

        if (MonsterRef(s.Location) is int monster)
            return Unsupported(string.Create(CultureInfo.InvariantCulture,
                $"runs off monster #{monster} with nothing to type: a keyword the NPC shows by itself"));
        if (s.TurnInItems.Count > 0) return Unsupported("a hand-in with no traced command");
        if (s.GrantedItems.Count > 0) return Unsupported("an item hand-over with no traced command");
        return Unsupported("a flag move with nothing traced that sets it off");
    }

    // The seconds the game keeps the character's next command waiting once the step's
    // line is sent: every `adddelay` / `delay` ahead of its `giveability`. No reading of
    // the flag is answered before then (GAME_MECHANICS "Script delays and rolls on a
    // quest step").
    private static TimeSpan DelayOf(QuestStep s)
    {
        if (s.Script is not { Length: > 0 } script) return TimeSpan.Zero;
        int seconds = 0;
        foreach (QuestScriptStep step in QuestScriptLine.Parse(script).Steps)
        {
            if (step.Verb == "giveability") break;
            if (step.Verb is "adddelay" or "delay" && step.Int(0) is int n && n > 0) seconds += n;
        }
        return TimeSpan.FromSeconds(seconds);
    }

    // The roll (`testskill <skill> [<difficulty>] <fail block>`) the line makes before it
    // moves the flag, or null with none.
    private static (string Skill, int Difficulty)? RollOf(QuestStep s)
    {
        if (s.Script is not { Length: > 0 } script) return null;
        foreach (QuestScriptStep step in QuestScriptLine.Parse(script).Steps)
        {
            if (step.Verb == "giveability") return null;
            if (step.Verb != "testskill" || step.Args.Count == 0) continue;
            return (step.Args[0].ToLowerInvariant(), step.Args.Count >= 3 ? step.Int(1) ?? 0 : 0);
        }
        return null;
    }

    // Where the step's line sends the character it runs for; null when it doesn't: by a
    // `teleport` of its own, or by a spell it casts on the character whose own script
    // teleports (the duergar lord's `transport` ends `cast 582`, "duergar teleport").
    private static RoomKey? LandingOf(GameDataCache cache, QuestStep s)
    {
        if (s.Script is not { Length: > 0 } script) return null;
        QuestScriptLine line = QuestScriptLine.Parse(script);
        if (TeleportOf(line.Steps.LastOrDefault(st => st.Verb == "teleport")) is { } own) return own;
        foreach (QuestScriptStep cast in line.Steps.Where(st => st.Verb == "cast"))
            if (cast.Int(0) is int spell && CastLanding(cache, spell) is { } landing) return landing;
        return null;
    }

    private static RoomKey? TeleportOf(QuestScriptStep jump) =>
        jump.Verb == "teleport" && jump.Int(0) is int room && jump.Int(1) is int map && room > 0 && map > 0
            ? new RoomKey(map, room) : null;

    // Where a spell a line casts sends the character: the script its TextBlock ability
    // names, when that opens with a teleport no check comes before (`text 1310:teleport
    // 1398 6:…`). The walker's reading of such a spell is for an exit and gives up on a
    // line that goes on after its teleport (TBInfoCastTeleportResolver.TextblockLandings);
    // a quest's line casts it once its own checks have passed.
    private static RoomKey? CastLanding(GameDataCache cache, int spell, bool roomEmptied = false)
    {
        if (cache.GetTable("Spells")?.FindByNumber(spell) is not { } row || cache.GetTable("TBInfo") is not { } tbinfo) return null;
        for (int slot = 0; slot < SpellAbilitySlots; slot++)
        {
            string n = slot.ToString(CultureInfo.InvariantCulture);
            if (QuestDeathSpells.Int(row, "Abil-" + n) != Spells.SpellTextBlock.AbilityCode) continue;
            int block = Spells.SpellTextBlock.Number(QuestDeathSpells.Int(row, "AbilVal-" + n) ?? 0,
                QuestDeathSpells.Int(row, "MinBase") ?? 0, QuestDeathSpells.Int(row, "MaxBase") ?? 0);
            if (block <= 0 || tbinfo.FindByNumber(block) is not { } entry || !entry.TryGetProperty("Action", out GameValue action)
                || action.ValueKind != System.Text.Json.JsonValueKind.String) continue;
            string first = (action.GetString() ?? string.Empty)
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? string.Empty;
            foreach (QuestScriptStep step in QuestScriptLine.Parse(first).Steps)
            {
                if (TeleportOf(step) is { } landing) return landing;
                if (step.Verb is not ("text" or "message") && !(roomEmptied && step.Verb == "nomonsters")) break;
            }
        }
        return null;
    }

    // Where a room throws whoever stands in it once it holds no monster: its own spell's
    // script opens `nomonsters` and then teleports (the Elemental Plane of Earth after
    // the Dao Lord: "dao scatter", to 12/335). A kill fought there leaves the character
    // where that lands. Null for a room spell that does no such thing.
    public static RoomKey? EmptiedRoomLanding(GameDataCache cache, int roomSpell)
    {
        ArgumentNullException.ThrowIfNull(cache);
        return roomSpell > 0 ? CastLanding(cache, roomSpell, roomEmptied: true) : null;
    }

    private const int SpellAbilitySlots = 10;

    // The line that brings a kill target, when nothing but that line puts it anywhere: it
    // stands in no room, or only in the rooms the line is typed in, which is where the kill
    // rooms place a monster a room command summons (RoomSearchService.QuestKillRooms) until
    // someone types it. Null for a monster that stands somewhere of its own accord.
    private static (IReadOnlyList<RoomKey> Rooms, string? Command)? BroughtThere(GameDataCache cache,
        IReadOnlyList<int> monsters, IReadOnlyList<RoomKey> rooms, Func<int, IReadOnlyList<RoomKey>> monsterRooms)
    {
        if (Brought(cache, monsters, monsterRooms) is not { } brought) return null;
        if (rooms.Count == 0) return brought;
        return brought.Command is not null && rooms.All(brought.Rooms.Contains) ? brought : null;
    }

    // Where a monster nothing places turns up: a line with `summon <monster>` brings it.
    // Typed in a room (`confront zanthus` in Anomaly's 304/5), that room and those words;
    // hung off another monster (Margrave Ostric off the death of the one before him),
    // where that monster stands, with nothing to type. Null when no such line is found.
    private static (IReadOnlyList<RoomKey> Rooms, string? Command)? Brought(GameDataCache cache, IReadOnlyList<int> monsters,
        Func<int, IReadOnlyList<RoomKey>> monsterRooms)
    {
        IReadOnlyDictionary<int, List<SummonLine>> lines = SummonLines(cache);
        foreach (SummonLine line in monsters.SelectMany(m => lines.TryGetValue(m, out List<SummonLine>? of) ? of : new List<SummonLine>())
                     .OrderBy(l => l.Order))
        {
            if (line.Rooms.Count > 0 && line.Command is { Length: > 0 } typed) return (line.Rooms, typed);
            if (line.Host is int host && monsterRooms(host) is { Count: > 0 } stands) return (stands, null);
        }
        return null;
    }

    // A line with `summon <monster>`: its place in the table (block, then line), the rooms
    // its block hangs off and the words typed there, or the monster whose script it is.
    private sealed record SummonLine(int Order, IReadOnlyList<RoomKey> Rooms, string? Command, int? Host);

    // Every summon line, by the monster it brings, read once per game-data set: a plan
    // asks for each command-less kill line, and TBInfo is thousands of blocks.
    private static IReadOnlyDictionary<int, List<SummonLine>> SummonLines(GameDataCache cache) =>
        cache.Derived("quest run summon lines", () =>
        {
            Dictionary<int, List<SummonLine>> byMonster = new();
            if (cache.GetTable("TBInfo") is not { } tbinfo) return byMonster;
            int order = 0;
            foreach (GameRow block in tbinfo.Rows)
            {
                if (!block.TryGetProperty("Action", out GameValue actionEl) || actionEl.ValueKind != System.Text.Json.JsonValueKind.String
                    || actionEl.GetString() is not { Length: > 0 } action
                    || !action.Contains("summon ", StringComparison.OrdinalIgnoreCase)) continue;
                string? from = block.TryGetProperty("Called From", out GameValue cf) && cf.ValueKind == System.Text.Json.JsonValueKind.String
                    ? cf.GetString() : null;
                IReadOnlyList<RoomKey> rooms = RoomRefs(from);
                int? host = MonsterRef(from);
                foreach (string raw in action.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    QuestScriptLine line = QuestScriptLine.Parse(raw);
                    order++;
                    foreach (int id in line.Steps.Where(st => st.Verb == "summon").Select(st => st.Int(0)).OfType<int>().Distinct())
                    {
                        if (!byMonster.TryGetValue(id, out List<SummonLine>? of)) byMonster[id] = of = new List<SummonLine>();
                        of.Add(new SummonLine(order, rooms, line.Command, host));
                    }
                }
            }
            return byMonster;
        });

    // The lines landing on one value that are this character's way there. A line with no
    // script (an older data shape) is always kept; if the gates would leave none, all
    // stay, and Merge says what differs.
    private static List<QuestStep> ThisCharactersLines(List<QuestStep> lines, int flag, int? classId, int? raceId,
        (double Lo, double Hi)? evilPoints)
    {
        if (lines.Count < 2) return lines;
        List<(QuestStep Step, QuestScriptLine? Line)> parsed = lines
            .Select(s => (s, s.Script is { Length: > 0 } script ? QuestScriptLine.Parse(script) : null))
            .ToList();
        List<(QuestStep Step, QuestScriptLine? Line)> mine = parsed.Where(p => p.Line is not { } l
            || ((classId is not int c || l.Classes.Count == 0 || l.Classes.Contains(c))
                && (raceId is not int r || l.Races.Count == 0 || l.Races.Contains(r)))).ToList();
        if (mine.Count == 0) return lines;
        // A line the character's alignment shuts falls through to the next, as in the game.
        if (evilPoints is { } evil && mine.Any(p => p.Line is not { } l || !ShutByAlignment(l, flag, evil)))
            mine = mine.Where(p => p.Line is not { } l || !ShutByAlignment(l, flag, evil)).ToList();
        if (mine.Any(p => p.Line is not { } l || !ChecksAnotherFlag(l, flag)))
            mine = mine.Where(p => p.Line is not { } l || !ChecksAnotherFlag(l, flag)).ToList();
        return mine.Select(p => p.Step).ToList();
    }

    // A room lists several wordings for one script ("pray", "pray at shrine", "pray to
    // shrine"): lines in the same place whose steps after the typed words are the same
    // run the same script, so any wording will do. Each such group takes one wording —
    // one they all share when there is one, so lines that differ only in their checks
    // then read as one command (Merge) — and a real choice between scripts stays two.
    // A wording the game's own verb keeps (KeptByAVerb) is taken only when there is no other.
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

        string? shared = groups[0].Where(w => groups.All(g => g.Contains(w, StringComparer.OrdinalIgnoreCase)))
            .OrderBy(KeptByAVerb).FirstOrDefault();
        return lines.Select(s =>
        {
            if (Body(s) is null) return s;
            List<string> wordings = groups.First(g => g.Contains(s.Command!, StringComparer.OrdinalIgnoreCase));
            string wording = shared ?? wordings.OrderBy(KeptByAVerb).First();
            return string.Equals(wording, s.Command, StringComparison.OrdinalIgnoreCase) ? s : s with { Command = wording };
        }).ToList();
    }

    // Verbs of the game's own that keep a typed line to themselves on Anomaly, so a room's
    // wording that begins with one never reaches the room's script there: the Arcane
    // Laboratory's `attack apparatus` and `break apparatus` beside `destroy apparatus`
    // (GAME_MECHANICS "Keyword command forms (`ask <noun> <keyword>` vs verbatim room
    // CMD)"). The wordings run one script, so passing these over costs nothing on a realm
    // that would have let them through.
    private static readonly string[] VerbsThatKeepTheLine = { "attack", "break" };

    private static bool KeptByAVerb(string wording) => VerbsThatKeepTheLine.Any(verb =>
        wording.StartsWith(verb, StringComparison.OrdinalIgnoreCase)
        && (wording.Length == verb.Length || wording[verb.Length] == ' '));

    // The line asks for progress on another flag (checkability / testability). Not
    // holding another flag (failability) is the alignment chains' exclusivity, which
    // every line of a chain carries.
    private static bool ChecksAnotherFlag(QuestScriptLine line, int flag) =>
        line.Steps.Any(st => st.Verb is "checkability" or "testability" && st.Int(0) is int other && other != flag);

    // A kill target that another monster's death brings (its Summoned By names that one's
    // DeathSpell: the greater hellion and the Champion of Blood) is fought after that one,
    // in the same room, so the fight is with either: the bringer is added behind it.
    private static List<int> WithBringers(GameDataCache cache, List<int> monsters)
    {
        if (monsters.Count == 0 || cache.GetTable("Monsters") is not { } table) return monsters;
        Dictionary<int, int[]> byDeathSpell = cache.Derived("quest death-spell owners", () =>
        {
            Dictionary<int, List<int>> owners = new();
            foreach (GameRow row in table.Rows)
            {
                if (!row.TryGetProperty("Number", out GameValue n) || !n.TryGetInt32(out int id)) continue;
                if (!row.TryGetProperty("DeathSpell", out GameValue d) || d.ValueKind != System.Text.Json.JsonValueKind.Number
                    || !d.TryGetInt32(out int spell) || spell <= 0) continue;
                if (!owners.TryGetValue(spell, out List<int>? list)) owners[spell] = list = new List<int>();
                list.Add(id);
            }
            return owners.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray());
        });
        List<int> all = new(monsters);
        foreach (int monster in monsters)
        {
            if (table.FindByNumber(monster) is not { } row || !row.TryGetProperty("Summoned By", out GameValue by)
                || by.ValueKind != System.Text.Json.JsonValueKind.String) continue;
            foreach (Match m in SummonSpellRe().Matches(by.GetString() ?? string.Empty))
                if (int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int spell)
                    && byDeathSpell.TryGetValue(spell, out int[]? bringers))
                    foreach (int bringer in bringers)
                        if (!all.Contains(bringer)) all.Add(bringer);
        }
        return all;
    }

    // The monsters whose death runs a command-less step.
    private static List<int> KillTargets(GameDataCache cache, QuestStep s) => QuestDeathSpells.KilledAt(cache, s);

    // `evilaligned N` passes at N evil points or more, `goodaligned N` (and its `goodability`
    // spelling) at N or fewer (GAME_MECHANICS "Textblock directives"). Only a check ahead
    // of the line's own move of the flag decides whether it is taken.
    private static bool ShutByAlignment(QuestScriptLine line, int flag, (double Lo, double Hi) evil)
    {
        foreach (QuestScriptStep step in line.Steps)
        {
            if (step.Verb == "giveability" && step.Int(0) == flag) break;
            if (step.Int(0) is not int n) continue;
            if (step.Verb == "evilaligned" && evil.Hi < n) return true;
            if (step.Verb is "goodaligned" or "goodability" && evil.Lo > n) return true;
        }
        return false;
    }

    // The flag values a line's own checks of the flag let it run at, inclusive. Anomaly's
    // `failability` fails at any value above 0, `checkability N` below N, `testability N`
    // above N. untilGive stops at the line's own move of the flag: a check after it (the
    // ruby's `giveability 131 1:checkability 131 3`) doesn't keep the move from happening.
    private static (int From, int To) FlagWindow(IReadOnlyList<QuestScriptStep> steps, int flag, bool untilGive)
    {
        int from = 0, to = int.MaxValue;
        foreach (QuestScriptStep step in steps)
        {
            if (step.Int(0) != flag) continue;
            switch (step.Verb)
            {
                case "giveability" when untilGive: return (from, to);
                case "failability": to = Math.Min(to, 0); break;
                case "checkability" when step.Int(1) is int least: from = Math.Max(from, least); break;
                case "testability" when step.Int(1) is int most: to = Math.Min(to, most); break;
            }
        }
        return (from, to);
    }

    // The flag values below the one it sets at which the step's line is the one that runs.
    private static IReadOnlySet<int>? OpenStages(GameDataCache cache, QuestStep s, int flag, int? classId, int? raceId)
    {
        if (s.Script is not { Length: > 0 } script) return null;
        QuestScriptLine line = QuestScriptLine.Parse(script);
        (int from, int to) = FlagWindow(line.Steps, flag, untilGive: true);
        List<QuestScriptLine> above = LinesAbove(cache, s, line);
        HashSet<int> open = new();
        // Bounded however large a value the data writes: no quest climbs this far a step.
        int start = Math.Max(0, from);
        int end = Math.Min(Math.Min(s.Order - 1, to), start + MaxStageSpan);
        for (int stage = start; stage <= end; stage++)
            if (!above.Any(a => RunsInstead(a, flag, stage, classId, raceId))) open.Add(stage);
        return open;
    }

    private const int MaxStageSpan = 1000;

    // The lines ahead of the step's own in its textblock that the same words set off.
    private static List<QuestScriptLine> LinesAbove(GameDataCache cache, QuestStep s, QuestScriptLine line)
    {
        if (s.Block <= 0 || s.Line <= 0) return new List<QuestScriptLine>();
        string[] block = cache.Derived(string.Create(CultureInfo.InvariantCulture, $"quest block lines {s.Block}"), () =>
            cache.GetTable("TBInfo")?.FindByNumber(s.Block) is { } row
            && row.TryGetProperty("Action", out GameValue action) && action.ValueKind == System.Text.Json.JsonValueKind.String
                ? (action.GetString() ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries)
                : Array.Empty<string>());
        return block.Take(s.Line).Select(raw => QuestScriptLine.Parse(raw))
            .Where(a => string.Equals(a.Command, line.Command, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    // What a line does that is no check: a line made only of these and of checks the plan
    // can answer is known to run, and so to end the scan of its block.
    private static readonly HashSet<string> NoCheck = new(StringComparer.Ordinal)
    {
        "message", "text", "giveability", "addability", "removeability", "addexp", "giveitem", "givecoins",
        "learnspell", "cast", "teleport", "summon", "remoteaction", "adddelay", "delay", "addevil",
    };

    // Whether a line above certainly runs for this character at this flag value, so the
    // lines under it never do. Any check the plan can't answer (an item, a level, another
    // flag, the room's monsters) leaves it uncertain, and it then shuts nothing out.
    private static bool RunsInstead(QuestScriptLine above, int flag, int stage, int? classId, int? raceId)
    {
        if (above.Classes.Count > 0 && (classId is not int c || !above.Classes.Contains(c))) return false;
        if (above.Races.Count > 0 && (raceId is not int r || !above.Races.Contains(r))) return false;
        foreach (QuestScriptStep step in above.Steps)
        {
            bool known = step.Verb is "class" or "race"
                || (step.Verb is "checkability" or "testability" or "failability" && step.Int(0) == flag)
                || NoCheck.Contains(step.Verb);
            if (!known) return false;
        }
        (int from, int to) = FlagWindow(above.Steps, flag, untilGive: false);
        return stage >= from && stage <= to;
    }

    // How many of an item a hand-in takes, for the ones it takes more than once: it writes
    // its `takeitem` once for each copy (GAME_MECHANICS "Room-command refusals").
    private static IReadOnlyDictionary<int, int>? CountsOf(QuestStep s)
    {
        if (s.Script is not { Length: > 0 } script) return null;
        Dictionary<int, int> counts = QuestScriptLine.Parse(script).Steps
            .Where(st => st.Verb == "takeitem" && st.Int(0) is > 0)
            .GroupBy(st => st.Int(0)!.Value)
            .Where(g => g.Count() > 1)
            .ToDictionary(g => g.Key, g => g.Count());
        return counts.Count > 0 ? counts : null;
    }

    private static readonly HashSet<string> EffectVerbs = new(StringComparer.Ordinal)
    {
        "giveitem", "takeitem", "addexp", "addability", "giveability", "removeability", "learnspell", "givecoins", "cast", "teleport",
    };

    // What the line does besides moving the quest's own flag, order left out, so two ways
    // to a value that come to the same read the same.
    private static string EffectsOf(QuestStep s, int flag)
    {
        if (s.Script is not { Length: > 0 } script) return string.Empty;
        return string.Join(";", QuestScriptLine.Parse(script).Steps
            .Where(st => EffectVerbs.Contains(st.Verb) && !(st.Verb is "giveability" or "removeability" && st.Int(0) == flag))
            // A takeitem's second number is its refusal message, not part of what it takes.
            .Select(st => st.Verb == "takeitem" ? $"takeitem {st.Int(0)}" : st.Raw)
            .Order(StringComparer.Ordinal));
    }

    // "gives jade amulet, white satin gloves", for a choice's label; empty when nothing is handed over.
    private static string OutcomeOf(GameDataCache cache, QuestStep s) =>
        s.GrantedItems.Count == 0 ? string.Empty : "gives " + string.Join(", ", s.GrantedItems.Select(i => ItemName(cache, i)));

    private static string OpenKey(IReadOnlySet<int>? open) => open is null ? "*" : string.Join(",", open.Order());

    private static string ChoiceText(IReadOnlyList<QuestRunStep> ways) =>
        string.Join(" | ", ways.Select(w => w.Outcome.Length > 0 ? $"{w.Text} [{w.Outcome}]" : w.Text).Distinct());

    // Lines for a class or a race, with the character's not known: which of them is this
    // character's can't be said.
    private static bool WhoseIsUnknown(IEnumerable<QuestStep> lines, int? classId, int? raceId) =>
        lines.Any(s => s.Script is { Length: > 0 } script && QuestScriptLine.Parse(script) is { } line
            && ((classId is null && line.Classes.Count > 0) || (raceId is null && line.Races.Count > 0)));

    // whoseUnknown: some of the lines are for a class or race and the character's isn't
    // known, so different actions among them can't be told apart as this character's.
    private static QuestRunStep Merge(int value, bool whoseUnknown, List<QuestRunStep> alternatives)
    {
        List<QuestRunStep> runnable = alternatives.Where(a => a.Kind != QuestRunStepKind.Unsupported).ToList();
        if (runnable.Count == 0)
        {
            string reasons = string.Join("; ", alternatives.Select(a => a.Unsupported).Distinct());
            return alternatives[0] with { Unsupported = reasons, Text = CannotRun(value, reasons) };
        }

        // One way for each action at each set of values it runs at.
        List<QuestRunStep> ways = runnable
            .GroupBy(a => (a.Kind, Command: a.Command?.ToLowerInvariant() ?? string.Empty, Open: OpenKey(a.OpenStages)))
            .Select(g => SameAction(g.ToList()))
            .ToList();
        if (ways.Count == 1) return ways[0];
        if (whoseUnknown && ways.Select(w => w.ChoiceKey).Distinct().Count() > 1)
        {
            string why = string.Create(CultureInfo.InvariantCulture,
                $"ambiguous: {ways.Count} different lines set flag value {value} ({string.Join(" | ", ways.Select(a => a.Text))}), each for a class or race, and the character's isn't known yet");
            return new QuestRunStep(value, QuestRunStepKind.Unsupported, CannotRun(value, why), null, Array.Empty<RoomKey>(),
                Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(), why);
        }

        return new QuestRunStep(value, ways[0].Kind, ChoiceText(ways), null,
            ways.SelectMany(w => w.Rooms).Distinct().ToArray(), ways.SelectMany(w => w.Monsters).Distinct().ToArray(),
            Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>())
        {
            Choices = ways,
            PlayersChoice = ways.Select(w => w.Effects).Distinct().Count() > 1,
            OpenStages = ways.Any(w => w.OpenStages is null) ? null : ways.SelectMany(w => w.OpenStages!).ToHashSet(),
        };
    }

    // Lines that do the same thing at the same values: one step, in any of their rooms.
    private static QuestRunStep SameAction(List<QuestRunStep> runnable)
    {
        QuestRunStep first = runnable[0];
        if (runnable.Count == 1) return first;
        RoomKey[] rooms = runnable.SelectMany(a => a.Rooms).Distinct().ToArray();
        int[] monsters = runnable.SelectMany(a => a.Monsters).Distinct().ToArray();
        Dictionary<int, int> counts = new();
        foreach ((int item, int n) in runnable.Where(a => a.Counts is not null).SelectMany(a => a.Counts!))
            counts[item] = Math.Max(counts.GetValueOrDefault(item), n);
        QuestRunStep merged = first with
        {
            Rooms = rooms,
            Monsters = monsters,
            GivesItems = runnable.SelectMany(a => a.GivesItems).Distinct().ToArray(),
            Text = MergedText(first, rooms),
            Counts = counts.Count > 0 ? counts : null,
            Effects = string.Join("|", runnable.Select(a => a.Effects).Distinct().Order(StringComparer.Ordinal)),
            // Lines that land the character in different rooms leave it to the room read after the step.
            LandsIn = runnable.Select(a => a.LandsIn).Distinct().Count() == 1 ? first.LandsIn : null,
            Delay = runnable.Max(a => a.Delay),
            Roll = runnable.Select(a => a.Roll).Where(r => r is not null).MaxBy(r => r!.Value.Difficulty),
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
        IReadOnlyList<RoomKey> rooms, IReadOnlyList<int> monsters, IReadOnlyList<int> takes, IReadOnlyDictionary<int, int>? counts)
    {
        string what = kind == QuestRunStepKind.Kill
            ? "kill " + string.Join(" or ", monsters.Select(m => MonsterName(cache, m)).Distinct())
            : command ?? string.Empty;
        string Copies(int item) => string.Create(CultureInfo.InvariantCulture,
            $"{(counts is not null && counts.TryGetValue(item, out int n) ? n : 1)} {ItemName(cache, item)}");
        string handIn = takes.Count == 0 ? string.Empty
            : "hand over " + string.Join(", ", takes.Select(Copies)) + ": ";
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
        int? asked = null;
        if (MonsterRef(gather.Location) is int npc && command.StartsWith("ask ", StringComparison.OrdinalIgnoreCase))
        {
            rooms = monsterRooms(npc);
            label = cache.FindNameByNumber("Monsters", npc) ?? string.Create(CultureInfo.InvariantCulture, $"monster #{npc}");
            asked = npc;
        }
        else
        {
            rooms = RoomRefs(gather.Location);
            label = "the quest's room command";
        }

        RoomKey? landing = LandingOf(cache, gather);
        long price = PriceOf(gather);
        foreach (int item in gather.GrantedItems)
            foreach (RoomKey room in rooms)
                yield return new QuestItemSource(QuestItemSourceKind.QuestGive, item, room, command, label,
                    TakesItemId: takes) { LandsIn = landing, Npc = asked, Price = price };
    }

    // What a line charges, in copper: its `price` steps added up.
    private static long PriceOf(QuestStep s) => s.Script is not { Length: > 0 } script ? 0
        : QuestScriptLine.Parse(script).Steps.Where(st => st.Verb == "price").Sum(st => (long)Math.Max(0, st.Int(0) ?? 0));

    // A line of the quest's own script that a monster's death runs and that hands over an
    // item (QuestDeathSpells.KilledAt), as a source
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

        foreach (int monster in QuestDeathSpells.KilledAt(cache, gather))
        {
            QuestKillTerms terms = QuestKillTerms.Read(WithBringers(cache, new List<int> { monster }), flag, line);
            string label = MonsterName(cache, monster);
            IReadOnlyList<RoomKey> rooms = monsterRooms(monster);
            string? summon = null;
            // It stands nowhere, or only where a line brings it, until that line runs (the
            // Death Mist of Ozrinom: `tip coffin` in 17/2243).
            if (BroughtThere(cache, new[] { monster }, rooms, monsterRooms) is { } brought)
                (rooms, summon) = (brought.Rooms, brought.Command);
            foreach (int item in gather.GrantedItems)
                foreach (RoomKey room in rooms)
                    yield return new QuestItemSource(QuestItemSourceKind.Kill, item, room, string.Empty, label, Kill: terms)
                    {
                        Summon = summon,
                    };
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

    [GeneratedRegex(@"Spell\s*#(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SummonSpellRe();
}
