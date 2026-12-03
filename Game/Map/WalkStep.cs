namespace MudPlay.Game.Map;

// One unit of work in an expanded walk path. Either a movement (single
// direction whose execution changes the room) or a free-text command that the
// game requires before the next move can succeed (door open, lever pull, etc.).
public abstract record WalkStep
{
    // Short label for the Navigation right-rail step list (e.g. "north",
    // "open door east").
    public abstract string Display { get; }
}

// A planar movement. Normally sends the lowercase direction over the wire and
// waits for the room to change. When CommandLabel is set the exit is traversed
// by a fixed game-data command instead of the cardinal (e.g. a
// (Text: borrow skiff) exit), and that command — not the direction — is what the
// walker sends and what the step list shows.
//
// CommandLabel is the exact command the exit requires in place of the cardinal,
// when game data statically pins one (Text exits, and a synthesised
// Direction.Teleport hop whose keyword is baked in at graph build). null for
// ordinary passages and for exits whose command is only known at runtime (a
// cardinal-slot re-hinted teleport resolved via the keyword resolver, door
// opens) — those still display the direction.
public sealed record MoveStep(Direction Direction, RoomKey ExpectedTarget, string? CommandLabel = null) : WalkStep
{
    // Cross this as a plain cardinal even when the exit is a synchronous
    // special exit. The cross-room multi-action expander sets it on the final
    // cardinal of an exit whose prerequisite commands it already emitted as
    // explicit CommandSteps — letting the send-side multi-action dispatch run
    // again would double-issue those commands (and choke on the remote ones).
    public bool SkipSpecialDispatch { get; init; }

    public override string Display => CommandLabel ?? Direction switch
    {
        Map.Direction.N  => "north",
        Map.Direction.S  => "south",
        Map.Direction.E  => "east",
        Map.Direction.W  => "west",
        Map.Direction.NE => "northeast",
        Map.Direction.NW => "northwest",
        Map.Direction.SE => "southeast",
        Map.Direction.SW => "southwest",
        Map.Direction.U  => "up",
        Map.Direction.D  => "down",
        _ => "?",
    };
}

// A free-text command the walker must send and have the server acknowledge
// before sending the next step: the lever pulls, wheel turns and other actions
// RemoteActionPathExpander lays into a detour to a lever exit's action rooms.
// Doors are opened at send time, not by a CommandStep.
//
// Command is the exact text to send (no trailing CR — the walker appends it).
//
// IsWinchPull marks a `pull winch` prerequisite in a cross-room detour (the winch
// is in a different room than the gate it opens). The walker routes it through
// WinchManager so it RE-PULLS until the winch turns (the pull is a strength roll
// that can "not budge") instead of firing once fire-and-forget — the gate poll
// isn't needed because the gate opens with the turn and the detour walks back to
// the gate room afterward. A plain CommandStep (IsWinchPull=false) is fire-and-forget.
public sealed record CommandStep(string Command, bool IsWinchPull = false) : WalkStep
{
    // The door or gate this lever action opens (MultiActionExitData.DoorOrGate):
    // one already open is not pulled again, since a second pull locks it.
    public (RoomKey Room, Direction Dir)? DoorOrGate { get; init; }

    public override string Display => Command;
}

// A sea-captain sailing: typing the passage keyword at the dock CMD-teleports
// the whole party onto a ship and, several buff-locked transit rooms later,
// lands them at the arrival port. Unlike a MoveStep this ONE step spans many
// room changes — the walker suppresses the intermediate ship / transit
// observations and completes only when the tracker confirms the arrival room,
// failing the voyage out if the captain rejects the boarding (an under-level /
// too-poor / un-attuned member never leaves the dock). The party-split relay
// reuses the same `.@party <keyword>` machinery a `ring chime` teleport uses.
public sealed record BoatStep(BoatPassage Passage) : WalkStep
{
    public override string Display => Passage.Keyword;
}

// A sysop-goto routing shortcut: fire `sys goto <name>` to jump from ANYWHERE
// straight to a curated location, then walk the land leg from there. Like a boat
// this ONE step spans a teleport with no graph edge to the arrival room — the
// walker suppresses the churn and completes when the tracker confirms the landing
// room (LandingRoom), with a wall-clock backstop. Unlike a boat there's no
// "leg to the dock": the jump fires from the current room, so a SysGotoStep is
// always the first step of the route it heads. Combat is handled upstream by the
// movement coordinator's pause (the walker stalls rather than firing mid-fight).
public sealed record SysGotoStep(MudPlay.Models.Profile.SysopGotoLocation Location) : WalkStep
{
    // The room the jump lands in (Location's map/room). The walker's arrival
    // detection completes the step when the tracker confirms this room.
    public RoomKey LandingRoom => new(Location.Map, Location.Room);

    public override string Display => $"sys goto {Location.Name}";
}
