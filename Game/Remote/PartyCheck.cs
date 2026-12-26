namespace MudPlay.Game.Remote;

// The checks MudPlay asks of every party member and waits on the answers to. Each one is
// said to the room or telepathed by its own Settings → Talk box (PartyBroadcaster.AskParty).
public enum PartyCheck
{
    Roost,   // @roostcheck: a gryphon flight's mark and fare
    Quest,   // @quest: a quest step or a task under way
    Level,   // @level
    Wealth,  // @wealth
    Items,   // @have: an item a route or quest needs
}
