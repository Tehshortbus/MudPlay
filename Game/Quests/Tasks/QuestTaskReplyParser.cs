using System.Globalization;
using System.Text.RegularExpressions;
using MudPlay.Models.Profile;
using MudPlay.Terminal;

namespace MudPlay.Game.Quests.Tasks;

// Reads Anomaly's `quest` reply and the count line a step of a task prints
// (GAME_MECHANICS "Anomaly daily and weekly tasks"):
//   Daily: Vermin Control, for Noble Paladin Winterhawk.
//     giant rats killed: 18 of 25
//   Weekly: No weekly quest accepted. Type QUEST GUIDE to find a giver.
//   Daily tasks reset in 5 hours, 17 minutes; weekly tasks in 5 days, 5 hours.
//   You may finish 1 more daily task today.
// With the five done, "Daily: none." and a last line of its own:
//   You have finished all five daily tasks today.
// A "Daily:" or "Weekly:" line that names no task with its giver is none taken, whatever
// its words.
public static partial class QuestTaskReplyParser
{
    // The reply is read from its "Daily:" line to its last. The server wraps a long line
    // onto the next without an indent ("…; every" / "Sewer Tunnel room counts."), so
    // every line between belongs to it.
    public static bool StartsReply(string line) => line.StartsWith("Daily: ", StringComparison.Ordinal);

    // The last line of a reply.
    public static bool EndsReply(string line) =>
        line.StartsWith("You may finish", StringComparison.Ordinal) || AllDoneLine().IsMatch(line.TrimEnd());

    public static QuestTaskReading Parse(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        QuestTaskProgress? daily = null, weekly = null, current = null;
        int? left = null;
        TimeSpan? dailyReset = null, weeklyReset = null;
        foreach (string raw in lines)
        {
            string line = raw.TrimEnd();
            if (TaskLine().Match(line) is { Success: true } task)
            {
                current = new QuestTaskProgress { Name = task.Groups["name"].Value.Trim(), Giver = task.Groups["giver"].Value.Trim() };
                if (task.Groups["kind"].Value == "Daily") daily = current;
                else weekly = current;
            }
            else if (line.StartsWith("Daily: ", StringComparison.Ordinal) || line.StartsWith("Weekly: ", StringComparison.Ordinal))
                current = null;
            else if (current is not null && GoalLine().Match(line) is { Success: true } goal)
                current.Goals.Add(new QuestTaskGoal
                {
                    Label = goal.Groups["label"].Value.Trim(),
                    Done = Int(goal.Groups["done"].Value),
                    Wanted = Int(goal.Groups["wanted"].Value),
                });
            else if (ResetLine().Match(line) is { Success: true } reset)
            {
                dailyReset = Span(reset.Groups["daily"].Value);
                weeklyReset = Span(reset.Groups["weekly"].Value);
            }
            else if (LeftLine().Match(line) is { Success: true } count)
                left = Int(count.Groups["left"].Value);
            else if (AllDoneLine().IsMatch(line))
                left = 0;
        }
        return new QuestTaskReading(daily, weekly, left, dailyReset, weeklyReset);
    }

    // A giver turning an ask, an accept or a turn-in away (GAME_MECHANICS "Anomaly daily and
    // weekly tasks", the refusals): `Noble Paladin Winterhawk says, "You have done five tasks
    // today. Come back tomorrow."`, `No one here has offered you a task.` and the rest.
    public static bool IsRefusal(string line) => Refusal().IsMatch(line.TrimEnd());

    // A step of a task counted: `giant rats killed: 19 of 25.`, flush left with a full stop.
    public static bool TryParseProgress(string line, out string label, out int done, out int wanted)
    {
        Match m = ProgressLine().Match(line.TrimEnd());
        label = m.Success ? m.Groups["label"].Value : string.Empty;
        done = m.Success ? Int(m.Groups["done"].Value) : 0;
        wanted = m.Success ? Int(m.Groups["wanted"].Value) : 0;
        return m.Success;
    }

