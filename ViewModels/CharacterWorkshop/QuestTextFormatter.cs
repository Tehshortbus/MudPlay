using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using MudPlay.Game;
using MudPlay.Game.Calculators;
using MudPlay.Game.Combat;
using MudPlay.Game.GameData;
using MudPlay.Game.Map;
using MudPlay.Game.Quests;
using MudPlay.Services;

namespace MudPlay.ViewModels.CharacterWorkshop;

// Presentation formatting shared by the Quest Status tab and the Quest editor window —
// turns crawled quest mechanics (CrawledQuest / QuestStep) into the human-readable
// labels both surfaces render. Pure functions over the active GameDataCache; no state.
internal static partial class QuestTextFormatter
{
    // The title a crawled quest is shown under: its name (QuestStore.DisplayName),
    // else the auto-draft title.
    public static string Title(QuestStore quests, CrawledQuest q) =>
        quests.DisplayName(q.Flag, q.Step, q.StepRangeStart) is { Length: > 0 } name ? name : FallbackTitle(q);

    // Auto-draft title for a quest when the user hasn't named it: the flag's ability
    // name for a single-part quest; for a multi-part band, the flag's base name (its
    // trailing "Quest" dropped) plus the 1-based band number — e.g. "Good 1" from the
    // GoodQuest flag's first band.
    public static string FallbackTitle(CrawledQuest q)
    {
        string flagName = AbilityNames.FormatId(q.Flag);
        return q.BandOrdinal > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{StripQuestSuffix(flagName)} {q.BandOrdinal}")
            : flagName;
    }

    // Drop a trailing "Quest" so the alignment band names read "Good 1" not
    // "GoodQuest 1"; leave a name that is only "Quest" (nothing else) intact.
    private static string StripQuestSuffix(string name) =>
        name.Length > 5 && name.EndsWith("Quest", StringComparison.Ordinal)
            ? name[..^5]
            : name;

    // Level-gate label ("Level N"). A quest with no level the crawl or the editor gives reads
    // "Level unknown": no level gate in the scripts may only mean the gate sits where the crawl
    // can't see, so it is never shown as a level.
    public static string Level(int level) =>
        level > 0 ? string.Create(CultureInfo.InvariantCulture, $"Level {level}") : "Level unknown";

    // Class-resolved permanent stat-bonus summary, or empty when the quest grants none.
    public static string Bonuses(IReadOnlyList<QuestBonus> bonuses) =>
        bonuses.Count == 0 ? string.Empty
            : AbilityNames.SummarizeAbilities(bonuses.Select(b => (b.AbilityId, b.Value)));

    // The quest's reward label: comma-joined keeper-item award names, or — when the
    // quest awards no item or stat but the ability it grants is the prize (Smash,
    // Meditate, SeeHidden) — the flag's ability name. Empty when neither.
    public static string Awards(GameDataCache gameData, CrawledQuest q) =>
        q.AwardItems.Count > 0
            ? string.Join(", ", q.AwardItems.Select(id => ItemName(gameData, id)))
            : q.AwardsAbility ? AbilityNames.FormatId(q.Flag) : string.Empty;

    // The quest's completion experience, thousands-separated with an "exp" suffix
    // ("1,500,000 exp"); empty when the quest (or band) hands none. A distinct reward
    // line from the keeper-item award — this is the raw exp the give-chain grants.
    public static string Experience(long exp) =>
        exp > 0 ? string.Create(CultureInfo.InvariantCulture, $"{exp:N0} exp") : string.Empty;

    // The short form a list card and the tab's header use ("422.7M exp").
    public static string ExperienceShort(long exp) =>
        exp > 0 ? $"{RateText.Compact(exp)} exp" : string.Empty;

    // The class / race the crawl found this quest restricted to, as
    // "Classes: Warrior, Cleric  ·  Races: Gaunt One"; empty when the quest is open to
    // all (no restriction surfaced). Informational — the crawl reads guards off the
    // grant chains and can't see gating that lives upstream in the textblock flow, so
    // this is "what the crawl grabbed", not a hard eligibility verdict.
    public static string Requirements(GameDataCache gameData, CrawledQuest q)
    {
        var parts = new List<string>();
        if (q.ClassIds is { Count: > 0 } cls)
            parts.Add("Classes: " + string.Join(", ", cls.Select(id => ClassRequirement(gameData, id, q.ClassLevels))));
        if (q.RaceIds is { Count: > 0 } rcs)
            parts.Add("Races: " + string.Join(", ", rcs.Select(id => RestrictionName(gameData, "Races", id))));
        return string.Join("  ·  ", parts);
    }

    // A restricted class with its own level gate appended ("Priest-20"), or the bare
    // class name when the quest carries no per-class level for it. Lets a multi-class
    // ability quest (Smash, Meditate) show each class's distinct unlock level.
    private static string ClassRequirement(GameDataCache gameData, int id, IReadOnlyDictionary<int, int>? levels)
    {
        string name = RestrictionName(gameData, "Classes", id);
        return levels is not null && levels.TryGetValue(id, out int lvl) && lvl > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{name}-{lvl}")
            : name;
    }

    private static string RestrictionName(GameDataCache gameData, string table, int number) =>
        gameData.FindNameByNumber(table, number)
        ?? string.Create(CultureInfo.InvariantCulture, $"#{number}");

    // Room links named on one kill line for a monster that spawns in many rooms.
    private const int MaxDropperRooms = 3;

    // Room links one monster adds to the kill line of a step its death runs: a boss stands
    // in a dozen rooms at most, but a pack that roams a whole region stands in hundreds,
    // which would bury the line.
    private const int MaxKillRooms = 12;

