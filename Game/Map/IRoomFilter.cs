using System;

namespace MudPlay.Game.Map;

// The gate kinds that can make an exit non-traversable, as a bitset so a
// single exit (or a whole route) can carry more than one reason. Lets a
// failed walk name the actual obstacle instead of a generic guess.
[Flags]
public enum ExitBlockReason
{
    None       = 0,
    Level      = 1 << 0,   // a (Level: MIN to MAX) window the crosser falls outside
    Toll       = 1 << 1,   // a (Toll: N) the crosser can't afford
    Class      = 1 << 2,   // a (Class: N OK) hall closed to the crosser's class
    Item       = 1 << 3,   // a held-item / ticket gate whose item we lack
    LockedDoor = 1 << 4,   // a key-locked door we can neither key, pick, nor bash
    Door       = 1 << 5,   // a plain door the build can't pick or bash
    Hazard     = 1 << 6,   // a cast-on-enter room hazard we can't survive
    Fare       = 1 << 7,   // a per-member copper fare (boat sailing, NPC ask-transport) the crosser can't cover
    Race       = 1 << 9,   // a (Race: N OK) exit closed to the crosser's race
    Alignment  = 1 << 8,   // an (Alignment: X to Y) exit a party member's alignment is outside
    Ability    = 1 << 10,  // an exit only some values of an ability open (a quest's flag), and ours isn't one
    NotAllowed = 1 << 11,  // a flight an automatic walk may not take (Settings → Teleports)
}

// What a crosser needs for a room closed to routes on a walk that may cross it: a
// level, and any one of some items in hand; and whether this crosser has each.
public readonly record struct ClosedRoomTerms(int MinLevel, IReadOnlyList<int> Items, bool LevelMet, bool ItemHeld)
{
    public bool Met => LevelMet && ItemHeld;
}

// Pathing-time room filter — when supplied to BfsMapper.FindPath, any
// room with IsAvoided=true is treated as a non-traversable node (cannot be
// on a path; cannot be a path's intermediate hop). The source and
// destination are evaluated by the caller so a user can still SetLocated
// on an avoided room without breaking the walker.
//
// The interface is kept separate from its per-character implementation
// (Services.MovementFilter) so the BFS engine can be tested without wiring
// the profile layer.
public interface IRoomFilter
{
    bool IsAvoided(RoomKey key);

    // Opened by BfsMapper around each search it runs, and disposed when the search
    // is over: a filter whose answers rest on readings that are dear to ask reads
    // each once for the search (Services.MovementFilter). A search inside another
    // shares the outer one's. A filter that wraps another passes it on. Default:
    // nothing to hold.
    IDisposable? BeginSearch() => null;

    // True when the exit's movement restriction (e.g. a Form-A
    // (Level: MIN to MAX) gate) excludes the player, making the exit
    // non-traversable for path planning. Default implementation never
    // blocks — only filters that know the player's level
    // (Services.MovementFilter) override it. BFS skips a blocked exit the
    // same way it skips an avoided room; the walker can re-probe with gates
    // ignored to tell "all routes level-gated" apart from
    // "graph-disconnected".
    bool IsExitBlocked(in RoomExit exit) => false;

    // An exit out of `from` this route may not use. Unlike an exit gate it isn't
    // something the crosser could satisfy, so the search skips it even when exit
    // gates are being ignored. The filter of an automatic walk refuses the teleports
    // it wasn't allowed (AutomaticWalkTeleportFilter), and a walk refuses a door it
    // already gave up on (AbandonedDoorsFilter); the exit alone doesn't say where it
    // leaves from, which is why this takes the room.
    bool IsExitRefused(RoomKey from, in RoomExit exit) => false;

    // A door out of `from` the client has seen open and that hasn't had time to lock
    // again (DoorsHeldOpen): passable whatever its own lock would ask, as long as
    // nothing else about the exit blocks it. Takes the room for the reason
    // IsExitRefused does. Default never.
    bool IsExitHeldOpen(RoomKey from, in RoomExit exit) => false;

    // A door the crosser can open only by picking it, at a poor chance per try
    // (DoorPolicy.IsPoorOddsPick). Not a gate: the search goes round it when a short
    // way round exists and through it otherwise. Default never; only the stat-aware
    // Services.MovementFilter says so.
    bool IsPoorOddsDoor(in RoomExit exit) => false;

    // Why the crosser's routes keep off this door, in words for the log: it can't be
    // opened at all, or only at poor odds. Null for any exit routes use freely.
    string? DescribeDoorRefusal(in RoomExit exit) => null;

    // How the crosser's purse stands against what this exit charges (a toll, an NPC
    // transport's fare), in words: what is carried and how far short it falls. Null
    // for an exit that charges nothing; only the wealth-aware Services.MovementFilter
    // says anything.
    string? DescribePurseFor(in RoomExit exit) => null;

    // Whether what this exit charges is beyond the crosser's OWN purse, as against
    // a party member's: what tells "you can't pay" from "the party can't all pay"
    // when a crossing is refused. Default: never.
    bool IsOwnPurseShort(in RoomExit exit) => false;

    // Changes whenever the stats the door rule reads change, so a caller that
    // remembers "no route from here" can tell when the answer may have changed.
    int DoorRuleStamp => 0;

    // Classifies WHY an exit is non-traversable — the union of gate kinds
    // blocking it — so a failed walk can name the real obstacle instead of a
    // generic "level, toll, or class" guess that may not fit (e.g. a
    // key-locked door). Mirrors IsExitBlocked: an exit blocks iff this returns
    // non-None. Default never blocks; only Services.MovementFilter overrides.
    ExitBlockReason DescribeExitBlock(in RoomExit exit) => ExitBlockReason.None;

