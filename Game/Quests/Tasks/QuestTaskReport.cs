using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MudPlay.Models.Profile;

namespace MudPlay.Game.Quests.Tasks;

// The `@quest task` reply: a member's task ledger in one line a party leader's client
// reads back. ASCII only, since every remote reply goes out as ASCII:
//   Tasks: daily Vermin Control [giant rats killed 3/25 | Greater Rat defeated 0/1]; weekly none; dailies left 4
// The ledger is the member's own, kept current by their `quest` reads (after an accept and
// a turn-in) and the count line each counted kill prints.
public static partial class QuestTaskReport
{
    public static string Format(QuestTaskLedger? ledger)
    {
        if (ledger is null) return "Tasks: not read yet";
        StringBuilder text = new("Tasks: ");
        text.Append("daily ").Append(Task(ledger.Daily));
        text.Append("; weekly ").Append(Task(ledger.Weekly));
        if (ledger.DailiesLeft is int left) text.Append(CultureInfo.InvariantCulture, $"; dailies left {left}");
        return text.ToString();
    }

    private static string Task(QuestTaskProgress? task) => task is null
        ? "none"
        : $"{task.Name} [{string.Join(" | ", task.Goals.Select(g => string.Create(CultureInfo.InvariantCulture, $"{g.Label} {g.Done}/{g.Wanted}")))}]";

    // The task of a kind a reply shows under way, with its goals' counts. Read: false for a
    // line that isn't such a reply (`Tasks: not read yet` among them); under is null when
    // the reply shows none of that kind under way.
    public static bool TryRead(string message, QuestTaskKind kind, out QuestTaskProgress? under)
    {
        under = null;
        Match reply = Reply().Match(message);
        if (!reply.Success) return false;
        Group task = reply.Groups[kind == QuestTaskKind.Daily ? "daily" : "weekly"];
        if (task.Value == "none") return true;
        Match named = Named().Match(task.Value);
        if (!named.Success) return false;
        List<QuestTaskGoal> goals = new();
        foreach (string part in named.Groups["goals"].Value.Split(" | ", StringSplitOptions.RemoveEmptyEntries))
        {
            Match goal = Goal().Match(part.Trim());
            if (!goal.Success) return false;
            goals.Add(new QuestTaskGoal
            {
                Label = goal.Groups["label"].Value,
                Done = int.Parse(goal.Groups["done"].Value, NumberStyles.None, CultureInfo.InvariantCulture),
                Wanted = int.Parse(goal.Groups["wanted"].Value, NumberStyles.None, CultureInfo.InvariantCulture),
            });
        }
        under = new QuestTaskProgress { Name = named.Groups["name"].Value, Goals = goals };
        return true;
    }

    [GeneratedRegex(@"Tasks: daily (?<daily>none|[^\[;]+ \[[^\]]*\]); weekly (?<weekly>none|[^\[;]+ \[[^\]]*\])", RegexOptions.CultureInvariant)]
    private static partial Regex Reply();

    [GeneratedRegex(@"^(?<name>[^\[]+) \[(?<goals>[^\]]*)\]$", RegexOptions.CultureInvariant)]
    private static partial Regex Named();

    [GeneratedRegex(@"^(?<label>.+) (?<done>\d{1,6})/(?<wanted>\d{1,6})$", RegexOptions.CultureInvariant)]
    private static partial Regex Goal();
}
