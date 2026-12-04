using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MudPlay.Game;
using MudPlay.Game.Inventory;
using MudPlay.Game.Quests;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using MudPlay.ViewModels.CharacterWorkshop;
using Xunit;

namespace MudPlay.Tests;

// The Quest Status list a player reads: its order on a shelf (by required level, unknown
// levels last) and which crawled flags it shows (never a progress mark), built by the real
// section view model over a seeded game-data set, a loaded profile and the realm's quest
// names arriving through QuestStore.ApplyServerNames.
public sealed class QuestSectionViewModelTests : IDisposable
{
    private readonly string _root;
    private readonly GameDataCache _cache;
    private readonly ProfileService _profile = TestProfiles.Loaded();
    private readonly QuestStore _quests;

    public QuestSectionViewModelTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "mudplay-queststatus-tests-" + Path.GetRandomFileName());
        string set = Path.Combine(_root, "test-set");
        Directory.CreateDirectory(set);
        string[] actions =
        {
            "minlevel 20:giveability 300 1:addexp 100",
            "minlevel 20:giveability 301 1:addexp 100",
            "minlevel 5:giveability 302 1:addexp 100",
            "giveability 303 1:addexp 100",                       // no level gate anywhere
            "minlevel 10:giveability 304 1:addexp 100",
            "minlevel 10:giveability 305 1:addexp 100",
            // Anomaly v1.0.4's Last March (209) and the two kill proofs its hand-in reads.
            "minlevel 60:checkability 208 2:giveability 209 1:text 12080",
            "checkability 209 1:testability 209 1:failitem 4457:giveability 238 1:giveitem 4457",
            "checkability 209 1:testability 209 1:failitem 4458:giveability 239 1:giveitem 4458",
            "checkability 209 1:testability 209 1:checkability 238 1:checkability 239 1:checkitem 4457:checkitem 4458"
                + ":takeitem 4457:takeitem 4458:giveability 209 2:giveitem 4456:text 12082",
            // A gryphon roost mark and the flight that reads it.
            "giveability 240 1:text 12193",
            "checkability 240 1 22004:price 200000 22003:teleport 1 135",
        };
        File.WriteAllText(Path.Combine(set, "TBInfo.json"),
            JsonSerializer.Serialize(actions.Select(a => new Dictionary<string, object> { ["Action"] = a })));
        _cache = new GameDataCache(_root);
        _cache.SwitchSet("test-set");

        _quests = new QuestStore(seedPath: Path.Combine(_root, "no-seed.json"));
        _quests.ApplyServerNames(new ServerQuestName[]
        {
            new(209, 1, null, "The Last March"),
            new(238, 1, null, "Last March: Jarl Skarn Thunderhand defeated"),
            new(239, 1, null, "Last March: Old Grollach defeated"),
            new(300, 1, null, "Zeta"),
            new(301, 1, null, "Alpha"),
            new(302, 1, null, "Beta"),
            new(303, 1, null, "Riddle"),
            new(304, 1, null, "Twin"),
            new(305, 1, null, "Twin"),
        });
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { /* best-effort cleanup of the temp set */ }
    }

    private QuestSectionViewModel Build() =>
        new(new PlayerStats(), _cache, _profile, _quests, new QuestBonusState());

    // Every quest of the set below sits on the Available shelf: the character's level is
    // unknown, which gates nothing, and none is done.
    private static readonly (int Flag, string Title)[] FullOrder =
    {
        (303, "Riddle"), (302, "Beta"), (304, "Twin"), (305, "Twin"), (301, "Alpha"), (300, "Zeta"),
        (209, "The Last March"),
    };

    private static (int Flag, string Title)[] Shown(QuestSectionViewModel vm) =>
        vm.Quests.Select(c => (c.Flag, c.Title)).ToArray();

    [Fact]
    public void OnAShelf_CardsGoByLevel_TiesByNameThenFlag()
    {
        using QuestSectionViewModel vm = Build();

        Assert.Equal(FullOrder, Shown(vm));
        Assert.Equal(string.Empty, vm.Quests[0].RequiredLevelText);   // no level gate
        Assert.Equal("Level 5", vm.Quests[1].RequiredLevelText);
    }

    // On Stock a run starts from the guide (user, 2026-12-03): the highest flag value
    // whose lines the card has ticked, or the value on record when that is higher. The
    // Last March's card is two fetches (the kill proofs) and the hand-in at 2: a fetch
    // ticked proves no value of the flag; all three ticked prove 2.
    [Fact]
    public void GuideStage_IsTheValueTheTicksShowReached_OrTheValueOnRecord()
    {
        CharacterProfile character = _profile.Current!;
        character.QuestDraftRevision = QuestTickMigration.CurrentDraftRevision;
        character.QuestLog = null;
        using QuestSectionViewModel vm = Build();
        QuestCardViewModel card = vm.Quests.Single(c => c.Flag == 209);
        List<QuestStepRowViewModel> lines = card.Steps.Where(r => r.IsCheckable).ToList();
        Assert.Equal(3, lines.Count);
        Assert.Equal(0, vm.GuideStage(card));

        lines[0].IsChecked = true;
        Assert.Equal(0, vm.GuideStage(card));

        lines[1].IsChecked = true;
        lines[2].IsChecked = true;
        Assert.Equal(2, vm.GuideStage(card));

        lines[2].IsChecked = false;
        character.QuestLog!.Single(p => p.Flag == 209).FlagValue = 2;
        Assert.Equal(2, vm.GuideStage(card));
    }

    [Fact]
    public void ProgressMarks_GetNoCard_YetTheirProgressAndTheParentsStay()
    {
        CharacterProfile character = _profile.Current!;
        character.QuestDraftRevision = QuestTickMigration.CurrentDraftRevision;   // ticks made on today's drafts
        character.QuestLog = new List<QuestProgress>
        {
            new(209, 0) { FlagValue = 1, CheckedSteps = new List<int> { 0 } },
            new(238, 0) { Complete = true, FlagValue = 1 },
        };
        DateTimeOffset read = new(2026, 12, 2, 8, 0, 0, TimeSpan.Zero);
        character.QuestFlagReads = new Dictionary<int, QuestFlagRead>
        {
            [209] = new() { Value = 1, At = read },
            [238] = new() { Value = 1, At = read },
        };

        using QuestSectionViewModel vm = Build();

        Assert.DoesNotContain(vm.Quests, c => c.Flag is 238 or 239 or 240);
        Assert.Equal("flag 209 = 1", vm.Quests.Single(c => c.Flag == 209).FlagReadText);

        // A tick elsewhere saves the quest log; the hidden mark's record goes with it.
        vm.Quests.Single(c => c.Flag == 302).IsComplete = true;

        List<QuestProgress> log = character.QuestLog!;
        QuestProgress mark = log.Single(p => p.Flag == 238);
        Assert.True(mark.Complete);
        Assert.Equal(1, mark.FlagValue);
        QuestProgress march = log.Single(p => p.Flag == 209);
        Assert.Equal(1, march.FlagValue);
        Assert.Equal(new[] { 0 }, march.CheckedSteps);
        Assert.Equal(1, character.QuestFlagReads![238].Value);
    }

    // The shipped guides are written by hand (every alignment quest has one), so their
    // lines carry no flag values, and a flag read ticked only drafted checklists: the
    // Evil 1st Alignment Quest's card sat unticked with its flag at 2. A read now ticks
    // the written lines that name a step it has reached. A fetch that moves no flag is
    // ticked as soon as the pack holds what it brings, as many as the hand-in takes, on
    // the card as it stands (the picked quest stays picked); and every line is ticked once
    // the flag is at the quest's complete value. The player's own tick is saved without
    // the pack's, and saving it loses no flag value the ticks are read from.
    [Fact]
    public void AWrittenChecklist_IsTickedByTheFlag_ItsFetchByThePack_AndWholeAtTheCompleteValue()
    {
        string set = Path.Combine(_root, "guide-set");
        Directory.CreateDirectory(set);
        string[] actions =
        {
            "take oath:giveability 310 1",
            "cut reeds:checkability 310 1:testability 310 1:giveitem 9001",
            "weave mat:checkability 310 1:checkitem 9001:takeitem 9001:takeitem 9001:giveability 310 2",
            "ring bell:checkability 310 2:giveability 310 3",
        };
        File.WriteAllText(Path.Combine(set, "TBInfo.json"), JsonSerializer.Serialize(actions.Select((a, i) =>
            new Dictionary<string, object> { ["Number"] = 9000 + i, ["Action"] = a, ["Called From"] = "Room 1/1" })));
        File.WriteAllText(Path.Combine(set, "Items.json"), """[ { "Number": 9001, "Name": "river reed" } ]""");
        var cache = new GameDataCache(_root);
        cache.SwitchSet("guide-set");
        string seed = Path.Combine(_root, "guide-seed.json");
        File.WriteAllText(seed, JsonSerializer.Serialize(new[]
        {
            new QuestDefinition
            {
                Flag = 310,
                Steps = "Written by hand.\n[](1/1) `take oath`\n[](1/2) gather 2 river reeds\n[](1/1) `weave mat`\n[](1/1) `ring bell`\n[] go home",
            },
        }));
        var quests = new QuestStore(seedPath: seed);

        // The pack as the game reports it, through the client's own inventory reader.
        var router = new MessageRouter();
        DefaultPatterns.Seed(router);
        var server = new ServerFeed(router);
        using var inventory = new InventoryManager();
        inventory.AttachLineExtractor(server.Lines);
        ManualTimers? sweep = null;
        void Carry(string items)
        {
            server.Line($"You are carrying {items}5 copper farthings.");
            server.Line("You have no keys.");
            server.Line("Wealth:    5 copper farthings");
            server.Line("Encumbrance:    36/2880  -  Light  [1%]");
            server.Line("[HP=100/MA=50]:");
            sweep?.RunAll();
        }

        CharacterProfile character = _profile.Current!;
        character.QuestDraftRevision = QuestTickMigration.CurrentDraftRevision;
        character.QuestLog = new List<QuestProgress> { new(310, 0) { FlagValue = 1 } };
        // The pack's sweep runs a moment after the last change of a burst (ManualTimers).
        ManualTimers timers = new();
        sweep = timers;
        using var vm = new QuestSectionViewModel(new PlayerStats(), cache, _profile, quests, new QuestBonusState(),
            inventory, item => cache.FindNameByNumber("Items", item) is { } name ? inventory.Snapshot.PackCount(name) : 0, timers.Arm);
        QuestCardViewModel card = vm.Quests.Single(c => c.Flag == 310);
        vm.SelectEntryCommand.Execute(card);
        bool[] Ticks() => vm.Quests.Single(c => c.Flag == 310).Steps.Where(r => r.IsCheckable).Select(r => r.IsChecked).ToArray();

        Assert.Equal(new[] { true, false, false, false, false }, Ticks());

        Carry("river reed, ");
        Assert.Equal(new[] { true, false, false, false, false }, Ticks());   // the mat takes two

        Carry("2 river reed, ");
        Assert.Equal(new[] { true, true, false, false, false }, Ticks());
        Assert.Same(card, vm.Quests.Single(c => c.Flag == 310));             // ticked where it stands
        Assert.Null(character.QuestLog!.Single().CheckedSteps);              // the pack's tick, not the player's

        QuestStepRowViewModel home = card.Steps.Last(r => r.IsCheckable);
        home.IsChecked = true;                                               // the player's own
        Assert.Equal(new[] { 4 }, character.QuestLog!.Single().CheckedSteps);
        home.IsChecked = false;
        Assert.Equal(1, character.QuestLog!.Single().FlagValue);             // the read outlives the save

        Carry("");
        Assert.Equal(new[] { true, false, false, false, false }, Ticks());   // dropped again

        sweep = null;                                                        // a burst: one sweep after it
        Carry("river reed, ");
        Carry("2 river reed, ");
        Assert.Equal(1, timers.Pending);
        timers.RunAll();
        Assert.Equal(new[] { true, true, false, false, false }, Ticks());
        sweep = timers;
        Carry("");

        character.QuestLog = new List<QuestProgress> { new(310, 0) { FlagValue = 2 } };
        vm.QuestAlignGood = true;                                            // a rebuild, as a flag read brings
        Assert.Equal(new[] { true, true, true, false, false }, Ticks());
        Assert.Equal(310, vm.SelectedQuest?.Flag);

        character.QuestLog = new List<QuestProgress> { new(310, 0) { FlagValue = 3 } };
        vm.QuestAlignGood = false;
        Assert.Equal(new[] { true, true, true, true, true }, Ticks());
    }

    // The player's own Blood Champ and High Druid cards sat unticked through a whole run,
    // the golden chalice in the pack. A quest not begun has no flag value on record; a
    // read of 0 stands in for it. And the shipped guides open with what gets the character to the quest's
    // step (a ring for the arch, a key a kill drops, a key a device makes of it), none of
    // which the quest's own lines mention: such a line is ticked while the pack holds
    // what it names, and stays ticked once a door or a device has taken that again.
    [Fact]
    public void AGuidesLinesForWhatOpensTheWay_AreTickedByThePack_AndStayTickedWhenItIsSpent()
    {
        string set = Path.Combine(_root, "way-set");
        Directory.CreateDirectory(set);
        File.WriteAllText(Path.Combine(set, "TBInfo.json"), JsonSerializer.Serialize(new[]
        {
            new Dictionary<string, object> { ["Number"] = 9100, ["Action"] = "touch gem:failability 320:giveability 320 2", ["Called From"] = "Room 1/3" },
        }));
        File.WriteAllText(Path.Combine(set, "Items.json"),
            """[ { "Number": 9010, "Name": "thorn ring" }, { "Number": 9011, "Name": "cross key" }, { "Number": 9012, "Name": "temple key" } ]""");
        var cache = new GameDataCache(_root);
        cache.SwitchSet("way-set");
        string seed = Path.Combine(_root, "way-seed.json");
        File.WriteAllText(seed, JsonSerializer.Serialize(new[]
        {
            new QuestDefinition
            {
                Flag = 320,
                Steps = "[] (1/1) or (1/2) obtain thorn ring{s} (1 per character or 2 rings for a group)\n"
                    + "[] (1/2) kill warden (cross key)\n"
                    + "[] (1/2) (must have the key) `put key in slot` (temple key)\n"
                    + "[] (1/2) `use temple key e`\n"
                    + "[] (1/3) `touch gem`",
            },
        }));
        var quests = new QuestStore(seedPath: seed);

        var router = new MessageRouter();
        DefaultPatterns.Seed(router);
        var server = new ServerFeed(router);
        using var inventory = new InventoryManager();
        inventory.AttachLineExtractor(server.Lines);
        ManualTimers? sweep = null;
        void Carry(string items)
        {
            server.Line($"You are carrying {items}5 copper farthings.");
            server.Line("You have no keys.");
            server.Line("Wealth:    5 copper farthings");
            server.Line("Encumbrance:    36/2880  -  Light  [1%]");
            server.Line("[HP=100/MA=50]:");
            sweep?.RunAll();
        }
        int Held(int item) => cache.FindNameByNumber("Items", item) is { } name ? inventory.Snapshot.PackCount(name) : 0;

        CharacterProfile character = _profile.Current!;
        character.QuestDraftRevision = QuestTickMigration.CurrentDraftRevision;
        character.QuestLog = null;
        character.QuestFlagReads = null;

        // No value on record and no read: nothing to go by.
        Carry("thorn ring, ");
        using (var unread = new QuestSectionViewModel(new PlayerStats(), cache, _profile, quests, new QuestBonusState(), inventory, Held))
            Assert.All(unread.Quests.Single(c => c.Flag == 320).Steps.Where(r => r.IsCheckable), r => Assert.False(r.IsChecked));

        Carry("");
        character.QuestFlagReads = new Dictionary<int, QuestFlagRead>
        {
            [320] = new() { Value = 0, At = new DateTimeOffset(2026, 12, 3, 8, 0, 0, TimeSpan.Zero) },
        };
        ManualTimers timers = new();
        sweep = timers;
        using var vm = new QuestSectionViewModel(new PlayerStats(), cache, _profile, quests, new QuestBonusState(), inventory, Held, timers.Arm);
        bool[] Ticks() => vm.Quests.Single(c => c.Flag == 320).Steps.Where(r => r.IsCheckable).Select(r => r.IsChecked).ToArray();
        Assert.Equal(new[] { false, false, false, false, false }, Ticks());

        Carry("thorn ring, ");
        Assert.Equal(new[] { true, false, false, false, false }, Ticks());

        Carry("thorn ring, cross key, ");
        Assert.Equal(new[] { true, true, false, false, false }, Ticks());

        // The device takes the cross key for the temple key. Holding that key is not using it.
        Carry("thorn ring, temple key, ");
        Assert.Equal(new[] { true, true, true, false, false }, Ticks());

        // The door takes the temple key: what was got stays got.
        Carry("thorn ring, ");
        Assert.Equal(new[] { true, true, true, false, false }, Ticks());
        Assert.Null(character.QuestLog?.SingleOrDefault(p => p.Flag == 320)?.CheckedSteps);   // none of them the player's own tick

        character.QuestLog = new List<QuestProgress> { new(320, 0) { FlagValue = 2 } };
        vm.QuestAlignGood = true;                                            // a rebuild, as a flag read brings
        Assert.Equal(new[] { true, true, true, true, true }, Ticks());
    }

    // Read with a fresh client (nothing seen before): the keys a device took for its one
    // are shown got while that one is held, and a line that gets nothing is not read for
    // an item.
    [Fact]
    public void AGuidesWayLines_ReadOnlyWhatALineYields_AndAHandOverMadeOfItStandsForIt()
    {
        QuestDraftLine[] draft = { new(2, "[] (1/3) `touch gem`") { Commands = new[] { "touch gem" } } };
        var items = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["cross key"] = 1, ["runed key"] = 2, ["temple key"] = 3, ["black diamond"] = 4, ["altar"] = 5, ["lever"] = 6,
        };
        QuestChecklistProofs proofs = QuestChecklistProofs.OfWritten(
            "[] (7/1227) kill dark bishop (cross key)\n"
            + "[] (7/1258) kill dark wizard (runed key)\n"
            + "[] (7/1281) (must have both keys) `put keys in slot` (temple key)\n"
            + "[] (7/1272) `use temple key e`\n"
            + "[] (7/1530) Collect 50 black diamonds\n"
            + "[] (7/1400) `desecrate altar` (the pastor protects the altar)\n"
            + "[] (7/1401) kill the pastor, then pull lever (if alive)\n"
            + "[] (1/3) `touch gem`",
            draft,
            name => items.TryGetValue(name, out int id) ? id : null,
            item => item == 3 ? new[] { 1, 2 } : Array.Empty<int>());

        // The keys' lines, the device's and the diamonds'; not the door's, the altar's or the lever's.
        Assert.Equal(new[] { 0, 1, 2, 4 }, proofs.WayLines);

        Dictionary<int, int> pack = new();
        int Held(int item) => pack.GetValueOrDefault(item);
        Assert.Empty(proofs.Proven(0, Held));

        pack[1] = 1;
        Assert.Equal(new[] { 0 }, proofs.Proven(0, Held).Order());

        pack.Clear();
        pack[3] = 1;                                                         // both keys went into the device
        Assert.Equal(new[] { 0, 1, 2 }, proofs.Proven(0, Held).Order());

        pack[4] = 49;
        Assert.Equal(new[] { 0, 1, 2 }, proofs.Proven(0, Held).Order());
        pack[4] = 50;
        Assert.Equal(new[] { 0, 1, 2, 4 }, proofs.Proven(0, Held).Order());
    }
}
