using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MudPlay.Models.Profile;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// The nav-seed ledger: additive (new bundled loops/favourites land), respects
// deletions (anything already offered is never re-added), and migrates a pre-ledger
// set (old binary marker) by marking everything currently bundled as already-applied
// so no shipped item — including ones the user deleted — is resurrected. Driven
// through the path-injected NavSeedBootstrapper.Apply so nothing touches
// the real data root.
public sealed class NavSeedBootstrapperTests : IDisposable
{
    private readonly string _root;

    public NavSeedBootstrapperTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "mudplay-navseed-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* temp cleanup */ }
    }

    private string Bundle       => Path.Combine(_root, "bundle");
    private string LoopsDest    => Path.Combine(_root, "dest", "Loops");
    private string FavDest      => Path.Combine(_root, "dest", "Favorites.json");
    private string LedgerPath   => Path.Combine(_root, "ledger.json");
    private string LegacyMarker => Path.Combine(_root, ".nav-seeded");

    private void BundleLoop(string relPath)
    {
        string p = Path.Combine(Bundle, "Loops", relPath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, "loop-body");
    }

    private void BundleFavorite(string label, string folder)
    {
        string json =
            "{\"Favorites\":[{\"Map\":\"1\",\"Room\":\"100\",\"Label\":\"" + label +
            "\",\"Folder\":\"" + folder + "\"}],\"FavoriteFolders\":[\"" + folder + "\"]}";
        Directory.CreateDirectory(Bundle);
        File.WriteAllText(Path.Combine(Bundle, "Favorites.json"), json);
    }

    private void Apply() =>
        NavSeedBootstrapper.Apply("stock", Bundle, LoopsDest, FavDest, LedgerPath, LegacyMarker, "testset");

    private void BundleRevision(string relPath, int revision, string body)
    {
        File.WriteAllText(Path.Combine(Bundle, "Loops", relPath.Replace('/', Path.DirectorySeparatorChar)), body);
        File.WriteAllText(Path.Combine(Bundle, "LoopRevisions.json"), "{\"" + relPath + "\":" + revision + "}");
    }

    // A corrected packaged loop replaces the set's copy once; the old copy is kept
    // beside it, and a later edit by the user isn't overwritten again.
    [Fact]
    public void RevisedLoop_ReplacesTheSetsCopy_OncePerRevision()
    {
        BundleLoop("Zone/A.loop");
        BundleLoop("Zone/B.loop");
        Apply();
        string a = Path.Combine(LoopsDest, "Zone", "A.loop");
        File.WriteAllText(a, "my-edit");

        BundleRevision("Zone/A.loop", 1, "corrected");
        Apply();

        Assert.Equal("corrected", File.ReadAllText(a));
        Assert.Equal("my-edit", File.ReadAllText(a + ".bak"));
        Assert.Equal("loop-body", File.ReadAllText(Path.Combine(LoopsDest, "Zone", "B.loop")));

        File.WriteAllText(a, "edited-again");
        Apply();
        Assert.Equal("edited-again", File.ReadAllText(a));
    }

    [Fact]
    public void RevisedLoop_TheUserDeleted_StaysDeleted()
    {
        BundleLoop("Zone/A.loop");
        Apply();
        string a = Path.Combine(LoopsDest, "Zone", "A.loop");
        File.Delete(a);

        BundleRevision("Zone/A.loop", 1, "corrected");
        Apply();

        Assert.False(File.Exists(a));
    }

    [Fact]
    public void FreshSet_GetsTheCorrectedLoop_WithNoBackup()
    {
        BundleLoop("Zone/A.loop");
        BundleRevision("Zone/A.loop", 1, "corrected");

        Apply();

        string a = Path.Combine(LoopsDest, "Zone", "A.loop");
        Assert.Equal("corrected", File.ReadAllText(a));
        Assert.False(File.Exists(a + ".bak"));
    }

    [Fact]
    public void FreshApply_CopiesLoopsAndFavourites_AndRecordsLedger()
    {
        BundleLoop("Zone/A.loop");
        BundleLoop("Zone/B.loop");
        BundleFavorite("Home", "Town");

        Apply();

        Assert.True(File.Exists(Path.Combine(LoopsDest, "Zone", "A.loop")));
        Assert.True(File.Exists(Path.Combine(LoopsDest, "Zone", "B.loop")));
        Assert.True(File.Exists(FavDest));
        Assert.Contains("Home", File.ReadAllText(FavDest));
        Assert.True(File.Exists(LedgerPath), "ledger should be written");
        Assert.Contains("Zone/A.loop", File.ReadAllText(LedgerPath));  // '/'-normalised identity
    }

    [Fact]
    public void ReApply_AfterDeletingASeededLoop_DoesNotResurrectIt()
    {
        BundleLoop("Zone/A.loop");
        BundleLoop("Zone/B.loop");
        Apply();                                              // both land, ledger records both

        File.Delete(Path.Combine(LoopsDest, "Zone", "A.loop"));   // user deletes A
        Apply();                                              // re-run (e.g. next activate)

        Assert.False(File.Exists(Path.Combine(LoopsDest, "Zone", "A.loop")));  // stays deleted
        Assert.True(File.Exists(Path.Combine(LoopsDest, "Zone", "B.loop")));
    }

    [Fact]
    public void ReApply_WithANewBundledLoop_AddsOnlyTheNewOne()
    {
        BundleLoop("Zone/A.loop");
        Apply();
        File.Delete(Path.Combine(LoopsDest, "Zone", "A.loop"));   // delete the original

        BundleLoop("Zone/C.loop");                               // a later build ships a new loop
        Apply();

        Assert.True(File.Exists(Path.Combine(LoopsDest, "Zone", "C.loop")), "new loop should be added");
        Assert.False(File.Exists(Path.Combine(LoopsDest, "Zone", "A.loop")), "deleted loop stays gone");
    }

    [Fact]
    public void Migration_FromLegacyMarker_MarksAllApplied_AndCopiesNothing()
    {
        BundleLoop("Zone/A.loop");
        BundleFavorite("Home", "Town");
        File.WriteAllText(LegacyMarker, "realm=stock\n");         // pre-ledger set

        Apply();

        Assert.False(File.Exists(Path.Combine(LoopsDest, "Zone", "A.loop")), "nothing re-added on migration");
        Assert.False(File.Exists(LegacyMarker), "legacy marker retired");
        Assert.True(File.Exists(LedgerPath), "ledger seeded");
        Assert.Contains("Zone/A.loop", File.ReadAllText(LedgerPath));

        // And a subsequent apply still adds nothing (everything already offered).
        Apply();
        Assert.False(File.Exists(Path.Combine(LoopsDest, "Zone", "A.loop")));
    }

    // ----- Corrected starter GOTOs ---------------------------------------

    private void BundleFavorites(params (int Map, int Room, string Label, string Folder)[] rooms)
    {
        Directory.CreateDirectory(Bundle);
        JsonStore.Save(Path.Combine(Bundle, "Favorites.json"), new
        {
            Favorites = rooms.Select(r => new FavoriteRoom(r.Map, r.Room, r.Label, r.Folder)).ToList(),
        });
    }

    private void BundleCorrections(params (string Label, int FromMap, int FromRoom, int ToMap, int ToRoom)[] fixes) =>
        File.WriteAllText(Path.Combine(Bundle, FavoriteCorrection.FileName), JsonSerializer.Serialize(
            fixes.Select(f => new FavoriteCorrection(f.Label, f.FromMap, f.FromRoom, f.ToMap, f.ToRoom))));

    private List<FavoriteRoom> SetFavourites() => JsonStore.Load<FavoritesFile>(FavDest)!.Favorites!;

    private void WriteSetFavourites(List<FavoriteRoom> favs) =>
        JsonStore.Save(FavDest, new FavoritesFile { Favorites = favs });

    // Narrow Ledge shipped at 15/640 ("Darkened Tunnels"); it is 16/640. The set's
    // copy moves, keeping its folder, a room the user saved under a label of their
    // own stays, and the fixed bundle entry isn't offered again beside it.
    [Fact]
    public void CorrectedStarter_MovesTheSetsCopy_Once_AndLeavesTheUsersOwn()
    {
        BundleFavorites((15, 640, "Narrow Ledge", "Barren Hills"), (1, 100, "Home", "Town"));
        Apply();
        List<FavoriteRoom> set = SetFavourites();
        set.Add(new FavoriteRoom(6, 1791, "my devil fiends"));
        WriteSetFavourites(set);

        BundleFavorites((16, 640, "Narrow Ledge", "Barren Hills"), (1, 100, "Home", "Town"),
                        (15, 1791, "Diamond Mine (Devil Fiend area)", "Dwarven Mines"));
        BundleCorrections(("Narrow Ledge", 15, 640, 16, 640),
                          ("Diamond Mine (Devil Fiend area)", 6, 1791, 15, 1791));
        Apply();

        set = SetFavourites();
        FavoriteRoom ledge = Assert.Single(set, f => f.Label == "Narrow Ledge");
        Assert.Equal((16, 640, "Barren Hills"), (ledge.Map, ledge.Room, ledge.Folder));
        Assert.Contains(set, f => f is { Map: 6, Room: 1791, Label: "my devil fiends" });
        Assert.Contains(set, f => f is { Map: 15, Room: 1791 });   // a new starter, added
        Assert.Equal(4, set.Count);
        Assert.DoesNotContain("15/640|Narrow Ledge|Barren Hills", File.ReadAllText(LedgerPath));
        Assert.Contains("16/640|Narrow Ledge|Barren Hills", File.ReadAllText(LedgerPath));

        // Once: a 15/640 "Narrow Ledge" the user puts back by hand is theirs.
        set.Add(new FavoriteRoom(15, 640, "Narrow Ledge"));
        WriteSetFavourites(set);
        Apply();
        Assert.Contains(SetFavourites(), f => f is { Map: 15, Room: 640 });
        Assert.Equal(5, SetFavourites().Count);
    }

    // A stale starter the user deleted stays deleted: the corrected one is not
    // offered as new.
    [Fact]
    public void CorrectedStarter_TheUserDeleted_IsNotAddedBack()
    {
        BundleFavorites((15, 640, "Narrow Ledge", "Barren Hills"), (1, 100, "Home", "Town"));
        Apply();
        WriteSetFavourites(SetFavourites().Where(f => f.Room != 640).ToList());

        BundleFavorites((16, 640, "Narrow Ledge", "Barren Hills"), (1, 100, "Home", "Town"));
        BundleCorrections(("Narrow Ledge", 15, 640, 16, 640));
        Apply();

        Assert.DoesNotContain(SetFavourites(), f => f.Room == 640);
    }

    // A set that already has a favourite at the right room keeps that one and loses
    // the stale one, rather than holding two.
    [Fact]
    public void CorrectedStarter_WhenTheSetAlreadyHasTheRightRoom_DropsTheStaleOne()
    {
        BundleFavorites((15, 640, "Narrow Ledge", "Barren Hills"));
        Apply();
        List<FavoriteRoom> set = SetFavourites();
        set.Add(new FavoriteRoom(16, 640, "the real ledge"));
        WriteSetFavourites(set);

        BundleFavorites((16, 640, "Narrow Ledge", "Barren Hills"));
        BundleCorrections(("Narrow Ledge", 15, 640, 16, 640));
        Apply();

        FavoriteRoom only = Assert.Single(SetFavourites());
        Assert.Equal((16, 640, "the real ledge"), (only.Map, only.Room, only.Label));
    }

    // A starter that shipped with no label and is no longer shipped stays in the
    // set's list (it can't be taken out), renamed where it stands so the user sees
    // it; a GOTO the user named at the same room is theirs and left alone.
    [Fact]
    public void UnlabelledStarter_NoLongerShipped_IsRenamedWhereItStands()
    {
        Directory.CreateDirectory(Bundle);
        JsonStore.Save(Path.Combine(Bundle, "Favorites.json"), new
        {
            Favorites = new List<FavoriteRoom> { new(1, 297, null), new(1, 100, "Home", "Town") },
        });
        Apply();
        List<FavoriteRoom> set = SetFavourites();
        set.Add(new FavoriteRoom(1, 2327, "my spot"));
        WriteSetFavourites(set);

        BundleFavorites((1, 100, "Home", "Town"));
        File.WriteAllText(Path.Combine(Bundle, FavoriteCorrection.FileName), JsonSerializer.Serialize(new[]
        {
            new FavoriteCorrection(null, 1, 297, 1, 297, "Unlabeled"),
            new FavoriteCorrection(null, 1, 2327, 1, 2327, "Unlabeled"),
        }));
        Apply();

        Assert.Equal(new (string, string?)[] { ("1/297", "Unlabeled"), ("1/100", "Home"), ("1/2327", "my spot") },
            SetFavourites().Select(f => ($"{f.Map}/{f.Room}", f.Label)));
    }

    // A pre-ledger set adds nothing on migration, but its stale starter is still
    // corrected in the same pass.
    [Fact]
    public void Migration_FromLegacyMarker_StillCorrectsAStaleStarter()
    {
        BundleFavorites((16, 640, "Narrow Ledge", "Barren Hills"), (1, 100, "Home", "Town"));
        BundleCorrections(("Narrow Ledge", 15, 640, 16, 640));
        WriteSetFavourites([new FavoriteRoom(15, 640, "Narrow Ledge", "Barren Hills")]);
        File.WriteAllText(LegacyMarker, "realm=stock\n");

        Apply();

        FavoriteRoom only = Assert.Single(SetFavourites());     // nothing added
        Assert.Equal((16, 640), (only.Map, only.Room));
        Assert.False(File.Exists(LegacyMarker));
    }

    // ----- Restore defaults (asked for by hand) -------------------------

    private string BundleLoops => Path.Combine(Bundle, "Loops");

    // The pass that runs by itself never brings a deleted loop back; the button does,
    // and the pass after it still doesn't undo or double anything.
    [Fact]
    public void RestoreLoops_PutsBackWhatWasDeleted_AndLeavesTheRestAsItIs()
    {
        BundleLoop("Zone/A.loop");
        BundleLoop("Zone/B.loop");
        Apply();
        File.Delete(Path.Combine(LoopsDest, "Zone", "A.loop"));               // deleted
        File.WriteAllText(Path.Combine(LoopsDest, "Zone", "B.loop"), "edited by the user");
        File.WriteAllText(Path.Combine(LoopsDest, "Mine.loop"), "the user's own");

        Assert.Equal(new[] { Path.Combine("Zone", "A.loop") }, NavSeedBootstrapper.MissingLoops(BundleLoops, LoopsDest));
        Assert.Equal(1, NavSeedBootstrapper.RestoreLoops(BundleLoops, LoopsDest));

        Assert.Equal("loop-body", File.ReadAllText(Path.Combine(LoopsDest, "Zone", "A.loop")));
        Assert.Equal("edited by the user", File.ReadAllText(Path.Combine(LoopsDest, "Zone", "B.loop")));
        Assert.Equal("the user's own", File.ReadAllText(Path.Combine(LoopsDest, "Mine.loop")));
        Assert.Equal(0, NavSeedBootstrapper.RestoreLoops(BundleLoops, LoopsDest));   // nothing left

        Apply();                                                              // the next activate
        Assert.Empty(Directory.GetFiles(LoopsDest, "*.bak", SearchOption.AllDirectories));
        Assert.Equal(3, Directory.GetFiles(LoopsDest, "*.loop", SearchOption.AllDirectories).Length);
    }

    // A packaged loop the user moved to a folder of their own is still theirs: the
    // bundle's copy is not put beside it, which would list the loop twice.
    [Fact]
    public void RestoreLoops_LeavesALoopTheUserMovedToAnotherFolder()
    {
        BundleLoop("Zone/A.loop");
        Apply();
        Directory.CreateDirectory(Path.Combine(LoopsDest, "Favourites"));
        File.Move(Path.Combine(LoopsDest, "Zone", "A.loop"), Path.Combine(LoopsDest, "Favourites", "A.loop"));

        Assert.Empty(NavSeedBootstrapper.MissingLoops(BundleLoops, LoopsDest));
        Assert.Equal(0, NavSeedBootstrapper.RestoreLoops(BundleLoops, LoopsDest));
        Assert.False(File.Exists(Path.Combine(LoopsDest, "Zone", "A.loop")));
    }

    // A set that was never seeded (no Loops folder at all) gets the whole bundle.
    [Fact]
    public void RestoreLoops_OnASetWithNoLoopsFolder_CopiesEveryPackagedLoop()
    {
        BundleLoop("Zone/A.loop");
        BundleLoop("B.loop");

        Assert.Equal(2, NavSeedBootstrapper.RestoreLoops(BundleLoops, LoopsDest));
        Assert.True(File.Exists(Path.Combine(LoopsDest, "Zone", "A.loop")));
        Assert.True(File.Exists(Path.Combine(LoopsDest, "B.loop")));
    }
}
