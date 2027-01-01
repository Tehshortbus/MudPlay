using System.Globalization;
using System.Text.RegularExpressions;

namespace MudPlay.Game.Combat;

// The lines a Paradigm realm with personal boss spawns prints about boss marks
// (GAME_MECHANICS "Personal boss spawns, marks and lootboxes"). The mark, natural-kill
// and summon-charge lines are word-wrapped at 80 columns, so BossSpawnWatcher joins a
// row that starts one with the rows that finish it before reading it here.
public static partial class BossSpawnLines
{
    // `You cannot engage the <monster> again so soon! (<time> remaining)`: an attack,
    // a hostile spell or an area spell refused for a marked monster.
    public static bool TryEngageRefused(string line, out string monster, out TimeSpan left) =>
        TryMonsterAndTime(EngageRefused().Match(line), out monster, out left);

    public static bool IsHealingBlocked(string line) =>
        line.TrimEnd() == "A dark force prevents your healing magic here!";

    // `You are marked by the death of the <monster> for <time>.`, or, for a later form
    // of a boss with several, `… and cannot engage any stage for <time>.`
    public static bool TryMarked(string line, out string monster, out TimeSpan left) =>
        TryMonsterAndTime(Marked().Match(line), out monster, out left);

    // `Natural kill! <monster> can respawn in <time>.`: the kill restarted the boss's
    // own regen timer.
    public static bool TryNaturalKill(string line, out string monster, out TimeSpan left) =>
        TryMonsterAndTime(NaturalKill().Match(line), out monster, out left);

    // `A lootbox for <Name> materializes on the ground!`
    public static bool TryLootboxAppeared(string line, out string owner)
    {
        Match m = LootboxAppeared().Match(line.TrimEnd());
        owner = m.Success ? m.Groups["name"].Value : string.Empty;
        return m.Success;
    }

    // `You have earned a summoning charge.`, which a full bank carries on past (so only
    // its start is matched), and `You expend a summoning charge.  (<n> remaining)`.
    public static bool IsSummonCharge(string line) => SummonCharge().IsMatch(line.TrimEnd());

    // `spawns`: `Active boss spawn flags:` and a row per mark (the monster padded to a
    // column, then <time>), or `You have no active boss spawn flags.`; then, on a realm
    // with summon charges, an empty line and the charge part, whose timer row reads
    // like a mark. So the marks end at the first empty line.
    public const string SpawnsHeader = "Active boss spawn flags:";
    public const string SpawnsNone = "You have no active boss spawn flags.";

    public static bool IsSpawnsHeader(string line) => line.Trim() == SpawnsHeader;

    public static bool IsSpawnsNone(string line) => line.Trim() == SpawnsNone;

    // The charge part's heading. Before 2026-12-31 it was `Summon charges: <n>/<max>`,
    // with no empty line ahead of it.
    public static bool IsSpawnsCharges(string line) => SpawnsCharges().IsMatch(line.Trim());

    public static bool TrySpawnsRow(string line, out string monster, out TimeSpan left) =>
        TryMonsterAndTime(SpawnsRow().Match(line.Trim()), out monster, out left);

    // The charge part's `Next timed charge in:` row: its <time>, or null for `Now!`, and
    // the bracket text after it (empty when there is none).
    public static bool TryNextTimedCharge(string line, out TimeSpan? left, out string note)
    {
        Match m = NextTimedCharge().Match(line.Trim());
        left = null;
        note = string.Empty;
        if (!m.Success) return false;
        if (!m.Groups["now"].Success)
        {
            if (!EngineTimeLeft.TryParse(m.Groups["time"].Value, out TimeSpan t)) return false;
            left = t;
        }
        note = m.Groups["note"].Value;
        return true;
    }

    // `Banked summon charges: <n>/<max>` (banked) and `Total available summon charges:
    // <n>/<max>`.
    public static bool TryChargeCount(string line, out bool banked, out int have, out int max)
    {
        Match m = ChargeCount().Match(line.Trim());
        banked = m.Success && m.Groups["kind"].Value == "Banked";
        have = m.Success ? int.Parse(m.Groups["have"].Value, CultureInfo.InvariantCulture) : 0;
        max = m.Success ? int.Parse(m.Groups["max"].Value, CultureInfo.InvariantCulture) : 0;
        return m.Success;
    }

    // A row that opens one of the wrapped lines and doesn't finish it.
    public static bool OpensWrapped(string line)
    {
        string t = line.TrimEnd();
        return WrappedOpener().IsMatch(t) && !Finishes(t);
    }

