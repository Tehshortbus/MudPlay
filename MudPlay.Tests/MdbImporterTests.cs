using System.IO;
using System.Linq;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// Surface tests for MdbImporter — covers folder
// bookkeeping, filename sanitization, and the missing-file early
// exit. The Jackcess read path runs against real .mdb / .accdb
// fixtures and is exercised manually via the Game Data → Import
// .mdb… flow.
public sealed class MdbImporterTests
{
    [Fact]
    public async Task ImportAsync_MissingFile_ReturnsFailureWithNotFoundMessage()
    {
        MdbImporter importer = new();
        string bogus = Path.Combine(Path.GetTempPath(), "definitely-not-a-real-file-12345.mdb");

        MdbImportResult result = await importer.ImportAsync(bogus);

        Assert.False(result.Success);
        Assert.Contains("not found", result.Message, System.StringComparison.OrdinalIgnoreCase);
        Assert.Equal(string.Empty, result.FolderName);
        Assert.Equal(0, result.TablesFound);
        Assert.Equal(0, result.TablesImported);
        Assert.Equal(0, result.TablesSkipped);
        Assert.Equal(0, result.RowsImported);
    }

    [Theory]
    [InlineData("Monsters",           "Monsters")]
    [InlineData("Spell Messages",     "Spell Messages")]
    [InlineData("Path/With/Slashes",  "Path_With_Slashes")]
    [InlineData("",                   "_unnamed")]
    [InlineData("   ",                "_unnamed")]
    public void MakeFilesystemSafe_StripsInvalidChars(string input, string expected)
    {
        // The colon edge-case differs between Linux and Windows
        // (Path.GetInvalidFileNameChars varies by platform), so we
        // assert the cross-platform-safe cases only.
        Assert.Equal(expected, MdbImporter.MakeFilesystemSafe(input));
    }

    // A database table named like one of the client's own files in the set is written
    // under another name: on Windows an Anomaly MDB's Messages table landed on
    // messages.json and was read as the user's message edits (Crash-20261101-094634).
    [Theory]
    [InlineData("Messages",  "messages.json",  "MdbMessages.json")]
    [InlineData("QUESTS",    "quests.json",    "MdbQUESTS.json")]
    [InlineData("Favorites", "Favorites.json", "MdbFavorites.json")]
    [InlineData("Monsters",  null,             "Monsters.json")]
    [InlineData("Spells",    null,             "Spells.json")]
    public void ATableNamedLikeAClientFile_IsWrittenUnderAnotherName(string table, string? clientFile, string written)
    {
        Assert.Equal(clientFile, MdbImporter.ClientFileFor("some-set", table));
        Assert.Equal(written, MdbImporter.ImportFileName("some-set", table));
    }

    // The renamed Messages table is the file the message catalogue reads.
    [Fact]
    public void TheMessagesTable_IsWrittenWhereTheCatalogueReadsIt()
        => Assert.Equal(MudPlay.Game.GameData.MdbMessageOverlay.TableName + ".json",
                        MdbImporter.ImportFileName("some-set", "Messages"));

