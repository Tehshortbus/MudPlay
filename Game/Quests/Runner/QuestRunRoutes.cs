using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.Game.Quests.Runner;

// What a quest run's walk from one room to another can do, asked by the rules that walk
// is planned with: the movement filter, and on top of it the teleports an automatic
// walk may use (Settings → Teleports) plus those the player allowed this run. A route
// search that knows nothing of that list says there is a way where the walk finds none:
// from Balthazar's study (Anomaly v1.0.4, 2/2577) it takes his `journey` teleport, which
// the walk is refused, and never sees the door the walk has to go back out through.
//
// AppServices binds a run's route ports to these, and so does the runner's test world.
public static class QuestRunRoutes
{
    // The filter a walk under these terms is planned with.
    public static IRoomFilter WalkFilter(AutoWalkManager walker, MovementFilter movement, QuestRunWalkTerms terms) =>
        OnPaper(walker.AutomaticWalkFilter(terms.Teleports) ?? movement, movement, terms);

    private static IRoomFilter OnPaper(IRoomFilter filter, MovementFilter movement, QuestRunWalkTerms terms) =>
        terms.Items.Count == 0 ? filter
            : new ItemsOnPaperFilter(filter, terms.Items, (room, items) => HazardCountered(movement, room, items));

    // Whether a room's cast-on-enter hazard is safe to walk into with some items in hand
    // on top of what is carried. Never for a hazard whose counter protects nobody (the
    // lake's sea rooms teleport a boat's holder too).
    private static bool HazardCountered(MovementFilter movement, RoomKey room, IReadOnlyCollection<int> items) =>
        movement.Hazards is { } hazards && movement.RoomEntrySpellProbe is { } spellOf
        && hazards.HazardForSpell(spellOf(room)) is { } hazard && MovementFilter.HazardCounterProtects(hazard)
        && hazard.IsSatisfiedBy(id => items.Contains(id) || movement.ItemCarriedProbe?.Invoke(id) == true);

    // Steps the walk takes as things stand; null with no way.
    public static int? Steps(BfsMapper bfs, AutoWalkManager walker, MovementFilter movement, QuestRunWalkTerms terms,
        RoomKey from, RoomKey to) =>
        bfs.DistanceBetween(from, to, WalkFilter(walker, movement, terms));

    // Steps to each of some rooms, in one search; a room with no way to it is left out.
    public static IReadOnlyDictionary<RoomKey, int> StepsToEach(BfsMapper bfs, AutoWalkManager walker, MovementFilter movement,
        QuestRunWalkTerms terms, RoomKey from, IReadOnlyCollection<RoomKey> rooms) =>
        bfs.ComputeDistancesTo(from, rooms, WalkFilter(walker, movement, terms));

    // The gates the walk has to have opened for it: the ones still shut on the way it
    // would take with every gate item in hand, in the order it meets them, each with the
    // room it is crossed from; a gate whose items the terms take as carried is left out.
    // Empty when the walk has no way even then, or needs nothing more.
    //
    // The shortest way with every gate open is not the way that needs the least: from
    // Balthazar's study (Anomaly v1.0.4, 2/2577) it runs through his teleport onto the
    // lake and a door that wants the dragon key, where the walk out of Rhudaur's own
    // door needs neither. So a hazard is gone round where a way round exists, and an
    // item gate is counted only when no way round it does (the route picker's own test
    // for a gate that is a shortcut, RouteChoicePlanner.ClassifyGates).
    public static IReadOnlyList<(RoomKey Room, Direction Dir, RouteRequirement Requirement)> Gates(
        BfsMapper bfs, RoomGraphManager graph, AutoWalkManager walker, MovementFilter movement, QuestRunWalkTerms terms,
        RoomKey from, RoomKey to)
    {
        ArgumentNullException.ThrowIfNull(bfs);
        ArgumentNullException.ThrowIfNull(graph);
        IRoomFilter walk = WalkFilter(walker, movement, terms);
        List<(RoomKey Room, Direction Dir, RouteRequirement Requirement)> Shut(IReadOnlyList<Direction> path) =>
            RouteChoicePlanner.PositionedGates(graph, movement, from, path)
                .Where(g => !g.Requirement.ItemIds.All(terms.Items.Contains))
                .ToList();

        bool roundHazards = true;
        IReadOnlyList<Direction>? gated;
        using (movement.SuspendAcquirableGatesButUncounteredHazards())
            gated = bfs.FindPath(from, to, walk);
        if (gated is not { Count: > 0 })
        {
            roundHazards = false;
            using (movement.SuspendAcquirableGatesButUnprotectableHazards())
                gated = bfs.FindPath(from, to, walk);
        }
        if (gated is not { Count: > 0 }) return Array.Empty<(RoomKey, Direction, RouteRequirement)>();

        IDisposable Keeping(IReadOnlyCollection<int> shut) => roundHazards
            ? movement.SuspendAcquirableGatesExcept(shut, keepUncounteredHazards: true)
            : movement.SuspendAcquirableGatesExceptUnprotectable(shut);
        List<int> optional = new();
        foreach (int item in Shut(gated).Where(g => g.Requirement.Kind != RouteRequirementKind.HazardProtection)
                     .SelectMany(g => g.Requirement.ItemIds).Distinct().ToList())
            using (Keeping(new[] { item }))
                if (bfs.FindPath(from, to, walk) is not null) optional.Add(item);
        if (optional.Count > 0)
            using (Keeping(optional))
                if (bfs.FindPath(from, to, walk) is { Count: > 0 } round) gated = round;
        return Shut(gated);
    }

