namespace MudPlay.Game.Map;

// The route filter of a plan laid out before it is walked: everything the filter it
// wraps says, with some items taken as carried. A quest run's preview plans to hunt a
// door key and then lays out the walks that come after the hunt, which the pack of the
// moment can't answer for. Standing every item gate down instead (the filters' own
// SuspendAcquirableGates) opens too much: from Rhudaur to the Outpost (Anomaly v1.0.4)
// it finds a way past a hidden exit that wants an amber talisman nobody has.
//
// Only an exit shut for want of such an item opens: a door's key, a passage's item, and
// the counter to the hazard of the room beyond (the rope and grapple a run buys for the
// pit down to the Library). Whatever else shuts it (a level, a toll, a hazard the items
// don't counter) still does.
public sealed class ItemsOnPaperFilter : IRoomFilter
{
    private readonly IRoomFilter _inner;
    private readonly IReadOnlyCollection<int> _items;
    private readonly Func<RoomKey, IReadOnlyCollection<int>, bool>? _hazardCountered;

    // hazardCountered says whether a room's cast-on-enter hazard is one the items, with
    // what is carried, make safe to walk into; unset, no hazard room opens on paper.
    public ItemsOnPaperFilter(IRoomFilter inner, IReadOnlyCollection<int> items,
        Func<RoomKey, IReadOnlyCollection<int>, bool>? hazardCountered = null)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(items);
        _inner = inner;
        _items = items;
        _hazardCountered = hazardCountered;
    }

    public bool IsExitBlocked(in RoomExit exit) => _inner.IsExitBlocked(in exit) && !OpenedOnPaper(in exit);

    public ExitBlockReason DescribeExitBlock(in RoomExit exit) =>
        OpenedOnPaper(in exit) ? ExitBlockReason.None : _inner.DescribeExitBlock(in exit);

    // Shut only for want of items, every one of which is among those taken as carried.
    private bool OpenedOnPaper(in RoomExit exit)
    {
        ExitBlockReason why = _inner.DescribeExitBlock(in exit);
        const ExitBlockReason forItems = ExitBlockReason.LockedDoor | ExitBlockReason.Item | ExitBlockReason.Hazard;
        if (why == ExitBlockReason.None || (why & ~forItems) != ExitBlockReason.None) return false;
        if ((why & ExitBlockReason.Hazard) != ExitBlockReason.None && _hazardCountered?.Invoke(exit.Target, _items) != true)
            return false;
        if ((why & (ExitBlockReason.LockedDoor | ExitBlockReason.Item)) == ExitBlockReason.None) return true;
        if (exit.Hint == RoomExitHint.KeyLocked) return exit.KeyItemId > 0 && _items.Contains(exit.KeyItemId);
        IReadOnlyList<int> wanted = ExitGateItems.Of(in exit);
        return wanted.Count > 0 && wanted.All(_items.Contains);
    }

    public bool IsExitRefused(RoomKey from, in RoomExit exit) => _inner.IsExitRefused(from, in exit);
    public bool IsAvoided(RoomKey key) => _inner.IsAvoided(key);
    public IDisposable? BeginSearch() => _inner.BeginSearch();
    public bool IsExitHeldOpen(RoomKey from, in RoomExit exit) => _inner.IsExitHeldOpen(from, in exit);
    public bool IsPoorOddsDoor(in RoomExit exit) => _inner.IsPoorOddsDoor(in exit);
    public string? DescribeDoorRefusal(in RoomExit exit) => _inner.DescribeDoorRefusal(in exit);
    public string? DescribePurseFor(in RoomExit exit) => _inner.DescribePurseFor(in exit);
    public bool IsOwnPurseShort(in RoomExit exit) => _inner.IsOwnPurseShort(in exit);
    public int DoorRuleStamp => _inner.DoorRuleStamp;
    public bool IsBoatPassable(in BoatPassage passage) => _inner.IsBoatPassable(in passage);
    public ExitBlockReason DescribeBoatBlock(in BoatPassage passage) => _inner.DescribeBoatBlock(in passage);
    public void WarmForBoat() => _inner.WarmForBoat();
    public void WarmForRoute(BfsMapper bfs, RoomKey source, RoomKey destination) => _inner.WarmForRoute(bfs, source, destination);
    public IDisposable SuspendAcquirableGates() => _inner.SuspendAcquirableGates();
    public IDisposable SuspendAcquirableGatesButUncounteredHazards() => _inner.SuspendAcquirableGatesButUncounteredHazards();
    public IDisposable SuspendAcquirableGatesExcept(
        IReadOnlyCollection<int> keepClosed, bool keepUncounteredHazards = false,
        IReadOnlyCollection<RoomKey>? openHazardRooms = null) =>
        _inner.SuspendAcquirableGatesExcept(keepClosed, keepUncounteredHazards, openHazardRooms);
    public bool IsClosedToRoutes(RoomKey room) => _inner.IsClosedToRoutes(room);
    public ClosedRoomTerms? CrossingTerms(RoomKey room) => _inner.CrossingTerms(room);
    public bool MayCrossClosedRooms() => _inner.MayCrossClosedRooms();
    public bool TeleportsOnArrival(RoomKey room) => _inner.TeleportsOnArrival(room);
    public IDisposable SuspendAcquirableGatesButUnprotectableHazards() => _inner.SuspendAcquirableGatesButUnprotectableHazards();
}
