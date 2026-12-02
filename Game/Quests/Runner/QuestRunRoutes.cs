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
        OnPaper(walker.AutomaticWalkFilter(terms.Teleports) ?? movement, terms);

    private static IRoomFilter OnPaper(IRoomFilter filter, QuestRunWalkTerms terms) =>
        terms.Items.Count == 0 ? filter : new ItemsOnPaperFilter(filter, terms.Items);

    // Steps the walk takes as things stand; null with no way.
    public static int? Steps(BfsMapper bfs, AutoWalkManager walker, MovementFilter movement, QuestRunWalkTerms terms,
        RoomKey from, RoomKey to) =>
        bfs.DistanceBetween(from, to, WalkFilter(walker, movement, terms));

    // Steps to each of some rooms, in one search; a room with no way to it is left out.
    public static IReadOnlyDictionary<RoomKey, int> StepsToEach(BfsMapper bfs, AutoWalkManager walker, MovementFilter movement,
        QuestRunWalkTerms terms, RoomKey from, IReadOnlyCollection<RoomKey> rooms) =>
        bfs.ComputeDistancesTo(from, rooms, WalkFilter(walker, movement, terms));

    // The gates still shut on the way the walk would take with every gate item in hand,
    // in the order it meets them, each with the room it is crossed from; a gate whose
    // items the terms take as carried is left out. Empty when the walk has no way even
    // then, or needs nothing more.
    public static IReadOnlyList<(RoomKey Room, Direction Dir, RouteRequirement Requirement)> Gates(
        BfsMapper bfs, RoomGraphManager graph, AutoWalkManager walker, MovementFilter movement, QuestRunWalkTerms terms,
        RoomKey from, RoomKey to)
    {
        ArgumentNullException.ThrowIfNull(bfs);
        ArgumentNullException.ThrowIfNull(graph);
        IReadOnlyList<Direction>? gated;
        using (movement.SuspendAcquirableGatesButUnprotectableHazards())
            gated = bfs.FindPath(from, to, WalkFilter(walker, movement, terms));
        if (gated is not { Count: > 0 }) return Array.Empty<(RoomKey, Direction, RouteRequirement)>();
        return RouteChoicePlanner.PositionedGates(graph, movement, from, gated)
            .Where(g => !g.Requirement.ItemIds.All(terms.Items.Contains))
            .ToList();
    }

    // The teleports that stand between the walk and a way there: as things stand it has
    // none, and the same walk free to take any teleport has one. One of the teleports on
    // that route may be enough alone (another way round can need only that one), so each
    // is tried by itself before all of them are named. Empty when the walk has a way, or
    // no teleport would give it one. Each is named by its line on Settings → Teleports,
    // with the exits that line covers.
    public static IReadOnlyList<QuestRunTeleport> TeleportsNeeded(
        BfsMapper bfs, RoomGraphManager graph, AutoWalkManager walker, MovementFilter movement, QuestRunWalkTerms terms,
        RoomKey from, RoomKey to)
    {
        ArgumentNullException.ThrowIfNull(bfs);
        ArgumentNullException.ThrowIfNull(graph);
        IRoomFilter walk = WalkFilter(walker, movement, terms);
        if (bfs.FindPath(from, to, walk) is not null) return Array.Empty<QuestRunTeleport>();
        if (bfs.FindPath(from, to, OnPaper(movement, terms)) is not { } open) return Array.Empty<QuestRunTeleport>();

        List<(RoomKey From, RoomKey To)> refused = new();
        RoomKey at = from;
        foreach (Direction dir in open)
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
