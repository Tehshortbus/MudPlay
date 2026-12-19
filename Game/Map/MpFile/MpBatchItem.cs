namespace MudPlay.Game.Map.MpFile;

// One file of a batch and what became of it.
public sealed class MpBatchItem(string path, MpLoopFile? file, MegaMudRoomsFile? roomsMd)
{
    public string Path { get; } = path;
    public MpLoopFile? File { get; private set; } = file;
    public MegaMudRoomsFile? RoomsMd { get; private set; } = roomsMd;
    public MpBatchState State { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Folder { get; set; } = string.Empty;
    public MpTranslation? Translation { get; set; }
    public IReadOnlyList<LoopWaypoint>? Waypoints { get; set; }

    // A file the batch is done with (a path, a loop MudPlay has) keeps only what the
    // report shows: an install's hundreds of them would otherwise hold their steps
    // and translations until the last review window closes.
    internal void Release()
    {
        File = null;
        RoomsMd = null;
        Translation = null;
        Waypoints = null;
    }
}