    // One followable step drafted in the hand-written guide's own shape:
    //   (map/room) (items required) `command` (get items)
    // The Called-From location's rooms become clickable (map/room) links (all of
    // them, for a multi-room list); a player command is backtick-wrapped as the
    // literal to type; a command-less step whose script a monster's death runs
    // (QuestKillTargets) is narrated "kill <monster> (get <drop>)" and a bare item grant
    // "obtain <item>", matching how the seed guides read. Items the step needs or
    // turns in come first, "(… required)", the way the seed guides write them.
    //
    // The step's followable body — room links, command, kill/obtain narration and
    // item notes joined into one line — or null when the crawl captured no action
    // the player can take. Many quest steps are pure flag-advances the crawl can't
    // render: an alignment ladder's automatic value ticks, a story textblock the
    // player never directly triggers (Called-From another textblock/spell, no room,
    // no command, no item). Those carry nothing to do, so the auto-draft omits them
    // rather than listing an opaque "Step 31" the player can't act on.
    //
    // sameStep is every drafted step that lands on the same give-step: when several
    // monsters' deaths run it (two records of one boss), the kill names each and
    // links every room one of them stands in, so an unplaced record listed first
    // doesn't leave the step with nowhere to go.
    public static string? StepOrNull(GameDataCache gameData, QuestStep s,
        IReadOnlyDictionary<int, IReadOnlyList<RoomKey>>? monsterRooms = null,
        IEnumerable<QuestStep>? sameStep = null)
    {
        var segments = new List<string>();

        string granted = string.Join(", ", s.GrantedItems.Select(id => ItemName(gameData, id)));

        // A gather step for a dropped item: the rooms its droppers stand in, any room
        // command that brings the dropper, then the kill.
        if (s.Droppers is { Count: > 0 } droppers)
        {
            string where = string.Join(" ", droppers
                .SelectMany(m => monsterRooms is not null && monsterRooms.TryGetValue(m, out IReadOnlyList<RoomKey>? keys)
                    ? keys : Array.Empty<RoomKey>())
                .Distinct()
                .Take(MaxDropperRooms)
                .Select(k => string.Create(CultureInfo.InvariantCulture, $"({k.Map}/{k.Room})")));
            if (where.Length == 0) where = RoomLinks(s.Location);
            if (where.Length > 0) segments.Add(where);
            if (AlignmentNote(s) is { } gate) segments.Add(gate);
            if (!string.IsNullOrWhiteSpace(s.Command)) segments.Add($"`{s.Command.Trim()}`");
            string names = string.Join(" or ", droppers.Select(m => MonsterName(gameData, m)).Distinct());
            segments.Add(granted.Length > 0 ? $"kill {names} (get {granted})" : $"kill {names}");
            return string.Join(" ", segments);
        }

        int monster = 0;
        bool monsterLoc = TryMonsterRef(s.Location, out monster);
        bool hasCommand = !string.IsNullOrWhiteSpace(s.Command);
        List<int> killTargets = QuestKillTargets.Of(gameData, s);
        if (killTargets.Count > 0 && sameStep is not null)
            foreach (QuestStep other in sameStep)
                foreach (int id in QuestKillTargets.Of(gameData, other))
                    if (!killTargets.Contains(id)) killTargets.Add(id);

        // Room link(s): a kill step links where its target stands, an ask step the NPC
        // it asks, and a room-anchored step its own Called-From room. A step that hangs
        // off an NPC with nothing to ask (a keyword the NPC shows by itself) has no room
        // to send the player to.
        string rooms = killTargets.Count > 0
                ? string.Join(" ", killTargets
                    .SelectMany(m => monsterRooms is not null && monsterRooms.TryGetValue(m, out IReadOnlyList<RoomKey>? keys)
                        ? keys.Take(MaxKillRooms) : Array.Empty<RoomKey>())
                    .Distinct()
                    .Select(k => string.Create(CultureInfo.InvariantCulture, $"({k.Map}/{k.Room})")))
            : monsterLoc ? (hasCommand ? MonsterRoomLinks(monster, monsterRooms) : string.Empty)
            : RoomLinks(s.Location);
        if (rooms.Length > 0) segments.Add(rooms);

        // What the step needs on hand, taken or only checked, goes ahead of the action as
        // the guides write it: "(6/1357) (Gleaming Shard required) `ask martok forge`".
        // A step with nothing else to do (no command, kill or give) is the hand-in itself,
        // so what it takes is its action: "turn in Ice Tear, Eternal Fire".
        bool handInOnly = !hasCommand && killTargets.Count == 0 && granted.Length == 0 && s.TurnInItems.Count > 0;
        List<int> needs = (handInOnly ? s.RequiredItems.Except(s.TurnInItems) : s.TurnInItems.Concat(s.RequiredItems))
            .Distinct().ToList();
        if (needs.Count > 0)
            segments.Add("(" + string.Join(", ", needs.Select(id => ItemName(gameData, id))) + " required)");
        if (AlignmentNote(s) is { } alignment) segments.Add(alignment);

        if (handInOnly)
        {
            segments.Add("turn in " + string.Join(", ", s.TurnInItems.Select(id => ItemName(gameData, id))));
        }
        else if (hasCommand)
        {
            segments.Add($"`{s.Command!.Trim()}`");
            if (granted.Length > 0) segments.Add($"(get {granted})");
        }
        else if (killTargets.Count > 0)
        {
            // A target a room command summons says what to type there (`lift latch`).
            foreach (string summon in killTargets.Select(m => QuestSummons.CommandFor(gameData, m)).OfType<string>().Distinct())
                segments.Add($"`{summon.Trim()}`");
            string name = string.Join(" or ", killTargets.Select(m => MonsterName(gameData, m)).Distinct());
            segments.Add(granted.Length > 0 ? $"kill {name} (get {granted})" : $"kill {name}");
        }
        else if (granted.Length > 0)
        {
            segments.Add($"obtain {granted}");
        }

        if (!string.IsNullOrWhiteSpace(s.Note)) segments.Add($"({s.Note})");

        return segments.Count > 0 ? string.Join(" ", segments) : null;
    }

