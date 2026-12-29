using System.Collections.Generic;
using System.Linq;

namespace MudPlay.Game.Discord;

// One moment the client can post to Discord. Every moment starts off. DefaultEvery
// is non-zero only for the counted moments (every N kills / laps) and the status
// report (every N minutes).
public sealed record DiscordEvent(string Id, string Group, string Label, string Description, int DefaultEvery = 0)
{
    public bool HasEvery => DefaultEvery > 0;
}

// The catalogue of Discord moments, in the order the Discord tab lists them. Ids
// are persisted (DiscordSettings.Events keys): never rename one.
public static class DiscordEvents
{
    public const string Death = "death";
    public const string MortallyWounded = "mortally-wounded";
    public const string Flee = "flee";
    public const string PartyMemberDown = "party-member-down";
    public const string NavigationStopped = "navigation-stopped";
    public const string Disconnected = "disconnected";
    public const string Reconnected = "reconnected";
    public const string LevelUp = "level-up";
    public const string BossKilled = "boss-killed";
    public const string KillMilestone = "kill-milestone";
    public const string LoopMilestone = "loop-milestone";
    public const string WalkFinished = "walk-finished";
    public const string BossWindow = "boss-window";
    public const string BossReady = "boss-ready";
    public const string StatusReport = "status-report";
    public const string SessionSummary = "session-summary";
    public const string WatchedItem = "watched-item";
    public const string Telepath = "telepath";
    public const string Gangpath = "gangpath";
    public const string Gossip = "gossip";
    public const string Broadcast = "broadcast";
    public const string ServerNotice = "server-notice";
    public const string RemoteCommand = "remote-command";
    public const string TriggersAndEvents = "triggers-and-events";

    public const string Danger = "Danger", Connection = "Connection", Progress = "Progress", Bosses = "Bosses",
        Status = "Status", Items = "Items", Chat = "Chat", Remote = "Remote commands",
        Automation = "Triggers and events";

    public static IReadOnlyList<DiscordEvent> All { get; } = new DiscordEvent[]
    {
        new(Death, Danger, "You died", "The game says you have been killed (not after a suicide). Tick Mention to be pinged on your phone."),
        new(MortallyWounded, Danger, "Mortally wounded", "You drop to the ground (HP below zero), with your HP."),
        new(Flee, Danger, "Fleeing", "A flee starts, with your HP and the room you fled from."),
        new(PartyMemberDown, Danger, "Party member down", "A party member drops to the ground."),
        new(NavigationStopped, Danger, "Navigation stopped", "A walk or loop fails, or the client loses track of the room."),

        new(Disconnected, Connection, "Disconnected", "The connection drops or the server stops answering. A hang-up you or the client made, and a relog, aren't posted."),
        new(Reconnected, Connection, "Reconnected", "The connection comes back after a drop."),

        new(LevelUp, Progress, "Level up", "You train a level, with the level reached where the game says it."),
        new(BossKilled, Progress, "Boss killed", "A boss on the Bosses table dies and its timer starts."),
        new(KillMilestone, Progress, "Kill milestone", "Every so many kills since this character was loaded. Set how many beside it.", 300),
        new(LoopMilestone, Progress, "Loop milestone", "Every so many laps of the running loop, counted from when it was started. Set how many beside it.", 100),
        new(WalkFinished, Progress, "Walk finished", "A walk-to reaches its destination (not a loop lap or a detour)."),

        new(BossWindow, Bosses, "Boss spawn window opens", "A boss timer reaches its first early spawn window."),
        new(BossReady, Bosses, "Boss timer done", "A boss timer reaches its guaranteed respawn."),

        new(StatusReport, Status, "Status report", "Every so many minutes in the game (set beside it): health, mana, level, experience, exp/hr, kills, the room and what the character is doing.", 30),
        new(SessionSummary, Status, "Session summary", "When the connection ends or the client closes: time online, experience gained, exp/hr, kills and level."),

        new(WatchedItem, Items, "Watched items", "An item on the Watched items list at the bottom of this tab is picked up, handed to you or bought."),

        new(Telepath, Chat, "Telepaths", "Someone telepaths you (not an @-command)."),
        new(Gangpath, Chat, "Gangpaths", "Your gang talks on gangpath (not @-commands)."),
        new(Gossip, Chat, "Gossip", "Someone gossips."),
        new(Broadcast, Chat, "Broadcast", "Someone speaks on the broadcast channel you joined (not @-commands)."),
        new(ServerNotice, Chat, "Server notices", "Announcements from the server itself."),

        new(RemoteCommand, Remote, "Remote commands", "Another player sends you an @-command that needs a permission: who, what, and whether it ran. The party's own upkeep is left out."),

        new(TriggersAndEvents, Automation, "Trigger and event messages", "A Trigger or Event with a Discord message fires. Each one writes its own message; this says whether they post and where by default."),
    };

    public static DiscordEvent? Find(string id) => All.FirstOrDefault(e => e.Id == id);
}
