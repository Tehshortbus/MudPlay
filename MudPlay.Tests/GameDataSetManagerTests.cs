using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// GameDataSetManager copy / move / delete
// operations over the shared per-set loop library. Isolated via unique
// GUID-suffixed set names under AppPaths.GameDataRoot
// (AppPaths caches its root at static-init, so we can't sandbox it) —
// Dispose deletes them so nothing leaks into the user's real Data/ tree.
public sealed class GameDataSetManagerTests : IDisposable
{
    private readonly List<string> _createdSets = new();

    public void Dispose()
    {
        foreach (string set in _createdSets)
        {
            try
            {
                string dir = Path.Combine(AppPaths.GameDataRoot, set);
                if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            }
            catch { /* best-effort */ }
        }
        foreach (string file in _createdFiles)
        {
            try { if (File.Exists(file)) File.Delete(file); }
            catch { /* best-effort */ }
        }
        try
        {
            foreach (string dir in Directory.EnumerateDirectories(AppPaths.BbsDir, "test-bbs-*"))
                Directory.Delete(dir, recursive: true);
        }
        catch { /* best-effort */ }
    }

    // ----- fixture ---------------------------------------------------

    private string NewSetName()
    {
        string name = "test-gdset-" + Guid.NewGuid().ToString("N").Substring(0, 12);
        _createdSets.Add(name);
        return name;
    }

    // Create the set directory so it counts as "exists".
    private string CreateSet()
    {
        string name = NewSetName();
        Directory.CreateDirectory(AppPaths.GameDataSetDir(name));
        return name;
    }

    // Drop a file into the set's shared Loops/ folder.
    private static void SeedLoop(string setName, string fileName, string content = "x")
    {
        string loops = AppPaths.GameDataSetLoopsFolder(setName);
        Directory.CreateDirectory(loops);
        File.WriteAllText(Path.Combine(loops, fileName), content);
    }

    private static GameDataSetManager NewManager(
        GameDataCache cache, Action? reload = null, Action<string>? onDeleted = null,
        Action<string>? onReplaced = null) =>
        new(cache, _ => reload?.Invoke(), onDeleted ?? (_ => { }), onSetDataReplaced: onReplaced);

    // ----- Copy ------------------------------------------------------

    [Fact]
    public void CopyLoops_CopiesFilesAndLeavesSourceIntact()
    {
        GameDataCache cache = new();
        string src = CreateSet();
        string dst = CreateSet();
        SeedLoop(src, "a.loop");
        SeedLoop(src, "b.lair");

        GameDataSetManager.OpResult result = NewManager(cache).Copy(src, dst, GameDataSetManager.ItemsOf(src, GameDataSetPart.Loops));

        Assert.True(result.Ok);
        Assert.True(File.Exists(Path.Combine(AppPaths.GameDataSetLoopsFolder(dst), "a.loop")));
        Assert.True(File.Exists(Path.Combine(AppPaths.GameDataSetLoopsFolder(dst), "b.lair")));
        // Source untouched on a copy.
        Assert.True(File.Exists(Path.Combine(AppPaths.GameDataSetLoopsFolder(src), "a.loop")));
    }

    [Fact]
    public void CopyLoops_PreservesNestedSubdirectories()
    {
        GameDataCache cache = new();
        string src = CreateSet();
        string dst = CreateSet();
        string nested = Path.Combine(AppPaths.GameDataSetLoopsFolder(src), "Town", "Inner");
        Directory.CreateDirectory(nested);
        File.WriteAllText(Path.Combine(nested, "deep.loop"), "x");

        GameDataSetManager.OpResult result = NewManager(cache).Copy(src, dst, GameDataSetManager.ItemsOf(src, GameDataSetPart.Loops));

        Assert.True(result.Ok);
        Assert.True(File.Exists(Path.Combine(
            AppPaths.GameDataSetLoopsFolder(dst), "Town", "Inner", "deep.loop")));
    }