    // A step's alignment guard as the draft writes it, "(alignment -51 or less: Good or
    // better)": the evil points it admits, and the who titles they cover when Paradigm's
    // and Stock's bands agree on them (Fiend starts at 300 on Paradigm, 210 on Stock).
    // A bound inside a title's band says where it falls ("Outlaw from 60"). Null for a
    // step with no guard.
    public static string? AlignmentNote(QuestStep s)
    {
        if (s.EvilAtLeast is null && s.EvilAtMost is null) return null;
        string range = (s.EvilAtLeast, s.EvilAtMost) switch
        {
            ({ } lo, { } hi) => string.Create(CultureInfo.InvariantCulture, $"{lo} to {hi}"),
            ({ } lo, null) => string.Create(CultureInfo.InvariantCulture, $"{lo} or more"),
            (null, { } hi) => string.Create(CultureInfo.InvariantCulture, $"{hi} or less"),
            _ => string.Empty,
        };
        string? paradigm = AlignmentTitles(s.EvilAtLeast, s.EvilAtMost, RealmType.ParaMud);
        string? stock = AlignmentTitles(s.EvilAtLeast, s.EvilAtMost, RealmType.Stock);
        return paradigm is not null && paradigm == stock ? $"(alignment {range}: {paradigm})" : $"(alignment {range})";
    }

    private static readonly string[] AlignmentLadder = ["Saint", "Good", "Neutral", "Seedy", "Outlaw", "Criminal", "Villain", "Fiend"];

    private static string? AlignmentTitles(int? atLeast, int? atMost, RealmType realm)
    {
        if (atLeast is int a && atMost is int b && a > b) return null;
        string low = atLeast is int lo ? AlignmentBands.TitleForEvilPoints(lo, realm) : AlignmentLadder[0];
        string high = atMost is int hi ? AlignmentBands.TitleForEvilPoints(hi, realm) : AlignmentLadder[^1];
        string lowPart = atLeast is int l && EvilPointRange.ForTitle(low, realm) is { } lowBand && l > lowBand.Lo
            ? string.Create(CultureInfo.InvariantCulture, $"{low} from {l}") : low;
        string highPart = atMost is int h && EvilPointRange.ForTitle(high, realm) is { } highBand && h < highBand.Hi
            ? string.Create(CultureInfo.InvariantCulture, $"{high} to {h}") : high;
        if (low == high) return atLeast is null ? highPart : lowPart;
        if (atMost is null) return $"{lowPart} or worse";
        if (atLeast is null) return $"{highPart} or better";
        return $"{lowPart} to {highPart}";
    }

    // The Called-From location's room coordinates as space-joined (map/room) link
    // tokens — every room in a multi-room list, so each renders as its own walk-to
    // link. Empty when the location names no room (a Monster / Spell / Textblock ref).
    private static string RoomLinks(string? location) =>
        string.IsNullOrWhiteSpace(location)
            ? string.Empty
            : string.Join(" ", RoomRef().Matches(location)
                .Select(m => string.Create(CultureInfo.InvariantCulture, $"({m.Groups[1].Value}/{m.Groups[2].Value})")));

    // A kill or ask step's room link(s): every room the quest places the monster in,
    // as space-joined (map/room) tokens, drawn from the pre-built placement map so no
    // per-step room scan happens. Empty when the monster has no resolved placement —
    // the kill step then renders room-less rather than offering a dead link.
    private static string MonsterRoomLinks(int monster,
        IReadOnlyDictionary<int, IReadOnlyList<RoomKey>>? monsterRooms) =>
        monsterRooms is not null && monsterRooms.TryGetValue(monster, out IReadOnlyList<RoomKey>? keys)
            ? string.Join(" ", keys.Select(k =>
                string.Create(CultureInfo.InvariantCulture, $"({k.Map}/{k.Room})")))
            : string.Empty;

    // The step's monster anchor, if any: a "Monster #N" location. A monster step
    // carrying an "ask <npc> ..." command is an NPC dialogue step re-anchored on that
    // NPC by QuestStepGraph so the guide can link its room.
    private static bool TryMonsterRef(string? location, out int number)
    {
        number = 0;
        if (string.IsNullOrWhiteSpace(location)) return false;
        Match m = MonsterRef().Match(location);
        return m.Success && int.TryParse(m.Groups[1].Value, out number);
    }

    private static string MonsterName(GameDataCache gameData, int number) =>
        gameData.FindNameByNumber("Monsters", number)
        ?? string.Create(CultureInfo.InvariantCulture, $"monster #{number}");

    // Item display name by id, falling back to #id when the active set has no such row.
    public static string ItemName(GameDataCache gameData, int id) =>
        gameData.FindNameByNumber("Items", id)
        ?? string.Create(CultureInfo.InvariantCulture, $"#{id}");

    // The crawler's auto-draft followable steps for a quest, one markdown line per
    // give-step in order — each a checkbox line "[] {step}" (the seed guides carry no
    // flag/order prefix, so the draft matches them) so the Quest Status tab renders it
    // as a tickable item and the editor pre-fills it verbatim. For a multi-part band
    // only the give-steps of the band's tier are emitted (DraftRange); a single-part
    // quest (range 0/0) emits every step. Empty when the flag drafts no steps.
    //
    // itemSources / itemDrops let the draft add a line for fetching an item a step needs
    // that no earlier step hands over (QuestItemGathering); without them those items are
    // only named on the step.
    public static IReadOnlyList<string> StepLines(GameDataCache gameData, CrawledQuest q,
        IReadOnlyDictionary<int, IReadOnlyList<RoomKey>>? monsterRooms = null,
        ItemSourceIndex? itemSources = null, MonsterDropIndex? itemDrops = null, int? classId = null)
        => StepEntries(gameData, q, monsterRooms, itemSources, itemDrops, classId).Select(e => e.Line).ToList();

