namespace MudPlay.Game.Map.MpFile;

// One file of a batch and what became of it.
public sealed class MpBatchItem(string path, MpLoopFile? file, MegaMudRoomsFile? roomsMd)
{
    public string Path { get; } = path;
    public MpLoopFile? File { get; } = file;
    public MegaMudRoomsFile? RoomsMd { get; } = roomsMd;
    public MpBatchState State { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Folder { get; set; } = string.Empty;
    public MpTranslation? Translation { get; set; }
    public IReadOnlyList<LoopWaypoint>? Waypoints { get; set; }
}
