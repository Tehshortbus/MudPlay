using System.IO;
using System.Text.Json.Nodes;
using MudPlay.Game.Combat;
using MudPlay.Game.GameData;
using MudPlay.Game.Inventory;
using MudPlay.Game.Cash;
using MudPlay.Models.GameData;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using Xunit;

namespace MudPlay.Tests;

// Records discovered in play (DiscoveredRecordStore, DiscoveryWatcher): an item or
// monster the game data lacks is filed beside the set's imported table, read as part
// of that table, kept clear of its numbers, dropped when an import names it, carried
// between sets record by record, and a discovered monster with no alignment is only
// fought when it attacks.
public sealed class DiscoveredRecordTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mudplay-discovered-" + Guid.NewGuid().ToString("N"));

    public DiscoveredRecordTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { /* a temp folder left behind is harmless */ }
    }

    private string SetDir(string set) => Path.Combine(_root, set);

    private string SeedSet(string set, params (string Table, string Json)[] tables)
    {
        string dir = SetDir(set);
        Directory.CreateDirectory(dir);
        foreach ((string table, string json) in tables) File.WriteAllText(Path.Combine(dir, table + ".json"), json);
        return dir;
    }

    private (GameDataCache Cache, DiscoveredRecordStore Store) Open(string set)
    {
        GameDataCache cache = new(_root);
        DiscoveredRecordStore store = new(setDirFor: SetDir);
        cache.ActiveSetChanged += store.OnActiveSetChanged;
        store.Changed += cache.DiscoveredRecordsChanged;
        cache.SwitchSet(set);
        return (cache, store);
    }

    private const string Items = """[{"Number":1,"Name":"rusty dagger"},{"Number":2,"Name":"torch"}]""";

    [Fact]
    public void AddedItem_IsReadAsPartOfTheItemsTable_UnderAPlaceholderNumber()
    {
        SeedSet("s", ("Items", Items));
        (GameDataCache cache, DiscoveredRecordStore store) = Open("s");

        int? number = store.Add("Items", "glowing shard", DiscoveredRecordStore.TakenNumbers(cache, "Items"));

        Assert.Equal(DiscoveredRecordStore.FirstNumber, number);
        Assert.True(File.Exists(Path.Combine(SetDir("s"), "discovered_items.json")));
        GameRow? row = cache.FindRowByName("Items", "glowing shard");
        Assert.NotNull(row);
        Assert.True(row.Value.TryGetProperty("Number", out GameValue n) && n.TryGetInt32(out int read) && read == number);
        Assert.NotNull(cache.FindRowByName("Items", "torch"));
        Assert.Null(store.Add("Items", "Glowing Shard", new HashSet<int>()));
    }

    [Fact]
    public void PlaceholderNumbers_StayClearOfTheTableAndOfEachOther()
    {
        SeedSet("s", ("Items", $$"""[{"Number":{{DiscoveredRecordStore.FirstNumber}},"Name":"odd import"}]"""));
        (GameDataCache cache, DiscoveredRecordStore store) = Open("s");

        int? a = store.Add("Items", "first find", DiscoveredRecordStore.TakenNumbers(cache, "Items"));
        int? b = store.Add("Items", "second find", DiscoveredRecordStore.TakenNumbers(cache, "Items"));

        Assert.Equal(DiscoveredRecordStore.FirstNumber + 1, a);
        Assert.Equal(DiscoveredRecordStore.FirstNumber + 2, b);
    }

    [Fact]
    public void Update_WritesTheColumnsIntoTheDiscoveredFile()
    {
        SeedSet("s", ("Monsters", """[{"Number":1,"Name":"giant rat","Align":2}]"""));
        (GameDataCache cache, DiscoveredRecordStore store) = Open("s");
        int number = store.Add("Monsters", "cave thing", new HashSet<int> { 1 })!.Value;

        Assert.True(store.Update("Monsters", number, new Dictionary<string, JsonNode?> { ["HP"] = 40, ["Align"] = 1 }));

        GameRow row = cache.FindRowByNumber("Monsters", number)!.Value;
        Assert.True(row.TryGetProperty("HP", out GameValue hp) && hp.TryGetInt32(out int h) && h == 40);
        JsonArray onFile = JsonNode.Parse(File.ReadAllText(Path.Combine(SetDir("s"), "discovered_monsters.json")))!.AsArray();
        Assert.Equal(40, onFile[0]!["HP"]!.GetValue<int>());
    }

    [Fact]
    public void ABrokenDiscoveredFile_LeavesTheImportedTableReadable()
    {
        string dir = SeedSet("s", ("Items", Items));
        File.WriteAllText(Path.Combine(dir, "discovered_items.json"), "[{\"Number\":");
        GameDataCache cache = new(_root);
        cache.SwitchSet("s");

        Assert.NotNull(cache.FindRowByName("Items", "torch"));
    }

    [Fact]
    public void ASetWithNoImportedTable_ReadsWhatWasDiscovered()
    {
        string dir = SeedSet("played");
        File.WriteAllText(Path.Combine(dir, "discovered_monsters.json"), """[{"Number":900001,"Name":"cave thing"}]""");
        GameDataCache cache = new(_root);
        cache.SwitchSet("played");

        Assert.NotNull(cache.FindRowByName("Monsters", "cave thing"));
    }

    [Fact]
    public void LoadingASetAfterAnImportNamesARecord_DropsTheDiscoveredOne()
    {
        string dir = SeedSet("s", ("Items", Items));
        File.WriteAllText(Path.Combine(dir, "discovered_items.json"),
            """[{"Number":900001,"Name":"torch"},{"Number":2,"Name":"glowing shard"}]""");

        (GameDataCache cache, DiscoveredRecordStore store) = Open("s");

        JsonObject left = Assert.Single(store.Rows("Items"));
        Assert.Equal("glowing shard", DiscoveredRecordStore.NameOf(left));
        Assert.NotEqual(2, DiscoveredRecordStore.NumberOf(left));
        Assert.NotNull(cache.FindRowByName("Items", "glowing shard"));
    }

    [Fact]
    public void Merge_SkipsWhatTheDestinationHas_AndAddsTheRestUnderAFreeNumber()
    {
        string source = SeedSet("from");
        File.WriteAllText(Path.Combine(source, "discovered_items.json"), """
            [{"Number":900001,"Name":"torch"},
             {"Number":900002,"Name":"blue gem"},
             {"Number":900003,"Name":"glowing shard","Encum":3}]
            """);
        string dest = SeedSet("to", ("Items", Items));
        File.WriteAllText(Path.Combine(dest, "discovered_items.json"), """[{"Number":900003,"Name":"blue gem"}]""");

        (int added, int skipped) = DiscoveredRecordStore.Merge(source, dest, (_, _) => true);

        Assert.Equal((1, 2), (added, skipped));
        JsonArray rows = JsonNode.Parse(File.ReadAllText(Path.Combine(dest, "discovered_items.json")))!.AsArray();
        Assert.Equal(2, rows.Count);
        JsonNode shard = rows.Single(r => r!["Name"]!.GetValue<string>() == "glowing shard")!;
        Assert.NotEqual(900003, shard["Number"]!.GetValue<int>());
        Assert.Equal(3, shard["Encum"]!.GetValue<int>());
    }

    [Fact]
    public void ManageGameData_MoveOfDiscovered_MergesAndEmptiesTheSource()
    {
        ScratchRoot.Require();
        string src = "test-disc-" + Guid.NewGuid().ToString("N")[..10], dst = "test-disc-" + Guid.NewGuid().ToString("N")[..10];
        try
        {
            Directory.CreateDirectory(AppPaths.GameDataSetDir(src));
            Directory.CreateDirectory(AppPaths.GameDataSetDir(dst));
            File.WriteAllText(Path.Combine(AppPaths.GameDataSetDir(src), "discovered_monsters.json"),
                """[{"Number":900001,"Name":"cave thing"}]""");
            GameDataSetManager manager = new(new GameDataCache(), _ => { }, _ => { });

            GameDataSetManager.OpResult result = manager.Move(src, dst, GameDataSetManager.ItemsOf(src, GameDataSetPart.Discovered));

            Assert.True(result.Ok, result.Message);
            Assert.Contains("1 added", result.Message);
            Assert.False(File.Exists(Path.Combine(AppPaths.GameDataSetDir(src), "discovered_monsters.json")));
            Assert.True(File.Exists(Path.Combine(AppPaths.GameDataSetDir(dst), "discovered_monsters.json")));
        }
        finally
        {
            foreach (string set in new[] { src, dst })
                if (Directory.Exists(AppPaths.GameDataSetDir(set))) Directory.Delete(AppPaths.GameDataSetDir(set), recursive: true);
        }
    }

    [Fact]
    public void ADiscoveredMonsterWithNoAlignment_IsNeutral_UntilGivenOne()
    {
        SeedSet("s", ("Monsters", """[{"Number":1,"Name":"giant rat","Align":2}]"""));
        (GameDataCache cache, DiscoveredRecordStore store) = Open("s");
        MonsterOverlaySeedStore seed = new(cache);
        int number = store.Add("Monsters", "cave thing", new HashSet<int> { 1 })!.Value;
        seed.Load("s");

        Assert.Equal(MonsterRelationship.Neutral, seed.GetOverlay(number).Relationship);

        store.Update("Monsters", number, new Dictionary<string, JsonNode?> { ["Align"] = 2 });
        seed.Load("s");
        Assert.Equal(MonsterEngagement.DefaultForAlignment(2), seed.GetOverlay(number).Relationship);
    }

    // ----- Discovery from the game's own lines ---------------------------

    private sealed class Played
    {
        public required GameDataCache Cache { get; init; }
        public required DiscoveredRecordStore Store { get; init; }
        public required ServerFeed Feed { get; init; }
        public required RoomEntityClassifier Classifier { get; init; }
        public List<string> Notices { get; } = new();
        public List<int> Hostile { get; } = new();
    }

    private Played Play(string set)
    {
        (GameDataCache cache, DiscoveredRecordStore store) = Open(set);
        MessageRouter router = new();
        DefaultPatterns.Seed(router);
        ServerFeed feed = new(router);
        ItemNameStore itemNames = new(cache);
        itemNames.OnActiveSetChanged(set);
        store.Changed += table => { if (table == "Items") itemNames.OnActiveSetChanged(set); };
        GroundItemTracker ground = new(router, new CurrencyNaming(), e => itemNames.FindByName(e) is not null);
        ground.AttachLineExtractor(feed.Lines);
        PlayerDatabase players = new(TestProfiles.Service(), () => null);
        RoomEntityClassifier classifier = new(router, players, roomTracker: null, gameData: cache);
        _ = new RoomEntryWatcher(router, classifier);
        // As the client does on a monster filed (AppServices.OnDiscoveredRecordsChanged).
        store.Changed += table => { if (table == "Monsters") classifier.ReclassifyUnknown(); };
        Played played = new() { Cache = cache, Store = store, Feed = feed, Classifier = classifier };
        DiscoveryWatcher watcher = new(store, cache, itemNames.FindByName, word => word == "large",
            name => players.Find(name) is not null, () => true, () => true, played.Notices.Add,
            played.Hostile.Add, defer: action => action());
        ground.SurveyUpdated += () => watcher.NoteItems(ground.Items);
        classifier.EntitiesObserved += watcher.NoteRoom;
        router.LineDispatched += watcher.NoteLine;
        InventoryManager inventory = new();
        inventory.AttachLineExtractor(feed.Lines);
        inventory.FullInventoryParsed += () => watcher.NoteHeld(inventory.Snapshot);
        return played;
    }

    [Fact]
    public void AnUnknownItemOnTheFloor_IsFiledOnce_WithANotice()
    {
        SeedSet("s", ("Items", Items));
        Played p = Play("s");

        p.Feed.Line("You notice a rusty dagger and 5 piece of amber here.");
        p.Feed.Line("You notice 5 piece of amber here.");

        Assert.Equal(["[NEW ITEM DISCOVERED: piece of amber, edit item properties when able]"], p.Notices);
        Assert.NotNull(p.Cache.FindRowByName("Items", "piece of amber"));
    }

    [Fact]
    public void AnUnplacedNameThatAttacksUs_IsFiledAsAMonster_WithoutItsFlavorWord()
    {
        SeedSet("s", ("Monsters", """[{"Number":1,"Name":"giant rat"}]"""));
        Played p = Play("s");

        p.Feed.Line("Also here: large cave thing.");
        p.Feed.Line("The large cave thing claws you for 5 damage!");

        Assert.Equal(["[NEW MONSTER DISCOVERED: cave thing, edit monster properties when able]"], p.Notices);
        Assert.NotNull(p.Cache.FindRowByName("Monsters", "cave thing"));
    }

    [Fact]
    public void AMonsterThatWalksIn_UnknownToTheData_IsFiled_AndThenReadByItsRecord()
    {
        // Taken for a monster as it walked in, with no record behind it, it read as an
        // Enemy and was attacked first (report stock-20261220-164840).
        SeedSet("s", ("Monsters", """[{"Number":1,"Name":"giant rat"}]"""));
        Played p = Play("s");

        p.Feed.Line("A burly guardsman walks into the room from the east.");

        Assert.Equal(["[NEW MONSTER DISCOVERED: burly guardsman, edit monster properties when able]"], p.Notices);
        int filed = DiscoveredRecordStore.NumberOf(p.Store.Find("Monsters", "burly guardsman")!)!.Value;
        RoomEntity here = Assert.Single(p.Classifier.Current!.Value.Entities);
        Assert.Equal(filed, here.MonsterNumber);
        Assert.Empty(p.Hostile);
    }

    [Fact]
    public void ALowerCaseNameTheRoomLists_IsFiledOnSight_Once()
    {
        SeedSet("s", ("Monsters", """[{"Number":1,"Name":"giant rat"}]"""));
        Played p = Play("s");

        p.Feed.Line("Also here: large cave thing, giant rat.");
        p.Feed.Line("Also here: cave thing.");

        Assert.Equal(["[NEW MONSTER DISCOVERED: cave thing, edit monster properties when able]"], p.Notices);
        Assert.NotNull(p.Cache.FindRowByName("Monsters", "cave thing"));
        Assert.Empty(p.Hostile);
    }

    [Fact]
    public void ADiscoveredMonsterThatAttacksFirst_IsMarkedHostile_ButNotOneAnsweringOurAttack()
    {
        SeedSet("s", ("Monsters", """[{"Number":1,"Name":"giant rat"}]"""));
        Played p = Play("s");

        p.Feed.Line("Also here: cave thing, dust imp.");
        int thing = (int)p.Store.Find("Monsters", "cave thing")!["Number"]!;

        p.Feed.Line("You whap dust imp for 8 damage!");
        p.Feed.Line("The dust imp claws you for 3 damage!");
        p.Feed.Line("The cave thing claws you for 5 damage!");

        Assert.Equal([thing], p.Hostile);
    }

    [Fact]
    public void ADiscoveredMonsterIsNeutralUntilItsFirstAttack_WhichOnlyReplacesThatDefault()
    {
        string set = "hostile-" + Path.GetRandomFileName();
        SeedSet(set, ("Monsters", """[{"Number":1,"Name":"giant rat","Align":2}]"""));
        (GameDataCache cache, DiscoveredRecordStore store) = Open(set);
        ProfileService profile = TestProfiles.Service();
        profile.LoadDefaultProfile();
        SettingsResolver resolver = new(new SettingsService(), new BbsProfileStore(), profile, () => cache.ActiveSet);
        MonsterOverlaySeedStore seed = new(cache);
        int attacker = store.Add("Monsters", "cave thing", new HashSet<int> { 1 })!.Value;
        int described = store.Add("Monsters", "dust imp", new HashSet<int> { 1 })!.Value;
        store.Update("Monsters", described, new Dictionary<string, JsonNode?> { ["Align"] = 2 });
        seed.Load(set);

        Assert.True(seed.HoldsDiscoveredNeutral(resolver, attacker));
        Assert.False(seed.HoldsDiscoveredNeutral(resolver, described));
        Assert.False(seed.HoldsDiscoveredNeutral(resolver, 1));

        // Made an Enemy once, as the client does (AppServices.MarkDiscoveredMonsterHostile):
        // a relationship at any tier ends the default, so it isn't changed again.
        MonsterOverlay installed = seed.GetOverlay(attacker);
        GameDataOverrideApplier.ApplyFieldsAt(resolver, "Monsters", attacker.ToString(), SettingsTier.Global,
            installed with { Relationship = MonsterRelationship.Enemy }, installed, [nameof(MonsterOverlay.Relationship)]);
        try
        {
            Assert.Equal(MonsterRelationship.Enemy, seed.Resolve(resolver, attacker).Relationship);
            Assert.False(seed.HoldsDiscoveredNeutral(resolver, attacker));
        }
        finally
        {
            GameDataOverrideApplier.ApplyFieldsAt(resolver, "Monsters", attacker.ToString(), SettingsTier.Global,
                installed, installed, [nameof(MonsterOverlay.Relationship)]);
        }
    }

    [Fact]
    public void ACapitalisedNameThatOnlyStands_IsNotFiled()
    {
        SeedSet("s", ("Monsters", """[{"Number":1,"Name":"giant rat"}]"""));
        Played p = Play("s");

        p.Feed.Line("Also here: Wanderer.");
        p.Feed.Line("Wanderer waves.");

        Assert.Empty(p.Notices);
        Assert.Empty(p.Store.Rows("Monsters"));
    }

    [Fact]
    public void WhatTheInventoryShows_IsFiledWithTheItem_TheSlotWornOnAndAKeyAsAKey()
    {
        SeedSet("s", ("Items", Items));
        (GameDataCache cache, DiscoveredRecordStore store) = Open("s");
        // Found on the floor first, so it is filed with a name alone.
        store.Add("Items", "padded helm", DiscoveredRecordStore.TakenNumbers(cache, "Items"));
        Played p = Play("s");

        p.Feed.Line("You are carrying padded helm (Head), cudgel (Weapon Hand), torch");
        p.Feed.Line("You have the following keys: bone key.");
        p.Feed.Line("Wealth: 4 copper farthings");
        p.Feed.Line("Encumbrance: 1251/7068 - Light [17%]");
        p.Feed.Prompt();

        JsonObject helm = p.Store.Find("Items", "padded helm")!;
        Assert.Equal(2, (int?)helm["Worn"]);
        Assert.Equal(0, (int?)helm["ItemType"]);
        Assert.Equal(1, (int?)p.Store.Find("Items", "cudgel")!["ItemType"]);
        Assert.Equal(InventoryManager.KeyItemType, (int?)p.Store.Find("Items", "bone key")!["ItemType"]);
        Assert.Contains("[NEW ITEM DISCOVERED: bone key (key), edit item properties when able]", p.Notices);
        Assert.Contains("[NEW ITEM DISCOVERED: cudgel (weapon), edit item properties when able]", p.Notices);
        Assert.DoesNotContain(p.Notices, n => n.Contains("padded helm"));
    }

    // A character carrying nothing is told `You are carrying Nothing!`: no item, so
    // nothing is discovered.
    [Fact]
    public void AnEmptyPack_DiscoversNothing()
    {
        SeedSet("s", ("Items", Items));
        Played p = Play("s");

        p.Feed.Line("You are carrying Nothing!");
        p.Feed.Line("You have no keys.");
        p.Feed.Line("Wealth: 0 copper farthings");
        p.Feed.Line("Encumbrance: 0/3840 - None [0%]");
        p.Feed.Prompt();

        Assert.Empty(p.Store.Rows("Items"));
        Assert.Empty(p.Notices);
    }
}