    // The note a later tier of a multi-part quest opens with, as the guides head one
    // ("-MUST COMPLETE MAGEBANE PORTION FIRST-"): its steps check the flag at the values
    // the tier before it leaves. Null for a single-part quest or a first tier. titleOf
    // names a tier the way the journal does. A plain line, not a checkbox, so the draft's
    // checkbox numbering is untouched.
    public static string? PriorTierLine(GameDataCache gameData, CrawledQuest q, Func<CrawledQuest, string> titleOf)
    {
        ArgumentNullException.ThrowIfNull(titleOf);
        if (q.BandOrdinal <= 1) return null;
        CrawledQuest? prior = QuestCrawler.Crawl(gameData, null)
            .FirstOrDefault(c => c.Flag == q.Flag && c.BandOrdinal == q.BandOrdinal - 1);
        return prior is null ? null : $"-Complete {titleOf(prior)} first-";
    }

    // StepLines with each line's give-step Order alongside — the flag value that step
    // sets, so a live flag read can say which checklist lines it proves done. A gather
    // line carries the Order of the step it fetches for: that step done, it was too.
    public static IReadOnlyList<(int Order, string Line)> StepEntries(GameDataCache gameData, CrawledQuest q,
        IReadOnlyDictionary<int, IReadOnlyList<RoomKey>>? monsterRooms = null,
        ItemSourceIndex? itemSources = null, MonsterDropIndex? itemDrops = null, int? classId = null)
    {
        var lines = new List<(int Order, string Line)>();
        foreach ((_, int order, string? body, _, _, _) in DraftSteps(gameData, q, monsterRooms, itemSources, itemDrops, classId))
        {
            // A pure flag-advance (no room, command, kill or item) carries nothing the
            // player can act on, so it's dropped from the draft rather than listed as an
            // opaque "Step N" — the seed guides list actions, not narrative ticks.
            if (body is null) continue;
            lines.Add((order, string.Create(CultureInfo.InvariantCulture, $"[] {body}")));
        }
        return lines;
    }