    // The same gates as the items that open each: any one of a hazard's counters, a door's
    // key, a passage's item. A hazard nothing protects against is left out, since nothing
    // fetched opens it.
    public static IReadOnlyList<IReadOnlyList<int>> GateItems(
        BfsMapper bfs, RoomGraphManager graph, AutoWalkManager walker, MovementFilter movement, QuestRunWalkTerms terms,
        RoomKey from, RoomKey to) =>
        Gates(bfs, graph, walker, movement, terms, from, to)
            .Where(g => !g.Requirement.Carried && !g.Requirement.NoProtection && g.Requirement.ItemIds.Count > 0
                && !g.Requirement.ItemIds.Any(terms.Items.Contains))
            .Select(g => g.Requirement.ItemIds)
            .ToList();

    // The items of the exits on the walk's way that each character crossing has to carry
    // for itself (an `Item:` or `Ticket:` exit's), whether held or not: the copy in a
    // leader's pack takes the leader across and nobody else. The way is the one the walk
    // takes as things stand, or with none, the one it takes once its gates are opened.
    public static IReadOnlyCollection<int> EachCarries(
        BfsMapper bfs, RoomGraphManager graph, AutoWalkManager walker, MovementFilter movement, QuestRunWalkTerms terms,
        RoomKey from, RoomKey to)
    {
        ArgumentNullException.ThrowIfNull(bfs);
        ArgumentNullException.ThrowIfNull(graph);
        IRoomFilter walk = WalkFilter(walker, movement, terms);
        IReadOnlyList<Direction>? path = bfs.FindPath(from, to, walk);
        if (path is null)
            using (movement.SuspendAcquirableGatesButUncounteredHazards())
                path = bfs.FindPath(from, to, walk);
        if (path is null)
            using (movement.SuspendAcquirableGatesButUnprotectableHazards())
                path = bfs.FindPath(from, to, walk);
        if (path is null) return Array.Empty<int>();

        List<int> items = new();
        RoomKey at = from;
        foreach (Direction dir in path)
        {
            if (graph.GetRoom(at) is not { } room || !room.Exits.TryGetValue(dir, out RoomExit exit)) break;
            if (exit.Hint is RoomExitHint.Item or RoomExitHint.Ticket && exit.KeyItemId > 0 && !items.Contains(exit.KeyItemId))
                items.Add(exit.KeyItemId);
            at = exit.Target;
        }
        return items;
    }

    // The teleports that stand between the walk and a way there: as things stand it has
    // none, and the same walk free to take any teleport has one. One of the teleports on
    // that route may be enough alone (another way round can need only that one), so each
    // is tried by itself before all of them are named. Empty when the walk has a way, or
    // no teleport would give it one. Each is named by its line on Settings → Teleports,
    // with the exits that line covers.
    //
    // A way that wants a gate opened as well as a teleport is asked the same with the
    // gates stood down: the teleport is the player's to allow before the run fetches
    // anything for what lies beyond it. Gates alone in the way name no teleport.
    public static IReadOnlyList<QuestRunTeleport> TeleportsNeeded(
        BfsMapper bfs, RoomGraphManager graph, AutoWalkManager walker, MovementFilter movement, QuestRunWalkTerms terms,
        RoomKey from, RoomKey to)
    {
        ArgumentNullException.ThrowIfNull(bfs);
        ArgumentNullException.ThrowIfNull(graph);
        IRoomFilter walk = WalkFilter(walker, movement, terms);
        if (bfs.FindPath(from, to, walk) is not null) return Array.Empty<QuestRunTeleport>();
        IRoomFilter free = OnPaper(movement, movement, terms);
        if (bfs.FindPath(from, to, free) is { } open) return Named(open);
        using (movement.SuspendAcquirableGatesButUnprotectableHazards())
        {
            if (bfs.FindPath(from, to, walk) is not null || bfs.FindPath(from, to, free) is not { } gated)
                return Array.Empty<QuestRunTeleport>();
            // Named here, so each teleport is tried with the gates still down.
            return Named(gated);
        }

        IReadOnlyList<QuestRunTeleport> Named(IReadOnlyList<Direction> route)
        {
            List<(RoomKey From, RoomKey To)> refused = new();
            RoomKey at = from;
            foreach (Direction dir in route)
            {
                if (graph.GetRoom(at) is not { } room || !room.Exits.TryGetValue(dir, out RoomExit exit)) break;
                if (AutomaticWalkTeleportFilter.IsTeleport(in exit) && walk.IsExitRefused(at, in exit)
                    && !refused.Contains((at, exit.Target)))
                    refused.Add((at, exit.Target));
                at = exit.Target;
            }

            List<QuestRunTeleport> lines = new();
            foreach ((RoomKey From, RoomKey To) exit in refused)
            {
                (string title, IReadOnlyList<(RoomKey From, RoomKey To)> exits) = walker.TeleportLine(exit);
                QuestRunTeleport line = new(title, exits);
                QuestRunWalkTerms with = terms with { Teleports = terms.Teleports.Concat(exits).ToList() };
                if (bfs.FindPath(from, to, WalkFilter(walker, movement, with)) is not null) return new[] { line };
                if (!lines.Any(l => l.Title == title)) lines.Add(line);
            }
            return lines;
        }
    }
}
