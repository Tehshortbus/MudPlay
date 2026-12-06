using System;
using System.IO;
using System.Linq;
using MudPlay.Game;
using MudPlay.Game.Quests;
using MudPlay.Game.Quests.Tasks;
using MudPlay.Services;
using MudPlay.ViewModels.CharacterWorkshop;
using Xunit;
using static MudPlay.Tests.QuestTaskWorld;

namespace MudPlay.Tests;

// The task card picked in Quest Status stays picked as the ledger is read again and the
// task cards are built afresh, and "Select this task" picks the running task's card.
public sealed class QuestSectionTaskPickTests : IDisposable
{
    private readonly QuestTaskWorld _w = new();
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mudplay-taskpick-tests-" + Path.GetRandomFileName());
    private readonly QuestSectionViewModel _vm;

    public QuestSectionTaskPickTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "empty-set"));
        GameDataCache cache = new(_root);
        cache.SwitchSet("empty-set");
        _vm = new QuestSectionViewModel(new PlayerStats(), cache, TestProfiles.Loaded(),
            new QuestStore(seedPath: Path.Combine(_root, "no-seed.json")), new QuestBonusState(),
            schedule: _w.Timers.Arm, taskTracker: _w.Tracker, taskRunner: _w.Runner);
        _vm.ShowShelfCommand.Execute("Daily");
    }

    public void Dispose()
    {
        _vm.Dispose();
        _w.Dispose();
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { /* best-effort cleanup of the temp set */ }
    }

    private QuestTaskCardViewModel Card(string name) =>
        _vm.Entries.OfType<QuestTaskCardViewModel>().Single(c => c.Name == name);

    private string? Picked => (_vm.SelectedEntry as QuestTaskCardViewModel)?.Name;

    private void Read(params string[] reply)
    {
        _w.Answers(reply);
        _w.Type("quest");
    }

    // A card clicked, then the ledger read again (each read and each minute's tick build
    // the cards afresh): the click holds, and the detail pane shows that task.
    [Fact]
    public void APickedTask_StaysPicked_WhenTheCardsAreBuiltAgain()
    {
        _vm.SelectEntryCommand.Execute(Card("Healer's Supplies"));
        Read(Ledger(null, 4));
        _w.Timers.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal("Healer's Supplies", Picked);
        Assert.Equal("Healer's Supplies", _vm.Tasks!.Selected?.Name);
        Assert.True(Card("Healer's Supplies").IsSelected);
    }

    // With another card picked, "Select this task" picks the running task's, and it holds.
    [Fact]
    public void SelectThisTask_PicksTheRunningTasksCard()
    {
        _w.Rooms.SetLocated(Road);
        _w.Answers(Ledger(null, 5));
        Card("Road Patrol").RunCommand!.Execute(null);
        _vm.SelectEntryCommand.Execute(Card("Healer's Supplies"));
        Assert.True(_vm.RunningTaskNotPicked);

        _vm.SelectRunningTaskCommand.Execute(null);
        Read(Ledger(null, 5));

        Assert.Equal("Road Patrol", Picked);
        Assert.False(_vm.RunningTaskNotPicked);
    }
}
