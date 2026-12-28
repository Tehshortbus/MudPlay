using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MudPlay.Game;
using MudPlay.Game.GameData;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.ViewModels.CharacterWorkshop;
using Xunit;

namespace MudPlay.Tests;

// The Manage bosses window's Find bosses to add (the game data's boss monsters the
// list doesn't track, and how a picked one lands as a row), its Anomaly column
// (which bosses Anomaly's game data shows), and the Debuff Watchdog's bosses (the set's
// and the list's).
public sealed class BossFinderTests : IDisposable
{
    private readonly string _set = "boss-finder-test-" + Path.GetRandomFileName();
    private readonly string _seedPath = Path.Combine(Path.GetTempPath(), "bfs-" + Path.GetRandomFileName() + ".json");

    public void Dispose()
    {
        try { string d = AppPaths.GameDataSetDir(_set); if (Directory.Exists(d)) Directory.Delete(d, true); } catch { }
        try { if (File.Exists(_seedPath)) File.Delete(_seedPath); } catch { }
    }

    private sealed record Mob(int Number, string Name, int GameLimit = 1, int Regen = 3, int Exp = 50000,
        int Multi = 1, int InGame = 1, string SummonedBy = "");

    private void SeedGameData(string board, params Mob[] mobs)
    {
        string dir = AppPaths.GameDataSetDir(_set);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "Monsters.json"), JsonSerializer.Serialize(mobs.Select(m => new Dictionary<string, object>
        {
            ["Number"] = m.Number, ["Name"] = m.Name, ["GameLimit"] = m.GameLimit, ["RegenTime"] = m.Regen,
            ["EXP"] = m.Exp, ["ExpMulti"] = m.Multi, ["In Game"] = m.InGame, ["Summoned By"] = m.SummonedBy,
        })));
        File.WriteAllText(Path.Combine(dir, "Info.json"), $$"""[ { "Custom": "{{board}}", "Legit": 2 } ]""");
    }

    private void SeedBosses(params BossDef[] defs) => JsonStore.Save(_seedPath, defs.ToList());

    // The stores as the client wires them: the boss list told which board the set is.
    private (BossStore Bosses, GameDataCache Cache) NewStores()
    {
        GameDataCache cache = new();
        cache.SwitchSet(_set);
        BossStore bosses = new(seedPath: _seedPath);
        bosses.OnRealmChanged(AppPaths.GameDataSetDir(_set));
        bosses.NoteGameDataChanged(GameDataRealm.BoardName(_set));
        return (bosses, cache);
    }

    private static BossDef Boss(string name, int? number, bool para = true, bool? anomaly = null) => new()
    {
        Name = name, MonsterNumber = number, InParadigm = para, InAnomaly = anomaly,
    };

    [Fact]
    public void FindUntracked_OffersOnlyInPlayBossesTheListDoesNotCover()
    {
        SeedGameData("Paradigm",
            new Mob(10, "ogre king"),                     // tracked by its number
            new Mob(11, "Nahr", SummonedBy: "Room 17/3087"),
            new Mob(12, "Nahr", SummonedBy: "Room 12/2378"),   // a second Nahr, its own boss
            new Mob(20, "cave bear"),                     // tracked by name, no number
            new Mob(21, "cave bear"),
            new Mob(30, "barmaid", GameLimit: 5),         // not a boss
            new Mob(31, "test dragon", InGame: 0),        // out of play
            new Mob(40, "Gulgulthra", Exp: 25000, Multi: 10, Regen: 12,
                SummonedBy: "Group: 6/1, Room 6/3108, [7-1-2][1]Group(lair): 6/3110"),
            new Mob(41, "roamer", SummonedBy: "Group: 9/1,Group: 9/2"),
            new Mob(42, "dark dryad", SummonedBy: "Spell #5238"));
        SeedBosses(Boss("ogre king", 10), Boss("nahr (throne)", 11), Boss("cave bear", null));
        (BossStore bosses, GameDataCache cache) = NewStores();

        IReadOnlyList<BossCandidate> found = BossCatalog.FindUntracked(cache, bosses.Resolve());

        Assert.Equal(new[] { 12, 40, 41, 42 }, found.Select(c => c.Number));
        BossCandidate gul = found.Single(c => c.Number == 40);
        Assert.Equal(250000, gul.Exp);
        Assert.Equal(12, gul.RegenHours);
        Assert.Equal(new[] { "6/3108", "6/3110" }, gul.Rooms);   // placed and lair rooms, not the roam room
        Assert.Equal(new[] { "9/1", "9/2" }, found.Single(c => c.Number == 41).Rooms);
        Assert.Empty(found.Single(c => c.Number == 42).Rooms);
    }

    [Fact]
    public void FindUntracked_LeavesOutMonstersWhoseOneRoomIsAShop()
    {
        SeedGameData("Paradigm",
            new Mob(60, "Mayor Godfrey", SummonedBy: "Room 1/10"),     // the shop room's NPC
            new Mob(61, "Sheriff Lionheart", SummonedBy: "Group: 1/10"), // assigned to the shop room
            new Mob(62, "Hidden Aiken"),                               // NPC of a shop room, no token
            new Mob(63, "ogre king", SummonedBy: "Room 1/11"),          // NPC of a room with no shop
            new Mob(64, "Madame Madison", SummonedBy: "Group: 1/10,Group: 1/11"));   // a shop among several rooms
        File.WriteAllText(Path.Combine(AppPaths.GameDataSetDir(_set), "Rooms.json"), JsonSerializer.Serialize(new[]
        {
            new Dictionary<string, object> { ["Map Number"] = 1, ["Room Number"] = 10, ["Shop"] = 115, ["NPC"] = 60 },
            new Dictionary<string, object> { ["Map Number"] = 1, ["Room Number"] = 12, ["Shop"] = 7, ["NPC"] = 62 },
            new Dictionary<string, object> { ["Map Number"] = 1, ["Room Number"] = 11, ["Shop"] = 0, ["NPC"] = 63 },
        }));
        SeedBosses();
        (BossStore bosses, GameDataCache cache) = NewStores();

        Assert.Equal(new[] { 63, 64 }, BossCatalog.FindUntracked(cache, bosses.Resolve()).Select(c => c.Number));
        // Not a boss anywhere: a list entry for one has no game-data timer.
        Assert.Null(BossCatalog.ResolveRegenHours(cache, "Mayor Godfrey"));
        Assert.Null(BossCatalog.ResolveRegenHours(cache, Boss("hidden aiken", 62)));
        Assert.Equal(3, BossCatalog.ResolveRegenHours(cache, "Madame Madison"));
    }

    [Fact]
    public void AddFound_ANameTheListHolds_GetsItsRoomAndKeepsTheGameName()
    {
        SeedGameData("Paradigm",
            new Mob(11, "Nahr", Regen: 10, SummonedBy: "Room 17/3087"),
            new Mob(12, "Nahr", Regen: 4, SummonedBy: "Room 12/2378"));
        SeedBosses(Boss("nahr", 11));
        (BossStore bosses, GameDataCache cache) = NewStores();
        var vm = new ManageBossesDialogViewModel(bosses, cache);

        vm.AddFound(BossCatalog.FindUntracked(cache, bosses.Resolve()));
        vm.SaveCommand.Execute(null);

        BossDef added = bosses.Resolve().Single(b => b.MonsterNumber == 12);
        Assert.Equal("nahr (12/2378)", added.Name);
        Assert.Equal("Nahr", added.GameName);
        Assert.Equal(new[] { "12/2378" }, added.Rooms);
        Assert.True(added.InParadigm);
        Assert.Equal(4, BossCatalog.EffectiveRegenHours(cache, added));
        Assert.Equal(2, bosses.ResolveForRealm(RealmType.ParaMud).Count);
    }

    [Fact]
    public void AddFound_ABossListedForAnotherRealm_IsThatEntryTickedHere()
    {
        SeedGameData("Paradigm", new Mob(50, "chimera", SummonedBy: "Room 3/583"));
        SeedBosses(new BossDef { Name = "chimera", MonsterNumber = 50, InStock = true, Notes = "kept" });
        (BossStore bosses, GameDataCache cache) = NewStores();
        var vm = new ManageBossesDialogViewModel(bosses, cache);
        Assert.Empty(vm.Rows);

        vm.AddFound(BossCatalog.FindUntracked(cache, vm.Rows.Cast<ManageBossRowViewModel>().Select(r => r.ToDef())));
        vm.SaveCommand.Execute(null);

        BossDef chimera = Assert.Single(bosses.Resolve());
        Assert.True(chimera.InStock);
        Assert.True(chimera.InParadigm);
        Assert.Equal("kept", chimera.Notes);
    }

    [Fact]
    public void Anomaly_ShowsParadigmBossesUnlessUntickedForIt()
    {
        SeedGameData("Anomaly", new Mob(1, "ogre king"));
        SeedBosses(
            Boss("both", 1),
            Boss("paradigm only", 2, anomaly: false),
            Boss("anomaly only", 3, para: false, anomaly: true),
            Boss("stock only", 4, para: false));
        (BossStore bosses, _) = NewStores();

        Assert.True(bosses.OnAnomaly);
        Assert.Equal(new[] { "anomaly only", "both" },
            bosses.ResolveForRealm(RealmType.ParaMud).Select(b => b.Name).Order());

        bosses.NoteGameDataChanged("Paradigm");
        Assert.Equal(new[] { "both", "paradigm only" },
            bosses.ResolveForRealm(RealmType.ParaMud).Select(b => b.Name).Order());
    }

    [Fact]
    public void ManageDialog_OnAnomaly_TheAnomalyColumnGatesTheListAndNewBossesAreAnomalys()
    {
        SeedGameData("Anomaly", new Mob(1, "ogre king"), new Mob(7, "Ymrath the Unbroken", Exp: 12000000,
            SummonedBy: "[1-81-81][1]Group(lair): 104/821"));
        SeedBosses(Boss("ogre king", 1));
        (BossStore bosses, GameDataCache cache) = NewStores();
        var vm = new ManageBossesDialogViewModel(bosses, cache);

        ManageBossRowViewModel ogre = Assert.Single(vm.Rows.Cast<ManageBossRowViewModel>());
        Assert.True(ogre.InAnomaly);   // unstated, so it follows ParaMUD
        ogre.InAnomaly = false;
        vm.AddFound(BossCatalog.FindUntracked(cache, vm.Rows.Cast<ManageBossRowViewModel>().Select(r => r.ToDef())));
        vm.SaveCommand.Execute(null);

        Assert.Equal(new[] { "ymrath the unbroken" }, bosses.ResolveForRealm(RealmType.ParaMud).Select(b => b.Name));
        BossDef ymrath = bosses.Resolve().Single(b => b.MonsterNumber == 7);
        Assert.False(ymrath.InParadigm);
        Assert.Equal(new[] { "104/821" }, ymrath.Rooms);
        bosses.NoteGameDataChanged("Paradigm");
        Assert.Equal(new[] { "ogre king" }, bosses.ResolveForRealm(RealmType.ParaMud).Select(b => b.Name));
    }

    [Fact]
    public void FindDialog_OpensFilteredToBossesWorthExp_AndHandsBackTheTicked()
    {
        var vm = new FindBossesDialogViewModel(
        [
            new BossCandidate(1, "shopkeeper", 1, 5, [], "Room 1/1"),
            new BossCandidate(2, "dragon", 12, 2600000, ["7/1358"], "Room 7/1358"),
            new BossCandidate(3, "wyrm", 3, 900000, ["7/1"], "Room 7/1"),
        ]);
        Assert.Equal(new[] { "dragon", "wyrm" }, vm.Rows.Cast<FindBossRowViewModel>().Select(r => r.Name));
        Assert.False(vm.AddCommand.CanExecute(null));

        vm.MinRespawnText = "5";
        vm.PickShownCommand.Execute(null);
        vm.MinRespawnText = "0";
        IReadOnlyList<BossCandidate>? got = null;
        vm.CloseRequested += r => got = r;
        vm.AddCommand.Execute(null);

        Assert.Equal(new[] { 2 }, got!.Select(c => c.Number));
    }

    // The Debuff Watchdog lists every boss the set has and every monster the boss list
    // tracks besides, at the list's rooms; a listed boss with no monster record (a box)
    // has nothing to debuff, and a boss both know is listed once.
    [Fact]
    public void DebuffTargets_AreTheSetsBosses_AndTheListsMonsters()
    {
        SeedGameData("Paradigm",
            new Mob(10, "ogre king"),
            new Mob(30, "giant warden", GameLimit: 5, SummonedBy: "Room 3/30"),
            new Mob(31, "test dragon", InGame: 0));
        BossDef warden = Boss("giant warden", 30);
        warden.Rooms.Add("3/31");
        SeedBosses(Boss("ogre king", 10), warden, Boss("wooden box", null));
        (BossStore bosses, GameDataCache cache) = NewStores();

        IReadOnlyList<BossCandidate> found = BossCatalog.DebuffTargets(cache, bosses.Resolve());

        Assert.Equal(new[] { "ogre king", "giant warden" }, found.Select(b => b.Name));
        Assert.Equal(new[] { "3/31" }, found[1].Rooms);
    }
}