    // ----- Move ------------------------------------------------------

    [Fact]
    public void MoveLoops_MovesFilesAndRemovesSourceLibrary()
    {
        GameDataCache cache = new();
        string src = CreateSet();
        string dst = CreateSet();
        SeedLoop(src, "a.loop");

        GameDataSetManager.OpResult result = NewManager(cache).Move(src, dst, GameDataSetManager.ItemsOf(src, GameDataSetPart.Loops));

        Assert.True(result.Ok);
        Assert.True(File.Exists(Path.Combine(AppPaths.GameDataSetLoopsFolder(dst), "a.loop")));
        // Source loop library removed entirely on a move.
        Assert.False(Directory.Exists(AppPaths.GameDataSetLoopsFolder(src)));
    }

    // ----- validation guards ----------------------------------------

    [Fact]
    public void CopyLoops_SameSet_Fails()
    {
        GameDataCache cache = new();
        string s = CreateSet();
        SeedLoop(s, "a.loop");

        GameDataSetManager.OpResult result = NewManager(cache).Copy(s, s, GameDataSetManager.ItemsOf(s, GameDataSetPart.Loops));

        Assert.False(result.Ok);
    }

    [Fact]
    public void CopyLoops_EmptySource_Fails()
    {
        GameDataCache cache = new();
        string dst = CreateSet();

        GameDataSetManager.OpResult result = NewManager(cache).Copy("", dst, GameDataSetManager.ItemsOf("", GameDataSetPart.Loops));

        Assert.False(result.Ok);
    }

    [Fact]
    public void CopyLoops_MissingDestination_Fails()
    {
        GameDataCache cache = new();
        string src = CreateSet();
        SeedLoop(src, "a.loop");
        string ghost = NewSetName(); // never created on disk

        GameDataSetManager.OpResult result = NewManager(cache).Copy(src, ghost, GameDataSetManager.ItemsOf(src, GameDataSetPart.Loops));

        Assert.False(result.Ok);
    }

    [Fact]
    public void CopyLoops_SourceHasNoLoops_Fails()
    {
        GameDataCache cache = new();
        string src = CreateSet(); // exists but empty Loops/
        string dst = CreateSet();

        GameDataSetManager.OpResult result = NewManager(cache).Copy(src, dst, GameDataSetManager.ItemsOf(src, GameDataSetPart.Loops));

        Assert.False(result.Ok);
    }

    // ----- active-set reload ----------------------------------------

    [Fact]
    public void CopyLoops_IntoActiveSet_FiresReload()
    {
        GameDataCache cache = new();
        string src = CreateSet();
        string dst = CreateSet();
        SeedLoop(src, "a.loop");
        cache.SwitchSet(dst);

        int reloads = 0;
        NewManager(cache, reload: () => reloads++).Copy(src, dst, GameDataSetManager.ItemsOf(src, GameDataSetPart.Loops));

        Assert.Equal(1, reloads);
    }

    [Fact]
    public void CopyLoops_UnrelatedSets_DoesNotReload()
    {
        GameDataCache cache = new();
        string src = CreateSet();
        string dst = CreateSet();
        string other = CreateSet();
        SeedLoop(src, "a.loop");
        cache.SwitchSet(other);

        int reloads = 0;
        NewManager(cache, reload: () => reloads++).Copy(src, dst, GameDataSetManager.ItemsOf(src, GameDataSetPart.Loops));

        Assert.Equal(0, reloads);
    }

    // ----- Picking what goes across ----------------------------------

    private readonly List<string> _createdFiles = new();

