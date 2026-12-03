using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MudPlay.Game.Quests;
using MudPlay.Services;
using MudPlay.ViewModels.GameData.Tables;
using Xunit;

namespace MudPlay.Tests;

// Pins the Quest Flags table's rows and its filter box: the requirement columns reach the
// grid, a flag is found by its number without dragging in every other number that contains
// those digits, and by its name.
public sealed class QuestFlagsSectionViewModelTests : IDisposable
{
    private readonly string _root;

    public QuestFlagsSectionViewModelTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "mudplay-questflags-section-tests-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* best-effort */ }
    }

    // Flags 13, 130 and 133, with "13" also turning up as a give value and in a room number.
    private const string TBInfoJson = """
        [
          { "Number": 1, "Action": "touch stone:minlevel 12:class 2:checkitem 7:takeitem 8:giveability 13 1\n", "Called From": "Room 1/130" },
          { "Number": 2, "Action": "giveability 130 13\n", "Called From": "Room 1/5" },
          { "Number": 3, "Action": "giveability 133 1\n", "Called From": "" }
        ]
        """;

    private async Task<QuestFlagsSectionViewModel> LoadAsync()
    {
        string dir = Path.Combine(_root, "alpha");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), TBInfoJson);
        File.WriteAllText(Path.Combine(dir, "Classes.json"), """[ { "Number": 2, "Name": "Mage" } ]""");
        File.WriteAllText(Path.Combine(dir, "Items.json"),
            """[ { "Number": 7, "Name": "rune" }, { "Number": 8, "Name": "candle" } ]""");
        GameDataCache cache = new(_root);
        cache.SwitchSet("alpha");
        QuestFlagsSectionViewModel vm = new(new QuestFlagIndex(cache), cache);
        await vm.LoadAsync();
        return vm;
    }

    private static void Filter(QuestFlagsSectionViewModel vm, string text)
    {
        vm.SearchText = text;
        vm.ApplySearchCommand.Execute(null);   // the box searches on Enter
    }

    [Fact]
    public async Task Rows_CarryTheLinesCommandAndRequirements()
    {
        QuestFlagsSectionViewModel vm = await LoadAsync();

        GameDataRow row = vm.AllRows.Single(r => r.Get("Flag") == "13");
        Assert.Equal("touch stone", row.Get("Command"));
        Assert.Equal("12+", row.Get("Level"));
        Assert.Equal("Mage", row.Get("Class"));
        Assert.Equal("rune, candle (taken)", row.Get("Items"));
        Assert.Equal("1/130", row.Get("Location"));
    }

    [Fact]
    public async Task Filter_FlagNumber_ShowsThatFlagOnly()
    {
        QuestFlagsSectionViewModel vm = await LoadAsync();

        Filter(vm, "13");

        // Not flag 130 or 133, nor the row whose give value is 13.
        Assert.Equal(new[] { "13" }, vm.FilteredRows.Select(r => r.Get("Flag")));
    }

    [Fact]
    public async Task Filter_FlagName_FindsTheFlag()
    {
        QuestFlagsSectionViewModel vm = await LoadAsync();

        Filter(vm, "phoenix");

        Assert.Equal(new[] { "133" }, vm.FilteredRows.Select(r => r.Get("Flag")));
    }

    [Fact]
    public async Task Filter_OtherText_StillMatchesAnyColumn()
    {
        QuestFlagsSectionViewModel vm = await LoadAsync();

        Filter(vm, "1/5");

        Assert.Equal(new[] { "130" }, vm.FilteredRows.Select(r => r.Get("Flag")));
    }
    // The Quest column reads a flag as the Quest Status tab does: a quest, with the flags
    // that keep it from being started, or a step of another quest (user, 2026-12-02:
    // what the quest crawl learns reaches this table too).
    [Fact]
    public async Task TheQuestColumn_NamesQuestsTheirStartLocks_AndStepsOfAnotherQuest()
    {
        string dir = Path.Combine(_root, "beta");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), """
            [
              { "Number": 1, "Action": "failability 127:giveability 126 1\n", "Called From": "Room 1/1" },
              { "Number": 2, "Action": "failability 126:giveability 127 1\n", "Called From": "Room 1/2" },
              { "Number": 3, "Action": "checkability 3000 15:testability 3000 16:giveability 3004 1\n", "Called From": "Room 1/3" },
              { "Number": 4, "Action": "checkability 3000 16:checkability 3004 1:giveability 3000 17\n", "Called From": "Room 1/4" },
              { "Number": 5, "Action": "giveability 3000 15\n", "Called From": "Room 1/5" }
            ]
            """);
        GameDataCache cache = new(_root);
        cache.SwitchSet("beta");
        QuestFlagsSectionViewModel vm = new(new QuestFlagIndex(cache), cache);
        await vm.LoadAsync();

        string Role(string flag) => vm.AllRows.First(r => r.Get("Flag") == flag).Get("Quest") ?? string.Empty;
        Assert.StartsWith("quest · can't start holding ", Role("126"));
        Assert.Equal("quest", Role("3000"));
        Assert.StartsWith("step of ", Role("3004"));
        Assert.Contains("3000", Role("3004"));
    }
    // A line an NPC's dialogue reaches has no room of its own; the table places it where
    // the quest guides place that NPC (RoomSearchService.QuestKillRooms).
    [Fact]
    public async Task ALineAnNpcReaches_IsPlacedWhereTheNpcStands()
    {
        string dir = Path.Combine(_root, "gamma");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), """
            [ { "Number": 1, "Action": "giveability 5 1\n", "Called From": "Monster #77" } ]
            """);
        File.WriteAllText(Path.Combine(dir, "Monsters.json"), """[ { "Number": 77, "Name": "old hermit" } ]""");
        GameDataCache cache = new(_root);
        cache.SwitchSet("gamma");
        var placed = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.IReadOnlyList<MudPlay.Game.Map.RoomKey>>
        {
            [77] = [new MudPlay.Game.Map.RoomKey(2, 9)],
        };
        QuestFlagsSectionViewModel vm = new(new QuestFlagIndex(cache), cache, placement: () => placed);
        await vm.LoadAsync();

        Assert.Equal("2/9", vm.AllRows.Single(r => r.Get("Flag") == "5").Get("Location"));
    }
}