    // True when a boat sailing is routable for the crosser — every party member
    // clears its per-member level floor AND copper fare (the captain leaves an
    // under-level or too-poor member at the dock). RequiresCheckability is NOT
    // gated here: the client can't read the quest-attunement flag, so it's the
    // user's responsibility. Default never blocks; only the level/wealth-aware
    // Services.MovementFilter overrides. The boat router skips an un-passable
    // sailing the way BFS skips a blocked exit.
    bool IsBoatPassable(in BoatPassage passage) => true;

    // Classifies WHY a sailing is non-boardable — the union of the per-member gate
    // kinds (Level when the lowest member falls under the fare's level floor, Fare
    // when the crosser can't cover the copper or the party in tow can't all be got
    // aboard). Mirrors IsBoatPassable: a sailing blocks iff this returns non-None.
    // The router still offers a gated sail when it's the sole crossing rather than
    // hiding the only route; the walker sails one gated on level with a warning,
    // and names one gated on fare without setting out. Default never blocks; only
    // Services.MovementFilter overrides.
    ExitBlockReason DescribeBoatBlock(in BoatPassage passage) => ExitBlockReason.None;

    // Warm any party-scoped wealth / level readings a chosen fare- or
    // level-gated sailing needs before boarding — the walker calls this only
    // once it commits to a boat route whose passage is actually gated, mirroring
    // WarmForRoute's toll warm so a subsequent re-plan sees fresh party numbers.
    // Default no-op; only the wealth/level-aware Services.MovementFilter
    // overrides it.
    void WarmForBoat() { }

    // Called once at walk-start (walker approach, loop expansion) with the
    // route's endpoints so a filter can warm any route-scoped state before
    // BFS plans the path. MovementFilter uses it to fire the party @wealth
    // probe — but only when the tolls-permitted shortest route actually
    // crosses a toll, so an off-path toll edge inside the BFS frontier never
    // triggers a poll. Default is a no-op; only the wealth-aware filter
    // overrides it.
    void WarmForRoute(BfsMapper bfs, RoomKey source, RoomKey destination) { }

    // Stands the acquirable gates (item / ticket / key-door / hazard) down for
    // a single planning pass, so a caller can compute the route the crosser
    // WOULD take with every gate item in hand — the "gated" alternative the
    // route picker compares against the free route. Dispose to restore gating.
    // Default is a no-op scope for filters that don't model acquirable gates;
    // only Services.MovementFilter suspends anything real.
    IDisposable SuspendAcquirableGates() => NoGateSuspension.Instance;

    // The same suspension, except that a hazard room stays closed unless its counter
    // is carried or the walk has arranged to obtain it. For a route nobody looked at
    // and chose: the item gates on it are provisioned on the way, but a hazard whose
    // counter is a choice between items (any raft crosses the river) is provisioned
    // by nothing, and the walk would simply go in (report paradigm-20261004-204354).
    IDisposable SuspendAcquirableGatesButUncounteredHazards() => SuspendAcquirableGates();

    // The same suspension with some item gates left standing: an exit that needs an
    // item in keepClosed stays shut unless that item is carried. For a walk whose
    // route was chosen as the way round those gates, so its plan can't quietly go
    // through one. keepUncounteredHazards adds the rule of
    // SuspendAcquirableGatesButUncounteredHazards, and openHazardRooms then names the
    // hazard rooms that open all the same: the ones the user saw on a route card and
    // agreed to walk into. Agreeing to those is not agreeing to any other, so a plan
    // from somewhere else (a restart after an errand) opens these and no more.
    IDisposable SuspendAcquirableGatesExcept(
        IReadOnlyCollection<int> keepClosed, bool keepUncounteredHazards = false,
        IReadOnlyCollection<RoomKey>? openHazardRooms = null)
        => keepUncounteredHazards ? SuspendAcquirableGatesButUncounteredHazards() : SuspendAcquirableGates();

    // A room no route is planned into as things stand, whatever is carried, though a
    // character standing in one is always planned out of it (BfsMapper.FindPath
    // takes the shortest way out first). Crystal Lake's teleporting sea rooms are
    // the case. Default: none; only Services.MovementFilter knows of any.
    bool IsClosedToRoutes(RoomKey room) => false;

    // What this crosser needs to be taken across a room closed to routes, on the
    // few walks that are (BfsMapper.FindCrossing), and whether they have it. Null
    // for a room that isn't one. Default: none.
    ClosedRoomTerms? CrossingTerms(RoomKey room) => null;

    // Whether this crosser meets the terms of any closed room there is. A cheap
    // gate on the crossing search: false for nearly every character, so a failed
    // plan costs them nothing more. Default: no.
    bool MayCrossClosedRooms() => false;

    // A room whose own spell teleports whoever arrives, on a roll or outright. A
    // walk is never taken across closed rooms to one on its own account: that is
    // the one crossing a route card offers (the room on Paradigm's Crystal Lake that
    // sends you to the Bloodwood Weald). Default: none.
    bool TeleportsOnArrival(RoomKey room) => false;

    // SuspendAcquirableGates, but for the rooms closed to routes, which stay closed:
    // what could be walked by obtaining something. Default: the plain suspension,
    // for filters that know no such room.
    IDisposable SuspendAcquirableGatesButUnprotectableHazards() => SuspendAcquirableGates();

    // The default-implementation's inert scope — disposing it does nothing.
    private sealed class NoGateSuspension : IDisposable
    {
        public static readonly NoGateSuspension Instance = new();
        public void Dispose() { }
    }
}