    // An override side-file for a set, beside a tier: Global, or a folder under BBS/.
    private string SeedOverride(string folder, string table, string setName, string content = "{}")
    {
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, $"{table}_overrides.{setName}.json");
        File.WriteAllText(path, content);
        _createdFiles.Add(path);
        return path;
    }

    private static string GlobalFolder => Path.Combine(AppPaths.DataRoot, "Global");

    // A message file from before edits were kept one by one is one item, taken whole.
    [Fact]
    public void Copy_OnlyTheTickedParts_GoAcross_AndAnOlderMessageFileReplacesTheDestinations()
    {
        GameDataCache cache = new();
        string src = CreateSet();
        string dst = CreateSet();
        SeedLoop(src, "a.loop");
        File.WriteAllText(AppPaths.MessagesFile(src), "old messages");
        File.WriteAllText(AppPaths.FlavorPrefixesFile(src), "old prefixes");
        File.WriteAllText(AppPaths.MessagesFile(dst), "the new set's messages");

        GameDataSetManager.OpResult result = NewManager(cache)
            .Copy(src, dst, GameDataSetManager.ItemsOf(src, GameDataSetPart.Messages | GameDataSetPart.RecordOverrides));

        Assert.True(result.Ok, result.Message);
        Assert.Equal("old messages", File.ReadAllText(AppPaths.MessagesFile(dst)));
        Assert.Equal("old prefixes", File.ReadAllText(AppPaths.FlavorPrefixesFile(dst)));
        Assert.False(Directory.Exists(AppPaths.GameDataSetLoopsFolder(dst)));   // loops weren't ticked
        Assert.True(File.Exists(AppPaths.MessagesFile(src)));                   // a copy keeps the source
    }

    [Fact]
    public void Move_Messages_TakesBothFilesAndRemovesThemFromTheSource()
    {
        GameDataCache cache = new();
        string src = CreateSet();
        string dst = CreateSet();
        File.WriteAllText(AppPaths.MessagesFile(src), "m");
        File.WriteAllText(AppPaths.FlavorPrefixesFile(src), "fp");

        GameDataSetManager.OpResult result = NewManager(cache).Move(src, dst, GameDataSetManager.ItemsOf(src, GameDataSetPart.Messages));

        Assert.True(result.Ok, result.Message);
        Assert.Equal("m", File.ReadAllText(AppPaths.MessagesFile(dst)));
        Assert.Equal("fp", File.ReadAllText(AppPaths.FlavorPrefixesFile(dst)));
        Assert.False(File.Exists(AppPaths.MessagesFile(src)));
        Assert.False(File.Exists(AppPaths.FlavorPrefixesFile(src)));
    }

    // Record overrides sit beside each tier, named for the set. A set whose name
    // only begins with the source's ("x" and "x (room commands)") is another set.
    [Fact]
    public void Copy_RecordOverrides_RenamesEveryTiersFileForTheDestination()
    {
        GameDataCache cache = new();
        string src = CreateSet();
        string dst = CreateSet();
        string realmFolder = Path.Combine(AppPaths.BbsDir, "test-bbs-" + src, "realm");
        string profileFolder = Path.Combine(realmFolder, "profiles", "char");
        SeedOverride(GlobalFolder, "items", src, """{"1":{"Price":5}}""");
        SeedOverride(realmFolder, "monsters", src, """{"2":{"Align":1}}""");
        SeedOverride(profileFolder, "items", src, """{"3":{"Price":7}}""");
        string other = SeedOverride(GlobalFolder, "items", src + " (room commands)", """{"9":{"Price":1}}""");

        GameDataSetManager manager = NewManager(cache);
        Assert.Equal(3, GameDataSetManager.ItemsOf(src, GameDataSetPart.RecordOverrides).Count);
        GameDataSetManager.OpResult result = manager.Copy(src, dst, GameDataSetManager.ItemsOf(src, GameDataSetPart.RecordOverrides));

        Assert.True(result.Ok, result.Message);
        string global = Path.Combine(GlobalFolder, $"items_overrides.{dst}.json");
        string realm = Path.Combine(realmFolder, $"monsters_overrides.{dst}.json");
        string character = Path.Combine(profileFolder, $"items_overrides.{dst}.json");
        _createdFiles.AddRange(new[] { global, realm, character });
        Assert.Equal(5, Edit(global, "1", "Price"));
        Assert.Equal(1, Edit(realm, "2", "Align"));
        Assert.Equal(7, Edit(character, "3", "Price"));
        Assert.Equal(1, Edit(other, "9", "Price"));
        Assert.False(File.Exists(Path.Combine(GlobalFolder, $"items_overrides.{dst} (room commands).json")));
    }

    [Fact]
    public void Copy_NothingTicked_Fails()
    {
        GameDataCache cache = new();
        string src = CreateSet();
        string dst = CreateSet();
        SeedLoop(src, "a.loop");

        Assert.False(NewManager(cache).Copy(src, dst, GameDataSetManager.ItemsOf(src, GameDataSetPart.None)).Ok);
    }

    // The reload is told which kinds of data changed.
    [Fact]
    public void Copy_IntoActiveSet_ReloadsWhatChanged()
    {
        GameDataCache cache = new();
        string src = CreateSet();
        string dst = CreateSet();
        File.WriteAllText(AppPaths.MessagesFile(src), "m");
        cache.SwitchSet(dst);

        GameDataSetPart changed = GameDataSetPart.None;
        GameDataSetManager manager = new(cache, c => changed = c, _ => { });
        GameDataSetManager.OpResult result =
            manager.Copy(src, dst, GameDataSetManager.ItemsOf(src, GameDataSetPart.Messages | GameDataSetPart.RecordOverrides));

        Assert.True(result.Ok, result.Message);
        Assert.Equal(GameDataSetPart.Messages, changed);
    }

    // ----- Delete ----------------------------------------------------

    [Fact]
    public void DeleteSet_RemovesFolderFromDisk()
    {
        GameDataCache cache = new();
        string set = CreateSet();
        SeedLoop(set, "a.loop");

        GameDataSetManager.OpResult result = NewManager(cache).DeleteSet(set);

        Assert.True(result.Ok);
        Assert.False(Directory.Exists(AppPaths.GameDataSetDir(set)));
    }

    [Fact]
    public void DeleteSet_FiresOnSetDeletedCallback()
    {
        GameDataCache cache = new();
        string set = CreateSet();

        string? deleted = null;
        NewManager(cache, onDeleted: s => deleted = s).DeleteSet(set);

        Assert.Equal(set, deleted);
    }

    [Fact]
    public void DeleteSet_OfActiveSet_SwitchesCacheToNull()
    {
        GameDataCache cache = new();
        string set = CreateSet();
        cache.SwitchSet(set);
        Assert.Equal(set, cache.ActiveSet);

        NewManager(cache).DeleteSet(set);

        Assert.Null(cache.ActiveSet);
    }

    [Fact]
    public void DeleteSet_NonActiveSet_LeavesActiveUnchanged()
    {
        GameDataCache cache = new();
        string active = CreateSet();
        string doomed = CreateSet();
        cache.SwitchSet(active);

        NewManager(cache).DeleteSet(doomed);

        Assert.Equal(active, cache.ActiveSet);
    }

    [Fact]
    public void DeleteSet_MissingSet_FailsAndDoesNotFireCallback()
    {
        GameDataCache cache = new();
        string ghost = NewSetName(); // never created

        bool fired = false;
        GameDataSetManager.OpResult result =
            NewManager(cache, onDeleted: _ => fired = true).DeleteSet(ghost);

        Assert.False(result.Ok);
        Assert.False(fired);
    }

    // ----- Naming the sets whose data an op replaced ------------------

    [Fact]
    public void Copy_OfEdits_NamesTheDestinationAsReplaced_ActiveOrNot()
    {
        GameDataCache cache = new();
        string src = CreateSet();
        string dst = CreateSet();
        File.WriteAllText(AppPaths.MessagesFile(src), "m");
        SeedOverride(GlobalFolder, "Monsters", src);
        _createdFiles.Add(Path.Combine(GlobalFolder, $"Monsters_overrides.{dst}.json"));
        var replaced = new List<string>();

        NewManager(cache, onReplaced: replaced.Add)
            .Copy(src, dst, GameDataSetManager.ItemsOf(src, GameDataSetPart.Messages | GameDataSetPart.RecordOverrides));

        Assert.Equal(new[] { dst }, replaced);
    }

    [Fact]
    public void Move_OfEdits_NamesBothSetsAsReplaced()
    {
        GameDataCache cache = new();
        string src = CreateSet();
        string dst = CreateSet();
        File.WriteAllText(AppPaths.MessagesFile(src), "m");
        var replaced = new List<string>();

        NewManager(cache, onReplaced: replaced.Add).Move(src, dst, GameDataSetManager.ItemsOf(src, GameDataSetPart.Messages));

        Assert.Equal(new[] { dst, src }, replaced);
    }

    [Fact]
    public void CopyOrMove_OfTheLoopLibraryAlone_NamesNoSetAsReplaced()
    {
        GameDataCache cache = new();
        string src = CreateSet();
        string dst = CreateSet();
        SeedLoop(src, "a.loop");
        var replaced = new List<string>();
        GameDataSetManager manager = NewManager(cache, onReplaced: replaced.Add);

        Assert.True(manager.Copy(src, dst, GameDataSetManager.ItemsOf(src, GameDataSetPart.Loops)).Ok);
        Assert.True(manager.Move(src, dst, GameDataSetManager.ItemsOf(src, GameDataSetPart.Loops)).Ok);

        Assert.Empty(replaced);
    }

    [Fact]
    public void DeleteSet_NamesItAsReplaced_SoALaterSetOfThatNameStartsClean()
    {
        GameDataCache cache = new();
        string kept = CreateSet();
        string doomed = CreateSet();
        cache.SwitchSet(kept);
        var replaced = new List<string>();

        NewManager(cache, onReplaced: replaced.Add).DeleteSet(doomed);

        Assert.Equal(new[] { doomed }, replaced);
    }

    // A Paradigm-realm set with bola and the export's Messages table, its bola row
    // linked to no spell, as Anomaly's export has it.
    private string CreateBolaSet()
    {
        string set = CreateSet();
        string dir = AppPaths.GameDataSetDir(set);
        File.WriteAllText(Path.Combine(dir, "Info.json"), """[{"Legit":2}]""");
        File.WriteAllText(Path.Combine(dir, "Spells.json"),
            """[{"Number":5408,"Name":"bola","Abil-0":74,"AbilVal-0":0}]""");
        File.WriteAllText(Path.Combine(dir, MudPlay.Game.GameData.MdbMessageOverlay.TableName + ".json"),
            """[{"ID":893,"Name":"Your legs are entangled by a bola!","Kind":"Self","Msg":"Your legs are entangled by a bola!","EndMsg":"You free yourself from the bola.","Effects":"Held","Spell":0}]""");
        return set;
    }

    private static MessageStore LoadMessages(string set)
    {
        GameDataCache cache = new();
        cache.SwitchSet(set);
        MessageStore store = new(new LogService(), cache);
        store.Load(set);
        return store;
    }

    private static MudPlay.Models.GameData.MessageRecord Bola(MessageStore store) =>
        store.Messages.First(m => m.Links?.Any(l => l.Table == "Spells" && l.Number == 5408) == true);

    // A message edit copied to the set a newer export was imported into is there when
    // that set loads, and wins over the export's own line.
    [Fact]
    public void AMessageEdit_CopiedToANewSet_IsThereWhenTheNewSetLoads()
    {
        AppPaths.ExtractEmbeddedSeeds(AppPaths.BundledSeedsDir);
        string oldSet = CreateBolaSet();
        string newSet = CreateBolaSet();
        MessageStore before = LoadMessages(oldSet);
        MudPlay.Models.GameData.MessageRecord bola = Bola(before);
        // The message editor gives a record whose text changed a new Id.
        const string ends = "You wriggle free of the bola.";
        before.Messages[before.Messages.IndexOf(bola)] = bola with
        {
            AppliedEndsWith = ends,
            Id = MudPlay.Models.GameData.MessageRecord.ComputeId(
                bola.Name, bola.CasterMessage, bola.TargetMessage, bola.WitnessMessage, bola.AppliedMessage, ends),
        };
        before.Save();

        GameDataSetManager.OpResult result = NewManager(new GameDataCache()).Copy(oldSet, newSet, GameDataSetManager.ItemsOf(oldSet, GameDataSetPart.Messages));

        Assert.True(result.Ok, result.Message);
        Assert.Equal(ends, Bola(LoadMessages(newSet)).AppliedEndsWith);
    }

    // ----- Picking single items --------------------------------------

    private static int Edit(string path, string id, string field) =>
        JsonNode.Parse(File.ReadAllText(path))![id]![field]!.GetValue<int>();

    private static void SeedLoopAt(string setName, string relPath)
    {
        string path = Path.Combine(AppPaths.GameDataSetLoopsFolder(setName), relPath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "x");
    }

    [Fact]
    public void Move_PickedLoops_TakesOnlyThem_AndAFolderItEmptiesGoes()
    {
        string src = CreateSet();
        string dst = CreateSet();
        SeedLoopAt(src, "Town/a.loop");
        SeedLoopAt(src, "Town/b.loop");
        SeedLoopAt(src, "Fields/c.lair");
        List<GameDataSetItem> items = GameDataSetManager.ItemsOf(src, GameDataSetPart.Loops);
        Assert.Equal(new[] { "Fields", "Town", "Town" }, items.Select(i => i.Group));
        Assert.Contains(items, i => i.Label == "c (lair setup)");

        GameDataSetManager.OpResult result = NewManager(new GameDataCache())
            .Move(src, dst, items.Where(i => i.Label is "a" or "c (lair setup)").ToList());

        Assert.True(result.Ok, result.Message);
        string from = AppPaths.GameDataSetLoopsFolder(src), to = AppPaths.GameDataSetLoopsFolder(dst);
        Assert.True(File.Exists(Path.Combine(to, "Town", "a.loop")));
        Assert.True(File.Exists(Path.Combine(to, "Fields", "c.lair")));
        Assert.False(File.Exists(Path.Combine(to, "Town", "b.loop")));
        Assert.True(File.Exists(Path.Combine(from, "Town", "b.loop")));
        Assert.False(File.Exists(Path.Combine(from, "Town", "a.loop")));
        Assert.False(Directory.Exists(Path.Combine(from, "Fields")));
    }

    // One message edit picked from two goes into the destination beside the edit the
    // destination already had; the one not picked stays behind.
    [Fact]
    public void Copy_OnePickedMessageEdit_JoinsTheDestinationsOwnEdits()
    {
        AppPaths.ExtractEmbeddedSeeds(AppPaths.BundledSeedsDir);
        string oldSet = CreateBolaSet();
        string newSet = CreateBolaSet();
        const string ends = "You wriggle free of the bola.";
        MessageStore before = LoadMessages(oldSet);
        MudPlay.Models.GameData.MessageRecord bola = Bola(before);
        before.Messages[before.Messages.IndexOf(bola)] = bola with
        {
            AppliedEndsWith = ends,
            Id = MudPlay.Models.GameData.MessageRecord.ComputeId(
                bola.Name, bola.CasterMessage, bola.TargetMessage, bola.WitnessMessage, bola.AppliedMessage, ends),
        };
        MudPlay.Models.GameData.MessageRecord notPicked = before.Messages.First(m => m.Name != "bola");
        before.Messages[before.Messages.IndexOf(notPicked)] = notPicked with { Flags = MudPlay.Models.GameData.MessageFlags.Disabled };
        before.Save();
        MessageStore dest = LoadMessages(newSet);
        MudPlay.Models.GameData.MessageRecord theirs = dest.Messages.Last(m => m.Name != "bola" && m.Id != notPicked.Id);
        dest.Messages[dest.Messages.IndexOf(theirs)] = theirs with { Flags = MudPlay.Models.GameData.MessageFlags.Disabled };
        dest.Save();

        List<GameDataSetItem> items = GameDataSetManager.ItemsOf(oldSet, GameDataSetPart.Messages);
        Assert.Equal(2, items.Count);
        GameDataSetManager.OpResult result = NewManager(new GameDataCache())
            .Copy(oldSet, newSet, items.Where(i => i.Label.StartsWith("bola", StringComparison.Ordinal)).ToList());

        Assert.True(result.Ok, result.Message);
        MessageStore after = LoadMessages(newSet);
        Assert.Equal(ends, Bola(after).AppliedEndsWith);
        Assert.Equal(MudPlay.Models.GameData.MessageFlags.Disabled, after.Messages.First(m => m.Id == theirs.Id).Flags);
        Assert.NotEqual(MudPlay.Models.GameData.MessageFlags.Disabled, after.Messages.First(m => m.Id == notPicked.Id).Flags);
    }

    // One record's edit moves into the destination's file for the same tier beside
    // the destination's own; the rest of the source's file stays.
    [Fact]
    public void Move_OneRecordsEdit_LeavesTheRestOfItsFile()
    {
        string src = CreateSet();
        string dst = CreateSet();
        File.WriteAllText(Path.Combine(AppPaths.GameDataSetDir(src), "Items.json"),
            """[{"Number":1,"Name":"torch"},{"Number":2,"Name":"rope"}]""");
        string from = SeedOverride(GlobalFolder, "Items", src, """{"1":{"Price":5},"2":{"Price":6}}""");
        string to = SeedOverride(GlobalFolder, "Items", dst, """{"3":{"Price":9}}""");
        List<GameDataSetItem> items = GameDataSetManager.ItemsOf(src, GameDataSetPart.RecordOverrides);
        Assert.Equal(new[] { "#1 torch — all characters", "#2 rope — all characters" }, items.Select(i => i.Label));

        GameDataSetManager.OpResult result = NewManager(new GameDataCache()).Move(src, dst, items.Take(1).ToList());

        Assert.True(result.Ok, result.Message);
        Assert.Equal(5, Edit(to, "1", "Price"));
        Assert.Equal(9, Edit(to, "3", "Price"));
        Assert.Null(JsonNode.Parse(File.ReadAllText(from))!["1"]);
        Assert.Equal(6, Edit(from, "2", "Price"));
    }

    [Fact]
    public void Move_OneDiscoveredItem_LeavesTheOthers()
    {
        string src = CreateSet();
        string dst = CreateSet();
        File.WriteAllText(Path.Combine(AppPaths.GameDataSetDir(src), "discovered_items.json"),
            """[{"Number":900001,"Name":"torch"},{"Number":900002,"Name":"blue gem"}]""");
        List<GameDataSetItem> items = GameDataSetManager.ItemsOf(src, GameDataSetPart.Discovered);

        GameDataSetManager.OpResult result = NewManager(new GameDataCache())
            .Move(src, dst, items.Where(i => i.Label == "torch").ToList());

        Assert.True(result.Ok, result.Message);
        JsonArray moved = JsonNode.Parse(File.ReadAllText(Path.Combine(AppPaths.GameDataSetDir(dst), "discovered_items.json")))!.AsArray();
        JsonArray left = JsonNode.Parse(File.ReadAllText(Path.Combine(AppPaths.GameDataSetDir(src), "discovered_items.json")))!.AsArray();
        Assert.Equal("torch", Assert.Single(moved)!["Name"]!.GetValue<string>());
        Assert.Equal("blue gem", Assert.Single(left)!["Name"]!.GetValue<string>());
    }
}
