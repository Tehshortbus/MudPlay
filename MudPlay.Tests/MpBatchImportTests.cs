using MudPlay.Game.Map;
using MudPlay.Game.Map.MpFile;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// The batch .mp import (Navigation's several files or a folder, and the MegaMUD
// install import): paths refused, loops MudPlay has left, clean loops saved, a loop
// whose start isn't found placed by hand.
public sealed class MpBatchImportTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mudplay-mpbatch-tests-" + Path.GetRandomFileName());
    private readonly string _set = "mpbatch-" + Path.GetRandomFileName().Replace(".", "");
    private readonly RoomGraphManager _graph;
    private readonly LoopManager _loops;
    private readonly MpBatchImport _batch;

    // A square: 1/1 Start —N→ 1/2 North —E→ 1/4 Corner —S→ 1/3 East —W→ 1/1.
    private const string Square = """
        [
          { "Map Number": 1, "Room Number": 1, "Name": "Start",
            "N": "1/2", "S": "0", "E": "1/3", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 2, "Name": "North",
            "N": "0", "S": "1/1", "E": "1/4", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 3, "Name": "East",
            "N": "1/4", "S": "0", "E": "0", "W": "1/1", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 4, "Name": "Corner",
            "N": "0", "S": "1/3", "E": "0", "W": "1/2", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" }
        ]
        """;

    public MpBatchImportTests()
    {
        ScratchRoot.Require();
        Directory.CreateDirectory(Path.Combine(_root, _set));
        File.WriteAllText(Path.Combine(_root, _set, "Rooms.json"), Square);
        GameDataCache cache = new(_root);
        cache.SwitchSet(_set);
        _graph = new RoomGraphManager(cache);
        _graph.OnActiveSetChanged(_set);
        _loops = new LoopManager(new BfsMapper(_graph), _graph);
        _loops.LoadAll(_set);
        _batch = new MpBatchImport(new MpFileImporter(_graph), _loops, filter: null, log: null);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { /* best-effort cleanup of a scratch folder */ }
        // DirectoryNotFoundException too: nothing was saved.
        try { Directory.Delete(AppPaths.GameDataSetDir(_set), recursive: true); }
        catch (IOException) { /* best-effort cleanup of a scratch folder */ }
    }

    private string H(int room) => MegaMudHash.ComputeHashExits(_graph.GetRoom(new RoomKey(1, room))!);

    // The square walked from Start; startHash/endHash stand for the header's.
    private string Mp(string name, string? startHash = null, string? endHash = null, string label = "", string group = "Square Group")
    {
        string[] steps = { $"{H(1)}:0000:n", $"{H(2)}:0000:e", $"{H(4)}:0000:s", $"{H(3)}:0000:w" };
        string path = Path.Combine(_root, "in", name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path,
            $"[{label}][Tester]\n[SQRE:{group}:Start]\n{startHash ?? H(1)}:{endHash ?? startHash ?? H(1)}:4:-1:0:::\n" + string.Join("\n", steps));
        return path;
    }

    private Task<IReadOnlyList<MpBatchItem>> Scan(params string[] files) =>
        _batch.ScanAsync(files, _ => null, _batch.KnownRoutes(), () => Task.CompletedTask);

    [Fact]
    public async Task Scan_SavesNothing_SortsALoopAPathAndAnUnreadableFile()
    {
        string loop = Mp("SQRELOOP.mp");
        string path = Mp("SQREPATH.mp", endHash: H(4));
        string junk = Path.Combine(_root, "in", "JUNK.mp");
        File.WriteAllText(junk, "not a path file");

        IReadOnlyList<MpBatchItem> items = await Scan(loop, path, junk);

        Assert.Equal(new[] { MpBatchState.Ready, MpBatchState.NotALoop, MpBatchState.Unreadable }, items.Select(i => i.State));
        Assert.Equal(("SQRELOOP", "Square Group"), (items[0].Name, items[0].Folder));
        Assert.Empty(_loops.Loops);
    }

    [Fact]
    public async Task Save_PutsTheLoopInItsGroupFolder_AndTheSameRouteIsThenAlreadyThere()
    {
        MpBatchItem item = (await Scan(Mp("SQRELOOP.mp", label: "Square loop-1 1")))[0];

        Assert.True(_batch.Save(item, item.Name, replace: false));

        Loop saved = Assert.Single(_loops.Loops);
        Assert.Equal(("Square loop", "Square Group", 4), (saved.Name, saved.Folder, saved.Waypoints.Count));
        MpBatchItem again = (await Scan(Mp("OTHER.mp")))[0];
        Assert.Equal(MpBatchState.AlreadyHave, again.State);
        Assert.Contains("Square loop", again.Reason);
    }

    // Replace saves over the loop of that name rather than deleting it first, so the
    // name is never without a loop; a group that can't be a folder here puts the
    // loop at the top instead of refusing it.
    [Fact]
    public async Task Replace_SavesOverTheLoop_AndAnUnusableGroupGoesToTheTop()
    {
        Assert.True(_loops.Save(new Loop("SQRELOOP", [new LoopWaypoint(new RoomKey(1, 1)), new LoopWaypoint(new RoomKey(1, 2))])));
        MpBatchItem item = (await Scan(Mp("SQRELOOP.mp", group: AppPaths.RefusedName)))[0];
        Assert.Equal(MpBatchState.Ready, item.State);

        Assert.True(_batch.Save(item, item.Name, replace: true));

        Loop saved = Assert.Single(_loops.Loops);
        Assert.Equal(("SQRELOOP", "", 4), (saved.Name, saved.Folder, saved.Waypoints.Count));
    }

    [Fact]
    public async Task AStartNotOnTheMap_WaitsForTheUser_ThenTranslatesFromTheRoomGiven()
    {
        MpBatchItem item = (await Scan(Mp("LOST.mp", startHash: "ZZZZZZZZ")))[0];
        Assert.Equal(MpBatchState.NeedsStart, item.State);

        _batch.PlaceStart(item, new RoomKey(1, 1), _batch.KnownRoutes());

        Assert.NotEqual(MpBatchState.NeedsStart, item.State);
        Assert.Equal(new RoomKey(1, 1), item.Waypoints![0].Key);
    }

    [Fact]
    public void Files_TakesFoldersWithTheirSubfolders_EachFileOnce()
    {
        string a = Mp("A.mp");
        string b = Mp(Path.Combine("deeper", "B.MP"));
        File.WriteAllText(Path.Combine(_root, "in", "notes.txt"), "x");

        IReadOnlyList<string> files = MpBatchImport.Files([Path.Combine(_root, "in"), a]);

        Assert.Equal(new[] { a, b }.Order(StringComparer.OrdinalIgnoreCase), files);
    }
}
