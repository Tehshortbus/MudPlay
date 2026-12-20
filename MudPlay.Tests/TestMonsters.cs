using System.IO;
using System.Text.Json.Nodes;
using MudPlay.Services;

namespace MudPlay.Tests;

// The monsters a test's room classifier knows: rows of the active set's Monsters
// table, as an MDB import leaves them, since the classifier knows a monster from that
// table alone. Over a set of its own, or over the active set of a cache the test made
// (its other tables are left as they are).
public sealed class TestMonsters : IDisposable
{
    private readonly string? _ownRoot;

    public GameDataCache Cache { get; }

    public TestMonsters()
    {
        _ownRoot = Path.Combine(Path.GetTempPath(), "mudplay-test-monsters-" + Path.GetRandomFileName());
        Directory.CreateDirectory(Path.Combine(_ownRoot, "monsters"));
        Cache = new GameDataCache(_ownRoot);
        Cache.SwitchSet("monsters");
    }

    public TestMonsters(GameDataCache cache)
    {
        ArgumentNullException.ThrowIfNull(cache);
        Cache = cache;
    }

    // A Monsters row, read by the next lookup.
    public void Add(int number, string name)
    {
        string set = Cache.ActiveSet ?? throw new InvalidOperationException("The cache has no active set to hold monsters.");
        string file = Path.Combine(Cache.GameDataRoot, set, "Monsters.json");
        JsonArray rows = File.Exists(file) ? JsonNode.Parse(File.ReadAllText(file))!.AsArray() : [];
        rows.Add(new JsonObject { ["Number"] = number, ["Name"] = name });
        File.WriteAllText(file, rows.ToJsonString());
        Cache.DiscoveredRecordsChanged("Monsters");
    }

    public void Dispose()
    {
        if (_ownRoot is null || !Directory.Exists(_ownRoot)) return;
        try { Directory.Delete(_ownRoot, recursive: true); }
        catch (IOException) { }   // a file still open elsewhere: the temp folder is left for the OS to clear
    }
}
