using MudPlay.Game.Map;

namespace MudPlay.Services;

// The avoided-room sets the Navigation window's chips put on and take off (AvoidRoomSetStore:
// the built-in ones as the player has left them, and the player's own), against the
// loaded character's avoided rooms (MovementFilter). A set is on while every one of its
// rooms in the loaded game data is avoided. Taking it off leaves the rooms another set
// that is on still wants, so two sets that share a room don't undo each other.
public sealed class AvoidRoomSets
{
    private readonly MovementFilter _filter;
    private readonly RoomGraphManager _graph;
    private readonly AvoidRoomSetStore _store;
    private readonly LogService? _log;

    public AvoidRoomSets(MovementFilter filter, RoomGraphManager graph, AvoidRoomSetStore store, LogService? log = null)
    {
        _filter = filter ?? throw new ArgumentNullException(nameof(filter));
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _log = log;
    }

    public AvoidRoomSetStore Store => _store;

    // In the order they were made, the built-in ones first.
    public IReadOnlyList<AvoidRoomSet> All => _store.Sets;

    public bool IsOn(AvoidRoomSet set)
    {
        ArgumentNullException.ThrowIfNull(set);
        IReadOnlyList<RoomKey> rooms = set.RoomsIn(_graph);
        return rooms.Count > 0 && rooms.All(_filter.IsAvoided);
    }

    // Each avoided room a set that is on holds, with those sets' names: the chips that put
    // it there, for the avoid / stash rooms editor's Source column.
    public Dictionary<RoomKey, List<string>> ChipsHolding()
    {
        Dictionary<RoomKey, List<string>> holding = new();
        foreach (AvoidRoomSet set in All.Where(IsOn))
            foreach (RoomKey room in set.RoomsIn(_graph))
            {
                if (!holding.TryGetValue(room, out List<string>? names)) holding[room] = names = new List<string>();
                names.Add(set.Name);
            }
        return holding;
    }

    // The warning to ask before these avoided rooms are taken away, when a set that is
    // on put any of them there: which rooms, which sets, and that the sets go off (user,
    // 2026-12-04). Null when no set that is on has any of them.
    public string? TakingOffWarning(IReadOnlyCollection<RoomKey> removed)
    {
        ArgumentNullException.ThrowIfNull(removed);
        List<(AvoidRoomSet Set, List<RoomKey> Rooms)> hit = All.Where(IsOn)
            .Select(set => (set, set.RoomsIn(_graph).Where(removed.Contains).ToList()))
            .Where(x => x.Item2.Count > 0).ToList();
        if (hit.Count == 0) return null;
        string Room(RoomKey key) => _graph.GetRoom(key) is { } room ? $"{key} ({room.DisplayName})" : key.ToString();
        string lines = string.Join("\n", hit.Select(x => $"{string.Join(", ", x.Rooms.Select(Room))}: put there by the \"{x.Set.Name}\" chip"));
        string chips = hit.Count == 1 ? $"the \"{hit[0].Set.Name}\" chip off" : "those chips off";
        return $"{lines}\n\nRemoving it takes {chips}. Remove it anyway?";
    }

    // Puts the set on when it's off and off when it's on, in one save; false when the
    // loaded game data has none of its rooms.
    public bool Toggle(AvoidRoomSet set)
    {
        ArgumentNullException.ThrowIfNull(set);
        IReadOnlyList<RoomKey> rooms = set.RoomsIn(_graph);
        if (rooms.Count == 0) return false;
        HashSet<RoomKey> avoided = _filter.Avoided.ToHashSet();
        if (rooms.All(avoided.Contains))
        {
            HashSet<RoomKey> kept = All.Where(other => other != set && IsOn(other)).SelectMany(other => other.RoomsIn(_graph)).ToHashSet();
            avoided.ExceptWith(rooms.Where(r => !kept.Contains(r)));
            _log?.Info("Navigation", $"Avoided-room set \"{set.Name}\" taken off ({string.Join(", ", rooms)}).");
        }
        else
        {
            avoided.UnionWith(rooms);
            _log?.Info("Navigation", $"Avoided-room set \"{set.Name}\" put on ({string.Join(", ", rooms)}).");
        }
        _filter.ReplaceAll(avoided, _filter.Stash.ToList());
        return true;
    }
}
