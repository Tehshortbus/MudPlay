using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MudPlay.Services.Update;

// Where an update works. The download, the build unpacked from it and the swap's
// backup of the files it replaces share one folder: about six times the download
// (a 96 MB archive unpacks to a 238 MB program, and the backup is another copy of
// the old one). The temp folder comes first, but on Linux it is often a small RAM
// disk (tmpfs) that can't hold that, so the app's data folder, on the user's own
// disk, is the fallback.
public static class UpdateStaging
{
    private const long SizeFactor = 6;
    private const long Slack = 64L * 1024 * 1024;

    // FreeBytes is null when the folder's disk can't be measured.
    public readonly record struct Place(string Folder, long? FreeBytes);

    public static long Needed(long downloadBytes) => downloadBytes * SizeFactor + Slack;

    // The temp folder, then the data folder's (measured at the data folder, which
    // exists, since its staging folder may not yet).
    public static IReadOnlyList<Place> Places() =>
    [
        new(Path.GetTempPath(), FreeSpace(Path.GetTempPath())),
        new(AppPaths.UpdateStagingDir, FreeSpace(AppPaths.DataRoot)),
    ];

    // The first place with room. One whose free space can't be read is tried
    // rather than refused: the update then fails as it always could, saying why.
    public static string? Pick(IReadOnlyList<Place> places, long needed) =>
        places.FirstOrDefault(p => p.FreeBytes is not { } free || free >= needed).Folder;

    public static string Describe(IReadOnlyList<Place> places) =>
        string.Join(", ", places.Select(p => $"{p.Folder} {(p.FreeBytes is { } f ? Mb(f) + " MB" : "unknown")} free"));

    public static string NoRoom(IReadOnlyList<Place> places, long needed) =>
        $"not enough free disk space to update: it needs about {Mb(needed)} MB ({Describe(places)})";

    private static long? FreeSpace(string folder)
    {
        try
        {
            // Windows measures a drive by its root; elsewhere statfs takes any path
            // on the filesystem, so a mount such as /tmp is measured on its own.
            string probe = OperatingSystem.IsWindows() ? Path.GetPathRoot(Path.GetFullPath(folder)) ?? folder : folder;
            return new DriveInfo(probe).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    private static string Mb(long bytes) => (bytes / (1024 * 1024)).ToString("N0");
}
