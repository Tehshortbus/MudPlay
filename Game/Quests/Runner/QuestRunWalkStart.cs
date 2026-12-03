using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// Starts a quest run's walk and, when the walker won't start it, hands back its own
// reason: WalkTo raises a Failed event naming the cause (the hazard the only way crosses
// and its missing counter, a locked door and its key, a level window, a toll) before it
// returns false. Null when the walk is under way.
//
// A run walks to a room to act in it. The walker stops a walk one room short of a boss
// room marked "stop before entering"; for a run the kill there is the step, named in
// the preview before Start, so its walk to such a room is told to go in.
public static class QuestRunWalkStart
{
    public static string? Start(AutoWalkManager walker, RoomKey to, Func<bool> walk)
    {
        ArgumentNullException.ThrowIfNull(walker);
        ArgumentNullException.ThrowIfNull(walk);
        walker.SetBossRoomRule(to, walkAround: null, haltBefore: null, enterDestination: true);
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