    // A guide's step lines with what the drafted step they match says and they leave
    // out: what it hands over, "(get …)" (the shipped guides list `ask annora foe` and
    // `hurl egg` but not the cloak or the phoenix feather they give), and the alignment
    // it asks for, "(alignment …)". A guide line matches a drafted step of the same tier
    // by its command (an ask by its keyword and the NPC words the guide uses), or by the
    // monster a "kill <monster>" line names. The drafted step is the character's class's,
    // so a per-class reward reads as the class's own. A line that already says either
    // keeps its own.
    public static string WithDraftNotes(GameDataCache gameData, CrawledQuest q, string guide,
        ItemSourceIndex? itemSources = null, MonsterDropIndex? itemDrops = null, int? classId = null)
    {
        var notes = new List<(string? Command, IReadOnlyList<string> Kills, string? Items, string? Alignment)>();
        IReadOnlyList<QuestStep> steps = ClassFirst(QuestStepGraph.Build(gameData, q.Flag, q.ProgressByValue), q.ProgressByValue, classId);
        (int Start, int End)? range = DraftRange(q);
        foreach (QuestStep st in QuestItemGathering.Draft(gameData, steps, q.ProgressByValue, itemSources, itemDrops,
                     TierOf(gameData, q.Flag)))
        {
            if (range is { } r && (st.Order < r.Start || st.Order > r.End)) continue;
            string? items = st.GrantedItems.Count == 0 ? null
                : string.Join(", ", st.GrantedItems.Select(id => ItemName(gameData, id)));
            string? alignment = AlignmentNote(st);
            if (items is null && alignment is null) continue;
            bool hasCommand = !string.IsNullOrWhiteSpace(st.Command);
            IEnumerable<int> killed = st.Droppers ?? QuestDeathSpells.KilledAt(gameData, st);
            notes.Add((hasCommand ? st.Command!.Trim() : null,
                killed.Select(m => MonsterName(gameData, m)).ToList(), items, alignment));
        }
        if (notes.Count == 0) return guide;

        var lines = guide.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            string? command = SplitStepLinks(line).Select(seg => seg.Command).FirstOrDefault(c => c is not null);
            Match kill = command is null ? KillName().Match(line) : Match.Empty;
            bool Matches((string? Command, IReadOnlyList<string> Kills, string? Items, string? Alignment) n) =>
                command is not null ? n.Command is { } drafted && SameCommand(command, drafted)
                : kill.Success && n.Kills.Any(k => string.Equals(k, kill.Groups[1].Value.Trim(), StringComparison.OrdinalIgnoreCase));

            if (!line.Contains("(get ", StringComparison.OrdinalIgnoreCase)
                && notes.FirstOrDefault(n => n.Items is not null && Matches(n)).Items is { } items)
            {
                // A guide that names the drop already, "kill queen ant (unfertilized eggs)",
                // has it marked as what the step hands over rather than said twice.
                Match named = Regex.Match(line, $@"\(({Regex.Escape(items)}s?)\)", RegexOptions.IgnoreCase);
                line = named.Success
                    ? line[..named.Index] + $"(get {named.Groups[1].Value})" + line[(named.Index + named.Length)..]
                    : line.TrimEnd() + $" (get {items})";
            }
            if (!line.Contains("(alignment ", StringComparison.OrdinalIgnoreCase)
                && notes.FirstOrDefault(n => n.Alignment is not null && Matches(n)).Alignment is { } alignment)
                line = line.TrimEnd() + " " + alignment;
            lines[i] = line;
        }
        return string.Join("\n", lines);
    }

    // A guide's command and a drafted one name the same step: the same words, or for an
    // ask the same keyword with every NPC word the guide uses in the drafted NPC's name
    // (`ask annora foe` and `ask chancellor annora foe`).
    private static bool SameCommand(string guide, string drafted)
    {
        string[] g = guide.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string[] d = drafted.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (g.SequenceEqual(d)) return true;
        return g.Length >= 3 && d.Length >= 3 && g[0] == "ask" && d[0] == "ask" && g[^1] == d[^1]
            && g[1..^1].All(w => d[1..^1].Contains(w));
    }

    [GeneratedRegex(@"\bkill\s+([^()]+?)(?:\s*\(|$)", RegexOptions.IgnoreCase)]
    private static partial Regex KillName();

    // What a quest's first drafted step needs on hand, by name. The draft puts a fetch
    // ahead of any item it finds a source for (QuestItemGathering), so what the first
    // step still needs is what the character must carry to start the quest at all
    // (Smash's quest token). Empty when the first step needs nothing.
    public static IReadOnlyList<string> StartItems(GameDataCache gameData, CrawledQuest q,
        ItemSourceIndex? itemSources = null, MonsterDropIndex? itemDrops = null, int? classId = null)
    {
        IReadOnlyList<QuestStep> steps = ClassFirst(QuestStepGraph.Build(gameData, q.Flag, q.ProgressByValue), q.ProgressByValue, classId);
        IReadOnlyList<QuestStep> drafted = QuestItemGathering.Draft(gameData, steps, q.ProgressByValue, itemSources, itemDrops,
            TierOf(gameData, q.Flag));
        (int Start, int End)? range = DraftRange(q);
        foreach (QuestStep s in drafted)
        {
            if (range is { } r && (s.Order < r.Start || s.Order > r.End)) continue;
            if (StepOrNull(gameData, s) is null) continue;
            return s.TurnInItems.Concat(s.RequiredItems).Distinct().Select(id => ItemName(gameData, id)).ToList();
        }
        return Array.Empty<string>();
    }

    // The items a quest's draft names, by name: what its steps need, take and hand over,
    // and the chest a gather line says an item comes from. A quest's own item wins over
    // another of the same name (Anomaly has two "naga tail"s, and the quest takes the
    // second).
    public static IReadOnlyDictionary<string, int> ItemNumbers(GameDataCache gameData, CrawledQuest q,
        ItemSourceIndex? itemSources = null, MonsterDropIndex? itemDrops = null, int? classId = null)
    {
        var byName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        IReadOnlyList<QuestStep> steps = ClassFirst(QuestStepGraph.Build(gameData, q.Flag, q.ProgressByValue), q.ProgressByValue, classId);
        foreach (QuestStep s in QuestItemGathering.Draft(gameData, steps, q.ProgressByValue, itemSources, itemDrops,
                     TierOf(gameData, q.Flag)))
        {
            foreach (int id in s.RequiredItems.Concat(s.TurnInItems).Concat(s.GrantedItems))
                byName.TryAdd(ItemName(gameData, id), id);
            if (s.Gathers && itemSources is not null)
                foreach (int id in s.GrantedItems)
                    if (itemSources.ContainersOf(id) is { Count: > 0 } chests)
                        byName.TryAdd(chests[0].ContainerName, chests[0].ContainerItemId);
        }
        return byName;
    }

    // The item a guide names, for a name the quest's own items don't cover: the one in
    // the game when several share the name, else the first. Null when no item has it.
    public static int? ItemNumber(GameDataCache gameData, string name) =>
        gameData.Derived("quest item numbers by name", () => IndexItemNames(gameData))
            .TryGetValue(name.Trim(), out int id) ? id : null;

    private static Dictionary<string, int> IndexItemNames(GameDataCache gameData)
    {
        var byName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (gameData.GetTable("Items") is not { } items) return byName;
        var inGame = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (GameRow row in items.Rows)
        {
            if (!row.TryGetProperty("Name", out GameValue n) || n.ValueKind != System.Text.Json.JsonValueKind.String
                || n.GetString() is not { Length: > 0 } name) continue;
            if (!row.TryGetProperty("Number", out GameValue num) || num.ValueKind != System.Text.Json.JsonValueKind.Number
                || !num.TryGetInt32(out int id)) continue;
            bool live = row.TryGetProperty("In Game", out GameValue g) && g.ValueKind == System.Text.Json.JsonValueKind.Number
                && g.TryGetInt32(out int flag) && flag != 0;
            if (byName.TryAdd(name, id)) { if (live) inGame.Add(name); }
            else if (live && inGame.Add(name)) byName[name] = id;
        }
        return byName;
    }

    // The give-steps a tier's draft lists, inclusive; null for a single-part quest. A
    // give-step ladder's tier gate (StepRangeStart of the next tier) is the reward
    // hand-in of the tier before it — the Good ladder's `ask annora return` at 6 — so the
    // draft ends each tier with it, as the hand-written guides do (user, 2026-10-17), and
    // the next tier opens after it. StepRangeStart / StepRangeEnd themselves are left
    // alone: the tier's complete value and the flag sync read them. A value ladder keeps
    // its own span.
    private static (int Start, int End)? DraftRange(CrawledQuest q)
    {
        if (q.StepRangeEnd <= 0) return null;
        if (q.ProgressByValue || q.BandOrdinal <= 0) return (q.StepRangeStart, q.StepRangeEnd);
        int start = q.BandOrdinal == 1 ? q.StepRangeStart : q.StepRangeStart + 1;
        int end = q.StepRangeEnd == int.MaxValue ? int.MaxValue : q.StepRangeEnd + 1;
        return (start, end);
    }

    // Which of a flag's tiers a give-step is drafted in: the tier ordinal whose
    // DraftRange holds it, 0 for a single-part quest, -1 past every tier.
    private static Func<int, int> TierOf(GameDataCache gameData, int flag)
    {
        List<(int Ordinal, (int Start, int End) Range)> tiers = QuestCrawler.Crawl(gameData, null)
            .Where(c => c.Flag == flag && DraftRange(c) is not null)
            .Select(c => (c.BandOrdinal, DraftRange(c)!.Value))
            .ToList();
        if (tiers.Count == 0) return _ => 0;
        return order =>
        {
            foreach ((int ordinal, (int start, int end)) in tiers)
                if (order >= start && order <= end) return ordinal;
            return -1;
        };
    }

    // Every step the draft considers for a quest's flag, in checklist order: its place in
    // the flag's whole draft, its body (null when it has nothing followable), whether
    // the draft had a line for it before kill steps were read off the death-spell chain,
    // whether it is a gather line (the draft had none of those before them either), and
    // whether revision 1 had a line for it: that draft read no ask straight off an NPC's
    // keyword block (QuestStep.StraightAskFrom), no Anomaly monster death script
    // (QuestDeathSpells.KilledAt, off QuestStep.Block) and no kill hook (QuestStep.KillHooks).
    // range filters to one tier's span; null takes every step.
    private static IEnumerable<(int Position, int Order, string? Body, bool HadLineBefore, bool Gathers, bool HadLineInRevision1)> DraftSteps(
        GameDataCache gameData, int flag, bool byAbilityValue, (int Start, int End)? range,
        IReadOnlyDictionary<int, IReadOnlyList<RoomKey>>? monsterRooms,
        ItemSourceIndex? itemSources, MonsterDropIndex? itemDrops, int? classId = null)
    {
        IReadOnlyList<QuestStep> steps = ClassFirst(QuestStepGraph.Build(gameData, flag, byAbilityValue), byAbilityValue, classId);
        IReadOnlyList<QuestStep> drafted = QuestItemGathering.Draft(gameData, steps, byAbilityValue, itemSources, itemDrops,
            TierOf(gameData, flag));
        for (int position = 0; position < drafted.Count; position++)
        {
            QuestStep s = drafted[position];
            if (range is { } r && (s.Order < r.Start || s.Order > r.End)) continue;
            IEnumerable<QuestStep>? sameStep = byAbilityValue || s.Gathers
                ? null : steps.Where(o => !o.Gathers && o.Order == s.Order);
            string? body = StepOrNull(gameData, s, monsterRooms, sameStep);
            QuestStep revision1 = s.StraightAskFrom is { } from
                ? s with { Command = null, Location = from, StraightAskFrom = null, Block = 0, KillHooks = null }
                : s with { Block = 0, KillHooks = null };
            yield return (position, s.Order, body, !s.Gathers && HadLineBeforeKillSteps(revision1), s.Gathers,
                StepOrNull(gameData, revision1, monsterRooms, sameStep) is not null);
        }
    }

    private static IEnumerable<(int Position, int Order, string? Body, bool HadLineBefore, bool Gathers, bool HadLineInRevision1)> DraftSteps(
        GameDataCache gameData, CrawledQuest q, IReadOnlyDictionary<int, IReadOnlyList<RoomKey>>? monsterRooms,
        ItemSourceIndex? itemSources, MonsterDropIndex? itemDrops, int? classId = null)
        => DraftSteps(gameData, q.Flag, q.ProgressByValue, DraftRange(q), monsterRooms, itemSources, itemDrops, classId);

    // The steps with the character's class's line first at each give-step, so the one the
    // draft keeps there (QuestItemGathering.Draft) is the class's own: Good 4's hand-in
    // gives each class its own cloak, and listed in the data's order a Paladin read the
    // Warrior's. Only the order within a give-step changes, so the draft has as many
    // lines as before and saved ticks stay on their steps. The value axis keeps every
    // line, and an unknown class keeps the data's order.
    private static IReadOnlyList<QuestStep> ClassFirst(IReadOnlyList<QuestStep> steps, bool byAbilityValue, int? classId) =>
        byAbilityValue || classId is not int cls
            ? steps
            : steps.OrderBy(s => s.Order)
                .ThenBy(s => s.Gathers ? 0 : 1)
                .ThenBy(s => s.ClassId is int c && c != cls ? 1 : 0)
                .ToList();

    // Whether the draft listed this step when a kill was only told from a "Monster #N"
    // location: anything with a command, a room or monster to link, or an item changing
    // hands. A step off a death spell with none of those was left out then.
    private static bool HadLineBeforeKillSteps(QuestStep s) =>
        !string.IsNullOrWhiteSpace(s.Command)
        || TryMonsterRef(s.Location, out _)
        || RoomLinks(s.Location).Length > 0
        || s.GrantedItems.Count > 0 || s.TurnInItems.Count > 0 || s.RequiredItems.Count > 0;

    // For step ticks saved against an older draft of one quest flag: where each of that
    // draft's checkboxes, (tier, number), sits in today's, keyed by the old (tier,
    // number). A step whose line is gone is absent. The older drafts are the one from
    // before the kill lines (sinceKillSteps) and revision 0, before the gather lines,
    // both of which ran every tier over StepRangeStart..StepRangeEnd; revision 1 added
    // the gather lines and ended each tier with its reward hand-in, which moves that line
    // onto the tier before (DraftRange); today's also reads an ask straight off an NPC's
    // keyword block and an Anomaly monster's death script or kill hook, which give a line
    // to a step none of those drafts had one for. A drop fetched on such a kill was a line
    // of its own ahead of the step that takes the item; its tick is placed at the kill,
    // which is the same number while no listed line stands between the two. The gather
    // lines count in today's numbering whatever indexes were at hand, so the caller passes
    // the ones the Quest tab drafts with.
    public static IReadOnlyDictionary<(int Step, int Index), (int Step, int Index)> CheckboxMoves(
        GameDataCache gameData, int flag, bool sinceKillSteps, int fromRevision,
        ItemSourceIndex? itemSources = null, MonsterDropIndex? itemDrops = null)
    {
        List<CrawledQuest> tiers = QuestCrawler.Crawl(gameData, null).Where(c => c.Flag == flag).ToList();
        var now = new Dictionary<int, (int Step, int Index)>();
        foreach (CrawledQuest tier in tiers)
        {
            int index = 0;
            foreach (var e in DraftSteps(gameData, tier, null, itemSources, itemDrops))
                if (e.Body is not null) now[e.Position] = (tier.Step, index++);
        }

        var moves = new Dictionary<(int Step, int Index), (int Step, int Index)>();
        foreach (CrawledQuest tier in tiers)
        {
            bool hadGathers = !sinceKillSteps && fromRevision >= 1;
            (int Start, int End)? oldRange = hadGathers ? DraftRange(tier)
                : tier.StepRangeEnd > 0 ? (tier.StepRangeStart, tier.StepRangeEnd) : null;
            int index = 0;
            foreach (var e in DraftSteps(gameData, tier.Flag, tier.ProgressByValue, oldRange, null, itemSources, itemDrops))
            {
                bool wasLine = sinceKillSteps ? e.HadLineBefore
                    : hadGathers ? e.HadLineInRevision1
                    : !e.Gathers && e.HadLineInRevision1;
                if (!wasLine) continue;
                if (now.TryGetValue(e.Position, out (int Step, int Index) target)) moves[(tier.Step, index)] = target;
                index++;
            }
        }
        return moves;
    }

    // Parse user-or-crawler step markdown into render rows. Each non-blank line is one
    // row: a leading [] / [ ] / [x] marker makes it a tickable checkbox whose label is
    // the text after the marker; a line with no marker is a plain, non-tickable label.
    // Blank lines are skipped.
    public static IEnumerable<(bool Checkable, string Text)> ParseStepLines(string steps)
    {
        if (string.IsNullOrEmpty(steps)) yield break;
        foreach (string raw in steps.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;
            Match m = CheckboxMarker().Match(line);
            if (m.Success)
                yield return (true, line[m.Length..].TrimStart());
            else
                yield return (false, line);
        }
    }

    // Leading checkbox marker: "[", optional whitespace, optional x/X, optional
    // whitespace, "]". The text after it is the row label.
    [GeneratedRegex(@"^\[\s*[xX]?\s*\]")]
    private static partial Regex CheckboxMarker();

    // Which checkbox lines of a written checklist (a shipped guide, or the user's own) a
    // live flag read proves done, by checkbox index. A written line has no give-step order
    // of its own, so it takes the order of the drafted step it names: the same quoted
    // command, as written or as a player shortens it (Shortens), or a kill of the same
    // monster. A guide runs in the quest's order, so a line names a step only at or past
    // the value the lines above it have reached, and a step the draft lists at several
    // values is taken in that order; a name that would point back is a helper used again
    // (`ask jorah transport`) or another NPC's keyword, and names nothing here. A line
    // that names no drafted step (a place to go, an item to collect) is preparation for
    // the next line that does and takes that line's order, as a gather line does in the
    // draft (StepEntries). A line after the last one named is never proven: nothing the
    // flag says is about it. So a line is ticked late at worst, never early.
    public static IReadOnlySet<int> ProvenDone(string written, IReadOnlyList<(int Order, string Line)> draft, int flagValue)
    {
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(draft);
        // Each drafted step by what a guide would call it, with the values it is listed at.
        var orders = new Dictionary<string, SortedSet<int>>(StringComparer.OrdinalIgnoreCase);
        List<string> commands = new(), monsters = new();
        void Know(string key, int order, List<string> kind)
        {
            if (!orders.TryGetValue(key, out SortedSet<int>? at))
            {
                orders[key] = at = new SortedSet<int>();
                kind.Add(key);
            }
            at.Add(order);
        }
        foreach ((int order, string line) in draft)
        {
            foreach ((_, _, string? command) in SplitStepLinks(line))
                if (command is not null) Know(Squeeze(command), order, commands);
            foreach (string name in DraftKill().Match(line).Groups["names"].Value.Split(" or ", StringSplitOptions.RemoveEmptyEntries))
                if (Squeeze(name) is { Length: > 0 } monster) Know(KillOf + monster, order, monsters);
        }

        var lineOrders = new List<int?>();
        var used = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        // The highest order a line of the guide has been given so far: a guide runs in
        // the quest's order, so a later line names a step at or past it.
        int reached = int.MinValue;
        foreach ((bool checkable, string text) in ParseStepLines(written))
        {
            if (!checkable) continue;
            string label = Squeeze(text);
            IEnumerable<string> named = SplitStepLinks(text).Select(s => s.Command).OfType<string>().Select(Squeeze)
                .SelectMany(c => orders.ContainsKey(c) ? new[] { c } : commands.Where(d => Shortens(c, d)));
            if (KillWord().IsMatch(label))
                named = named.Concat(monsters.Where(m => HasWords(label, m[KillOf.Length..])));
            int? order = null;
            foreach (string key in named.Distinct(StringComparer.OrdinalIgnoreCase).ToList())
            {
                // The first value of the step no earlier line has been given, at or past
                // where the guide has got to.
                int after = used.TryGetValue(key, out int last) ? last : int.MinValue;
                if (orders[key].Where(o => o > after && o >= reached).Cast<int?>().FirstOrDefault() is not int mine) continue;
                used[key] = mine;
                // A line that names two steps is done when the later one is.
                order = order is int sofar && sofar > mine ? sofar : mine;
            }
            lineOrders.Add(order);
            if (order is int given && given > reached) reached = given;
        }

        var proven = new HashSet<int>();
        int? next = null;
        for (int i = lineOrders.Count - 1; i >= 0; i--)
        {
            next = lineOrders[i] ?? next;
            if (next is int order && order <= flagValue) proven.Add(i);
        }
        return proven;
    }

    private const string KillOf = "kill ";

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

    // Whether a label holds a name as whole words: "orc" is not in "sorcerer".
    private static bool HasWords(string label, string name)
    {
        for (int at = label.IndexOf(name, StringComparison.OrdinalIgnoreCase); at >= 0;
             at = label.IndexOf(name, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            int end = at + name.Length;
            if ((at == 0 || !char.IsLetterOrDigit(label[at - 1])) && (end == label.Length || !char.IsLetterOrDigit(label[end])))
                return true;
        }
        return false;
    }

    // One space between words, none round them: a guide's spacing isn't the draft's.
    private static string Squeeze(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // The monsters a drafted line kills, as StepOrNull writes them: "kill a or b (drop)".
    [GeneratedRegex(@"\bkill (?<names>[^()`]+)")]
    private static partial Regex DraftKill();

    [GeneratedRegex(@"\bkill\b", RegexOptions.IgnoreCase)]
    private static partial Regex KillWord();

    // Split a step label into render segments, isolating the two clickable token
    // kinds so the view can wrap each in a link: a (map/room) coordinate (e.g.
    // (5/297)) carries the parsed RoomKey for a walk-to link; a quoted command
    // carries the unquoted command text for a send-to-game link. Backticks
    // (`ask jorah transport`) are the guides' and the draft's own mark; a
    // single-quoted 'ask jorah transport' is the older one, still in many saved
    // guides; and a write-up pasted from elsewhere quotes with "…" or “…”, which
    // count only for two words or more that don't end a sentence, so a quoted word
    // or a quoted reply stays prose. Surrounding prose stays as plain segments (both
    // null). A coordinate whose numbers don't fit a positive int, or an empty quote,
    // is left folded into the prose. Returns a single plain segment when the label
    // holds no token, and an empty list for empty input.
    public static IReadOnlyList<(string Text, RoomKey? Room, string? Command)> SplitStepLinks(string text)
    {
        var segments = new List<(string Text, RoomKey? Room, string? Command)>();
        if (string.IsNullOrEmpty(text)) return segments;

        int pos = 0;
        foreach (Match m in StepLink().Matches(text))
        {
            if (m.Groups["map"].Success)
            {
                // Non-positive or over-range coordinate: not a real room — leave the
                // token in the prose run rather than offering a dead link.
                if (!int.TryParse(m.Groups["map"].Value, out int map)
                    || !int.TryParse(m.Groups["room"].Value, out int room)
                    || map <= 0 || room <= 0)
                    continue;

                if (m.Index > pos) segments.Add((text[pos..m.Index], null, null));
                segments.Add((m.Value, new RoomKey(map, room), null));
                pos = m.Index + m.Length;
            }
            else // a quoted command
            {
                string command = m.Groups["cmd"].Value.Trim();
                if (command.Length == 0) continue;   // empty quote — leave in prose

                if (m.Index > pos) segments.Add((text[pos..m.Index], null, null));
                segments.Add((m.Value, null, command));
                pos = m.Index + m.Length;
            }
        }
        if (pos < text.Length) segments.Add((text[pos..], null, null));
        return segments;
    }

    // Split a prose run of a step into the items it needs, "(… required)", the items it
    // hands over, "(get …)", the chest an item comes out of, "(from …)", the alignment it
    // asks for, "(alignment …)", and the prose between, so the step card shows each as a chip. The parentheses are dropped from an
    // item run; everything else is kept.
    public static IReadOnlyList<(string Text, QuestStepLinkKind Kind)> SplitItemNotes(string text)
    {
        var parts = new List<(string, QuestStepLinkKind)>();
        int pos = 0;
        foreach (Match m in ItemNote().Matches(text))
        {
            if (m.Index > pos) AddProse(text[pos..m.Index]);
            parts.Add(m.Groups["needs"].Success ? (m.Groups["needs"].Value.Trim(), QuestStepLinkKind.Needs)
                : m.Groups["gets"].Success ? (m.Groups["gets"].Value.Trim(), QuestStepLinkKind.Gets)
                : m.Groups["from"].Success ? (m.Groups["from"].Value.Trim(), QuestStepLinkKind.From)
                : (m.Groups["align"].Value.Trim(), QuestStepLinkKind.Alignment));
            pos = m.Index + m.Length;
        }
        if (pos < text.Length) AddProse(text[pos..]);
        return parts;

        void AddProse(string prose)
        {
            if (!string.IsNullOrWhiteSpace(prose)) parts.Add((prose.Trim(), QuestStepLinkKind.None));
        }
    }

    [GeneratedRegex(@"\((?<needs>[^()]+?) required\)|\(get (?<gets>[^()]+)\)|\(from (?<from>[^()]+)\)|\((?<align>alignment [^()]+)\)")]
    private static partial Regex ItemNote();

    // A clickable quest-step token: a (map/room) coordinate (walk link) or a quoted
    // command (send-to-game link). A backtick run is taken whole, apostrophes and all.
    // The single-quote arm requires the quotes to sit on non-letter boundaries so a
    // prose apostrophe (don't, they're, Jorah's) never opens a bogus quoted run, and
    // an internal apostrophe ends the token. The double-quote arms want a space inside
    // and no trailing . ! ? or comma (see SplitStepLinks).
    [GeneratedRegex(@"\((?<map>\d+)/(?<room>\d+)\)"
        + @"|`(?<cmd>[^`]+)`"
        + @"|(?<![A-Za-z])'(?<cmd>[^']+?)'(?![A-Za-z])"
        + "|\"(?<cmd>[^\"\\s][^\"]*\\s[^\"]*[^\".!?,\\s])\""
        + "|\u201C(?<cmd>[^\u201D\\s][^\u201D]*\\s[^\u201D]*[^\u201D.!?,\\s])\u201D")]
    private static partial Regex StepLink();

    // "Room 9/1259" inside a Called-From string — a location's room reference.
    [GeneratedRegex(@"Room\s+(\d+)/(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex RoomRef();

    // "Monster #39" inside a Called-From string — a monster-sourced chain.
    [GeneratedRegex(@"Monster\s+#(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex MonsterRef();
}
