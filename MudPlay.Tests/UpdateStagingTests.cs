using MudPlay.Services;
using MudPlay.Services.Update;
using Xunit;

namespace MudPlay.Tests;

public sealed class UpdateStagingTests
{
    private const long Mb = 1024 * 1024;
    private static readonly long Download = 96 * Mb;

    [Fact]
    public void TempWithRoom_StagesInTemp()
    {
        UpdateStaging.Place[] places = [new("/tmp/", 4000 * Mb), new("/home/u/data/Update staging", 100_000 * Mb)];
        Assert.Equal("/tmp/", UpdateStaging.Pick(places, UpdateStaging.Needed(Download)));
    }

    // A tmpfs /tmp with a couple of hundred MB free can't hold the download, the
    // unpacked build and the backup; the user's disk can.
    [Fact]
    public void SmallTemp_StagesInTheDataFolder()
    {
        UpdateStaging.Place[] places = [new("/tmp/", 300 * Mb), new("/home/u/data/Update staging", 100_000 * Mb)];
        Assert.Equal("/home/u/data/Update staging", UpdateStaging.Pick(places, UpdateStaging.Needed(Download)));
    }

    [Fact]
    public void NoRoomAnywhere_IsRefusedSayingWhatEachHas()
    {
        UpdateStaging.Place[] places = [new("/tmp/", 300 * Mb), new("/home/u/data/Update staging", 200 * Mb)];
        long needed = UpdateStaging.Needed(Download);

        Assert.Null(UpdateStaging.Pick(places, needed));
        string why = UpdateStaging.NoRoom(places, needed);
        Assert.Contains($"{needed / Mb:N0} MB", why);
        Assert.Contains("/tmp/ 300 MB free", why);
        Assert.Contains("/home/u/data/Update staging 200 MB free", why);
    }

    [Fact]
    public void UnmeasuredFolder_IsTried()
    {
        UpdateStaging.Place[] places = [new("/tmp/", null), new("/home/u/data/Update staging", 100_000 * Mb)];
        Assert.Equal("/tmp/", UpdateStaging.Pick(places, UpdateStaging.Needed(Download)));
    }

    // The real places measure on this system: Windows by drive root, elsewhere by path.
    [Fact]
    public void Places_AreTempThenTheDataFolder_BothMeasured()
    {
        IReadOnlyList<UpdateStaging.Place> places = UpdateStaging.Places();

        Assert.Equal(Path.GetTempPath(), places[0].Folder);
        Assert.Equal(AppPaths.UpdateStagingDir, places[1].Folder);
        Assert.All(places, p => Assert.True(p.FreeBytes > 0, $"{p.Folder} not measured"));
    }
}
