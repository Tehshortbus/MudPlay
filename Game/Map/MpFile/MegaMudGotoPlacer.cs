namespace MudPlay.Game.Map.MpFile;

// Finds the room a MegaMUD Rooms.md entry (a GOTO) names on our map. The entry has
// no map/room, only its room's hashExits, and usually a "-map room" hint at the end
// of its name. The hint is the author's word for the room, so it wins when the
// room's name hash agrees (its exits may have changed since); otherwise a room the
// full hash matches alone. Anything else isn't placed: the user places it by hand
// or skips it.
public sealed class MegaMudGotoPlacer
{
    private readonly RoomGraphManager _graph;
    private readonly ILookup<string, RoomKey> _byHash;

    public MegaMudGotoPlacer(RoomGraphManager graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        _graph = graph;
        _byHash = graph.Rooms.ToLookup(r => MegaMudHash.ComputeHashExits(r), r => r.Key, StringComparer.OrdinalIgnoreCase);
    }

    public MegaMudGotoPlacement Place(MegaMudRoomEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        RoomKey? hint = MpFileImporter.MapRoomHint(entry.Name) is { } k && _graph.GetRoom(k) is not null ? k : null;
        List<RoomKey> hashHits = _byHash[entry.HashExits].Take(2).ToList();

        if (hint is { } h)
        {
            Room room = _graph.GetRoom(h)!;
            if (string.Equals(MegaMudHash.ComputeHashExits(room), entry.HashExits, StringComparison.OrdinalIgnoreCase))
                return new MegaMudGotoPlacement(h, hint);
            if (MegaMudHash.Split(entry.HashExits).NameHash is { } nameHash
                && string.Equals(MegaMudHash.ComputeNameHash(room.Name), nameHash, StringComparison.OrdinalIgnoreCase))
                return new MegaMudGotoPlacement(h, hint);
        }
        return new MegaMudGotoPlacement(hashHits.Count == 1 ? hashHits[0] : null, hint);
    }

    // The GOTO's label: its name without the "-map room" hint.
    public static string Label(MegaMudRoomEntry entry) => MpFileImporter.StripMapRoomSuffix(entry.Name);
}