    // A re-import replaces the set's tables with the staged ones, takes away a table
    // the previous import wrote that this export doesn't have (a stale Lairs.json would
    // keep feeding lairs the new data no longer lists), keeps a table it couldn't read,
    // and never touches the client's own files.
    [Fact]
    public void CommitStaged_ReplacesTables_DropsOnesTheNewExportLacks_KeepsUnreadAndClientFiles()
    {
        string root = Path.Combine(Path.GetTempPath(), "mudplay-commit-" + Path.GetRandomFileName());
        string staging = Path.Combine(root, "staging");
        string set = Path.Combine(root, "set");
        string manifest = Path.Combine(set, "mdb-import.json");
        Directory.CreateDirectory(staging);
        Directory.CreateDirectory(set);
        try
        {
            foreach (string f in new[] { "Rooms.json", "Lairs.json", "Shops.json", "messages.json" })
                File.WriteAllText(Path.Combine(set, f), "old");
            MdbImporter.CommitStaged(staging, set, manifest, new Dictionary<string, int>(),
                new HashSet<string>(), Manifest(("Rooms.json", 1), ("Lairs.json", 1), ("Shops.json", 1)));

            File.WriteAllText(Path.Combine(staging, "Rooms.json"), "new");
            List<string> removed = MdbImporter.CommitStaged(staging, set, manifest,
                new Dictionary<string, int> { ["Rooms.json"] = 2 }, new HashSet<string> { "Shops.json" },
                Manifest(("Rooms.json", 2)));

            Assert.Equal("new", File.ReadAllText(Path.Combine(set, "Rooms.json")));
            Assert.Equal(["Lairs.json"], removed);
            Assert.False(File.Exists(Path.Combine(set, "Lairs.json")));
            Assert.Equal("old", File.ReadAllText(Path.Combine(set, "Shops.json")));
            Assert.Equal("old", File.ReadAllText(Path.Combine(set, "messages.json")));
            Assert.Equal(2, MdbImporter.ReadManifest(manifest)!.Files["Rooms.json"]);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // A set imported before imports were recorded has no list of its table files, so
    // nothing in it is taken away.
    [Fact]
    public void CommitStaged_WithoutAnEarlierManifest_RemovesNothing()
    {
        string root = Path.Combine(Path.GetTempPath(), "mudplay-commit-" + Path.GetRandomFileName());
        string staging = Path.Combine(root, "staging");
        string set = Path.Combine(root, "set");
        Directory.CreateDirectory(staging);
        Directory.CreateDirectory(set);
        try
        {
            File.WriteAllText(Path.Combine(set, "Lairs.json"), "old");
            File.WriteAllText(Path.Combine(staging, "Rooms.json"), "new");

            List<string> removed = MdbImporter.CommitStaged(staging, set, Path.Combine(set, "mdb-import.json"),
                new Dictionary<string, int> { ["Rooms.json"] = 1 }, new HashSet<string>(), Manifest(("Rooms.json", 1)));

            Assert.Empty(removed);
            Assert.True(File.Exists(Path.Combine(set, "Lairs.json")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // The import reads a copy of the database, not the file a program may be saving.
    [Fact]
    public async Task Snapshot_CopiesTheDatabaseIntoStaging()
    {
        string root = Path.Combine(Path.GetTempPath(), "mudplay-snap-" + Path.GetRandomFileName());
        Directory.CreateDirectory(root);
        try
        {
            string source = Path.Combine(root, "realm.mdb");
            File.WriteAllBytes(source, [1, 2, 3, 4]);
            string staging = Directory.CreateDirectory(Path.Combine(root, "staging")).FullName;

            string copy = await MdbImporter.SnapshotAsync(source, staging, CancellationToken.None);

            Assert.StartsWith(staging, copy);
            Assert.Equal([1, 2, 3, 4], File.ReadAllBytes(copy));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static MdbImportManifest Manifest(params (string File, int Rows)[] files) =>
        new("realm.mdb", 4, DateTime.UtcNow, DateTime.UtcNow, files.ToDictionary(f => f.File, f => f.Rows), []);

    // The post-write round-trip check that gates the per-table import retry: a
    // truncated / malformed file is rejected so the importer retries (and, if it
    // stays bad, reports the table skipped instead of shipping a crasher).
    [Fact]
    public void TableJsonParses_TrueForValid_FalseForMalformedOrMissing()
    {
        string dir = Path.Combine(Path.GetTempPath(), "mudplay-tjp-" + Path.GetRandomFileName());
        Directory.CreateDirectory(dir);
        try
        {
            string good = Path.Combine(dir, "good.json");
            File.WriteAllText(good, "[{\"Name\":\"Goblin\"}]");
            Assert.True(MdbImporter.TableJsonParses(good));

            string bad = Path.Combine(dir, "bad.json");
            // A raw 0x1E mid-string — the exact corruption the crash report carried.
            File.WriteAllText(bad, "[{\"Name\":\"Go" + (char)0x1E + "blin\"}]");
            Assert.False(MdbImporter.TableJsonParses(bad));

            string truncated = Path.Combine(dir, "truncated.json");
            File.WriteAllText(truncated, "[{\"Name\":\"Gob");   // interrupted write
            Assert.False(MdbImporter.TableJsonParses(truncated));

            Assert.False(MdbImporter.TableJsonParses(Path.Combine(dir, "missing.json")));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // An export may or may not carry the Lairs table, and may or may not carry
    // room-command item sources: four kinds, each named for what it has.
    [Theory]
    [InlineData(9, false, 0, "9 tables, 1,234 entries - lairs table: no, room commands: no]")]
    [InlineData(10, true, 0, "10 tables, 1,234 entries - lairs table: yes, room commands: no]")]
    [InlineData(9, false, 187, "9 tables, 1,234 entries - lairs table: no, room commands: yes (187 items)]")]
    [InlineData(10, true, 187, "10 tables, 1,234 entries - lairs table: yes, room commands: yes (187 items)]")]
    public void CompleteStatus_NamesWhatTheExportCarries(int tables, bool lairs, int roomCommandItems, string tail)
    {
        MdbImportResult r = new(true, "", "set", tables, tables, 0, 1234, lairs, roomCommandItems);

        Assert.Equal("[MDB IMPORT COMPLETE: set - " + tail,
            MudPlay.ViewModels.MainWindowViewModel.BuildMdbCompleteStatus(r));
    }

    [Fact]
    public void CompleteStatus_TooFewTables_SaysSoAndPointsAtTheLog()
    {
        MdbImportResult r = new(true, "", "set", 4, 4, 0, 50, false, 0);

        Assert.EndsWith("UNEXPECTED TABLE COUNT - see Program Log]",
            MudPlay.ViewModels.MainWindowViewModel.BuildMdbCompleteStatus(r));
    }

    // An import that went ahead despite its checks says how many warnings it raised,
    // turns red and points at the Program Log, where each is written.
    [Fact]
    public void CompleteStatus_WithWarnings_CountsThemAndPointsAtTheLog()
    {
        MdbImportResult r = new(true, "", "set", 13, 13, 0, 50, true, 0, ["a", "b"]);

        Assert.EndsWith("- 2 warnings - see Program Log]",
            MudPlay.ViewModels.MainWindowViewModel.BuildMdbCompleteStatus(r));
    }
}
