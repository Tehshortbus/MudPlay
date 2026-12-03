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
        (302, "Beta"), (304, "Twin"), (305, "Twin"), (301, "Alpha"), (300, "Zeta"),
        (209, "The Last March"), (303, "Riddle"),
    };

    private static (int Flag, string Title)[] Shown(QuestSectionViewModel vm) =>
        vm.Quests.Select(c => (c.Flag, c.Title)).ToArray();

    [Fact]
    public void OnAShelf_CardsGoByLevel_TiesByNameThenFlag_UnknownLevelLast()
    {
        using QuestSectionViewModel vm = Build();

        Assert.Equal(FullOrder, Shown(vm));
        Assert.Equal("Level 5", vm.Quests[0].RequiredLevelText);
        Assert.Equal("Level unknown", vm.Quests[^1].RequiredLevelText);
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
        void Carry(string items)
        {
            server.Line($"You are carrying {items}5 copper farthings.");
            server.Line("You have no keys.");
            server.Line("Wealth:    5 copper farthings");
            server.Line("Encumbrance:    36/2880  -  Light  [1%]");
            server.Line("[HP=100/MA=50]:");
        }

        CharacterProfile character = _profile.Current!;
        character.QuestDraftRevision = QuestTickMigration.CurrentDraftRevision;
        character.QuestLog = new List<QuestProgress> { new(310, 0) { FlagValue = 1 } };
        using var vm = new QuestSectionViewModel(new PlayerStats(), cache, _profile, quests, new QuestBonusState(),
            inventory, item => cache.FindNameByNumber("Items", item) is { } name ? inventory.Snapshot.PackCount(name) : 0);
        QuestCardViewModel card = vm.Quests.Single(c => c.Flag == 310);
        vm.SelectQuestCommand.Execute(card);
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

        character.QuestLog = new List<QuestProgress> { new(310, 0) { FlagValue = 2 } };
        vm.QuestAlignGood = true;                                            // a rebuild, as a flag read brings
        Assert.Equal(new[] { true, true, true, false, false }, Ticks());
        Assert.Equal(310, vm.SelectedQuest?.Flag);

        character.QuestLog = new List<QuestProgress> { new(310, 0) { FlagValue = 3 } };
        vm.QuestAlignGood = false;
        Assert.Equal(new[] { true, true, true, true, true }, Ticks());
    }
}
