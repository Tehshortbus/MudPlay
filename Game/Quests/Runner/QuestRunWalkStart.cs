using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// Starts a quest run's walk and, when the walker won't start it, hands back its own
// reason: WalkTo raises a Failed event naming the cause (the hazard the only way crosses
// and its missing counter, a locked door and its key, a level window, a toll) before it
// returns false. Null when the walk is under way.
//
// A boss room the player marked "stop before entering" keeps that rule on a run's walk
// too: the walker ends the walk one room short, and the run pauses there for the player
// to go in (QuestRunner.OnWalkEvent). enter is the room of a walk that goes in all the
// same, the player having agreed at Start that the run walks into the boss rooms its own
// steps are in (QuestRunPreview.BossRooms).
public static class QuestRunWalkStart
{
    public static string? Start(AutoWalkManager walker, Func<bool> walk, RoomKey? enter = null)
    {
        ArgumentNullException.ThrowIfNull(walker);
        ArgumentNullException.ThrowIfNull(walk);
        if (enter is RoomKey room) walker.SetBossRoomRule(room, walkAround: null, haltBefore: null, enterDestination: true);
        string? reason = null;
        void Caught(WalkEvent e)
        {
            if (e.Kind == WalkEventKind.Failed && e.Detail.Length > 0) reason = e.Detail;
        }
        walker.Event += Caught;
        try
        {
            if (walk()) return null;
        }
        finally { walker.Event -= Caught; }
        return reason ?? "the walker found no route";
    }
}
