using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using MudPlay.Game.Quests.Tasks;
using MudPlay.Services;

namespace MudPlay.Tests;

// Anomaly's daily and weekly tasks as the tracker meets them: a game-data set with
// Winterhawk's dialogue, list and task notes (v1.0.4's blocks, trimmed to two dailies and
// the weekly), a loaded profile, the server's lines through ServerFeed, the commands the
// tracker sends, and its timers on ManualTimers. Respond answers a command as the game
// would.
internal sealed class QuestTaskWorld : IDisposable
{
    private static readonly (int Number, string Action, string CalledFrom)[] TextBlocks =
    {
        (22072, "hello:11457\ndaily:22057\nweekly:22059\nvermin control:22061\nroad patrol:22065\nchampion of the labyrinth:22071\n", "Monster #3160"),
        (22056, "Daily tasks (five a day) from Noble Paladin Winterhawk\n- Vermin Control\n- Road Patrol\nIn the game, ASK the giver for a DAILY task, then ACCEPT one.\n", "Textblock #22057"),
        (22057, "", "Textblock #22072"),
        (22058, "Weekly tasks (one a week) from Noble Paladin Winterhawk\n- Champion of the Labyrinth\nIn the game, ASK the giver for a WEEKLY task, then ACCEPT one.\n", "Textblock #22059"),
        (22059, "", "Textblock #22072"),
        (22060, "Vermin Control (daily, levels 1 to 14) from Noble Paladin Winterhawk\n"
            + "- giant rats killed (25). Kill giant rats anywhere in the sewers under Silvermere; every Sewer Tunnel room counts.\n"
            + "- Greater Rat defeated. Go to Sewer Tunnel, Dead End (1/756); if it is not there, type CALL RAT. Defeat the Greater Rat.\n"
            + "Then go back to Noble Paladin Winterhawk at Silver Street, Western End (1/254) and type TURN IN.\n"
            + "Reward 50 gold, 20% of a level in experience, a 20% chance of a wooden box.\ngivecoins 50 g:giveitem 906\n", "Textblock #22061"),
        (22061, "", "Textblock #22072"),
        (22064, "Road Patrol (daily, levels 1 to 14) from Noble Paladin Winterhawk\n"
            + "- monsters killed on the Darkwood Forest main road (25). Kill any monsters on the main road through the Darkwood Forest, east of Silvermere's town gates; every Darkwood Forest, Main Road room counts.\n"
            + "Then go back to Noble Paladin Winterhawk at Silver Street, Western End (1/254) and type TURN IN.\n"
            + "Reward 50 gold, 20% of a level in experience, a 20% chance of a wooden box.\ngivecoins 50 g:giveitem 906\n", "Textblock #22065"),
        (22065, "", "Textblock #22072"),
        (22070, "Champion of the Labyrinth (weekly, levels 1 to 14) from Noble Paladin Winterhawk\n"
            + "- minotaur champion defeated. Go to Crystal-Studded Cavern, Southern End (1/2124); if it is not there, type CALL CHAMPION. Defeat the minotaur champion.\n"
            + "Then go back to Noble Paladin Winterhawk at Silver Street, Western End (1/254) and type TURN IN.\n"
            + "Reward 100% of a level in experience, an alder chest.\ngiveitem 974\n", "Textblock #22071"),
        (22071, "", "Textblock #22072"),
    };

    // The `quest` reply of the user's screenshot (2026-12-03), Vermin Control under way.
    public static readonly string[] VerminReply =
    {
        "Daily: Vermin Control, for Noble Paladin Winterhawk.",
        "  giant rats killed: 18 of 25",
        "  Greater Rat defeated: 0 of 1",
        "  Next (7 more): Kill giant rats anywhere in the sewers under Silvermere; every",
        "Sewer Tunnel room counts.",
        "  Then, once giant rats killed is finished: Defeat the Greater Rat.",
        "Weekly: No weekly quest accepted. Type QUEST GUIDE to find a giver.",
        "Daily tasks reset in 5 hours, 17 minutes; weekly tasks in 5 days, 5 hours.",
        "You may finish 1 more daily task today.",
    };

    private readonly string _root;

    public QuestTaskWorld(bool withTasks = true)
    {
        _root = Path.Combine(Path.GetTempPath(), "mudplay-tasks-" + Path.GetRandomFileName());
        string set = Path.Combine(_root, "alpha");
        Directory.CreateDirectory(set);
        File.WriteAllText(Path.Combine(set, "TBInfo.json"), JsonSerializer.Serialize((withTasks ? TextBlocks : TextBlocks.Take(0)).Select(b =>
            new Dictionary<string, object> { ["Number"] = b.Number, ["Action"] = b.Action, ["Called From"] = b.CalledFrom })));
        Cache = new GameDataCache(_root);
        Cache.SwitchSet("alpha");
        // The profile is saved as the ledger changes: each world starts from none.
        Profile.Current!.QuestTasks = null;
        Feed = new ServerFeed();
        Tracker = new QuestTaskTracker(Cache, Profile, Send, () => InGame, () => Now, Timers.Arm);
        Tracker.AttachLineExtractor(Feed.Lines);
    }

    public GameDataCache Cache { get; }
    public ServerFeed Feed { get; }
    public ProfileService Profile { get; } = TestProfiles.Loaded();
    public ManualTimers Timers { get; } = new();
    public QuestTaskTracker Tracker { get; }
    public List<string> Sent { get; } = new();
    public Dictionary<string, Action> Respond { get; } = new(StringComparer.OrdinalIgnoreCase);
    public bool InGame { get; set; } = true;
    public DateTimeOffset Now { get; set; } = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    // A command going out, as the client's outbound fan-out shows it to the tracker.
    public void Type(string command)
    {
        Tracker.ObserveOutbound(Encoding.Latin1.GetBytes(command + "\r\n"));
        if (Respond.TryGetValue(command, out Action? respond)) respond();
    }

    private void Send(string command)
    {
        Sent.Add(command);
        Type(command);
    }

    public void Reply(IEnumerable<string> lines)
    {
        foreach (string line in lines) Feed.Line(line);
    }

    public void Wait(TimeSpan by)
    {
        Now += by;
        Timers.Advance(by);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { /* best-effort cleanup of a temp folder */ }
    }
}