    // The line that ends the last goal of a task: "Vermin Control is done. Return to Noble
    // Paladin Winterhawk at Silver Street, Western End (1/254) and type TURN IN."
    public static bool TryParseTaskDone(string line, out string name)
    {
        Match m = TaskDoneLine().Match(line.TrimEnd());
        name = m.Success ? m.Groups["name"].Value : string.Empty;
        return m.Success;
    }

    // A line of the game's task text, so it isn't staged as an unknown message. The
    // server prints all of it in bright green (user, 2026-12-04); the call refused before
    // the rest of a task is done is plain green and wraps onto a second line.
    public static bool IsTaskText(LineExtractor.EmittedLine line) =>
        IsAllBrightGreen(line)
        || line.Text.StartsWith("Nothing answers your call. ", StringComparison.Ordinal)
        || line.Text.TrimEnd().EndsWith(", once the rest of the task is done.", StringComparison.Ordinal);

    private static bool IsAllBrightGreen(LineExtractor.EmittedLine line)
    {
        int len = Math.Min(line.Text.Length, line.Attributes.Length);
        bool any = false;
        for (int i = 0; i < len; i++)
        {
            if (char.IsWhiteSpace(line.Text[i])) continue;
            CellAttributes attr = line.Attributes[i];
            if (attr.Foreground.Kind != ColorKind.Indexed) return false;
            uint idx = attr.Foreground.Value;
            if (!(idx == 10 || idx == 2 && (attr.Flags & CellFlags.Bold) != 0)) return false;
            any = true;
        }
        return any;
    }

    // "5 hours, 17 minutes", "5 days, 5 hours"; null when no unit is read.
    private static TimeSpan? Span(string text)
    {
        TimeSpan total = TimeSpan.Zero;
        bool any = false;
        foreach (Match part in SpanPart().Matches(text))
        {
            int n = Int(part.Groups["n"].Value);
            total += part.Groups["unit"].Value.ToLowerInvariant() switch
            {
                "day" => TimeSpan.FromDays(n),
                "hour" => TimeSpan.FromHours(n),
                "minute" => TimeSpan.FromMinutes(n),
                _ => TimeSpan.FromSeconds(n),
            };
            any = true;
        }
        return any ? total : null;
    }

    private static int Int(string digits) =>
        int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0;

    [GeneratedRegex(@"^(?<kind>Daily|Weekly): (?<name>.+), for (?<giver>.+)\.$")]
    private static partial Regex TaskLine();

    [GeneratedRegex(@"^\s+(?<label>[^:]+): (?<done>\d{1,9}) of (?<wanted>\d{1,9})$")]
    private static partial Regex GoalLine();

    // The count that finishes a step adds " That part of your task is done."
    // (paradigm-20261204-062632).
    [GeneratedRegex(@"^(?<label>\S[^:]*): (?<done>\d{1,9}) of (?<wanted>\d{1,9})\.(?: That part of your task is done\.)?$")]
    private static partial Regex ProgressLine();

    [GeneratedRegex(@"^(?<name>.+) is done\. Return to (?<giver>.+?) at .+ and type TURN IN\.$")]
    private static partial Regex TaskDoneLine();

    [GeneratedRegex(@"^Daily tasks reset in (?<daily>.+?); weekly tasks in (?<weekly>.+?)\.$")]
    private static partial Regex ResetLine();

    [GeneratedRegex(@"^You may finish (?<left>\d{1,9}) more daily tasks? today\.$")]
    private static partial Regex LeftLine();

    [GeneratedRegex(@"^(?:.+ says, ""(?:You have not yet finished |You have done five tasks today|That is five tasks for you today|You have done this week's task|You gave up this week's task|I have no task for your level|You have not finished |You have done .+ but not handed it in)|No one here has offered you a task\.$|Accept which task\? )")]
    private static partial Regex Refusal();

    [GeneratedRegex(@"^You have finished all \w+ daily tasks today\.$")]
    private static partial Regex AllDoneLine();

    [GeneratedRegex(@"(?<n>\d{1,9}) (?<unit>day|hour|minute|second)s?", RegexOptions.IgnoreCase)]
    private static partial Regex SpanPart();
}
