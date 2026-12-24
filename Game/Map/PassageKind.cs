namespace MudPlay.Game.Map;

// What carries a BoatPassage's crosser: a sea captain's ship from a dock, or a
// gryphon from a roost (RoostFlightResolver). Both are a command typed in one room
// that lands the crosser in another, so they share the router; what the walker
// waits for, and how a message words the crossing, differ.
public enum PassageKind
{
    Sailing,
    Flight,
}