    // The end of a wrapped line: its last row.
    public static bool Finishes(string line)
    {
        string t = line.TrimEnd();
        return t.EndsWith('.') || t.EndsWith(')');
    }

    // Every row of these lines, the rows a wrap leaves on their own included, so the
    // message-candidate queue never stages one.
    public static bool IsKnown(string line)
    {
        string t = line.Trim();
        return IsHealingBlocked(t)
            || EngageRefused().IsMatch(t) || Marked().IsMatch(t) || NaturalKill().IsMatch(t)
            || LootboxAppeared().IsMatch(t) || SummonCharge().IsMatch(t)
            || WrappedOpener().IsMatch(t) || WrappedTail().IsMatch(t)
            || IsSpawnsHeader(t) || IsSpawnsNone(t) || IsSpawnsCharges(t) || SpawnsProgress().IsMatch(t)
            || ChargeCount().IsMatch(t)
            || PaddedSpawnsRow().IsMatch(t);
    }

    private static bool TryMonsterAndTime(Match m, out string monster, out TimeSpan left)
    {
        monster = string.Empty;
        left = TimeSpan.Zero;
        if (!m.Success || !EngineTimeLeft.TryParse(m.Groups["time"].Value, out left)) return false;
        monster = m.Groups["monster"].Value.Trim();
        return monster.Length > 0;
    }

    public static string Describe(TimeSpan left) => left.TotalDays >= 1
        ? string.Create(CultureInfo.InvariantCulture, $"{(int)left.TotalDays}d {left.Hours}h {left.Minutes}m")
        : left.TotalHours >= 1
            ? string.Create(CultureInfo.InvariantCulture, $"{left.Hours}h {left.Minutes}m")
            : string.Create(CultureInfo.InvariantCulture, $"{(int)left.TotalMinutes}m {left.Seconds}s");

    private const string Time = @"(?<time>\d{1,6}[dhms](?: \d{1,6}[dhms]){0,2})";

    [GeneratedRegex(@"^You cannot engage (?:the )?(?<monster>.+?) again so soon! \(" + Time + @" remaining\)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex EngageRefused();

    [GeneratedRegex(@"^You are marked by the death of (?:the )?(?<monster>.+?)(?: and cannot engage any stage)? for " + Time + @"\.\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex Marked();

    [GeneratedRegex(@"^Natural kill! (?<monster>.+?) can respawn in " + Time + @"\.\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex NaturalKill();

    [GeneratedRegex(@"^A lootbox for (?<name>[A-Za-z][\w'-]*) materializes on the ground!$", RegexOptions.CultureInvariant)]
    private static partial Regex LootboxAppeared();

    [GeneratedRegex(@"^You (?:have earned a summoning charge\.|expend a summoning charge\.\s+\(\d+ remaining\)$)", RegexOptions.CultureInvariant)]
    private static partial Regex SummonCharge();

    [GeneratedRegex(@"^(?:Summon charge progress:|Summon charges: \d+/\d+)$", RegexOptions.CultureInvariant)]
    private static partial Regex SpawnsCharges();

    [GeneratedRegex(@"^(?<monster>\S.*?)\s+" + Time + @"$", RegexOptions.CultureInvariant)]
    private static partial Regex SpawnsRow();

    // For the candidate queue only, a row as `spawns` pads it, so a line that merely
    // ends in a time isn't taken for one.
    [GeneratedRegex(@"^\S.*?\s{2,}" + Time + @"$", RegexOptions.CultureInvariant)]
    private static partial Regex PaddedSpawnsRow();

    [GeneratedRegex(@"^(?:Exp|Kills|Unique monsters|Next timed charge in):\s+\S", RegexOptions.CultureInvariant)]
    private static partial Regex SpawnsProgress();

    [GeneratedRegex(@"^(?<kind>Banked|Total available) summon charges: (?<have>\d{1,4})/(?<max>\d{1,4})$", RegexOptions.CultureInvariant)]
    private static partial Regex ChargeCount();

    [GeneratedRegex(@"^Next timed charge in:\s+(?:(?<now>Now!)|" + Time + @")(?:\s+\((?<note>[^()]*)\))?$", RegexOptions.CultureInvariant)]
    private static partial Regex NextTimedCharge();

    [GeneratedRegex(@"^(?:You are marked by the death of |Natural kill! |You have earned a summoning)", RegexOptions.CultureInvariant)]
    private static partial Regex WrappedOpener();

    [GeneratedRegex(@"(?:^|\s)(?:for|in) " + Time + @"\.$", RegexOptions.CultureInvariant)]
    private static partial Regex WrappedTail();
}
