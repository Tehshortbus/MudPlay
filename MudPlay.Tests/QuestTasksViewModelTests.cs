using System;
using System.Linq;
using MudPlay.Game.Quests.Tasks;
using MudPlay.ViewModels.CharacterWorkshop;
using Xunit;
using static MudPlay.Tests.QuestTaskWorld;

namespace MudPlay.Tests;

// Quest Status's tasks as the Daily and Weekly chips list them: a card a task, built
// from the givers' notes and the server's ledger read through the tracker, narrowed by
// the tab's search, and the run's line for the Automatic quest strip.
public sealed class QuestTasksViewModelTests : IDisposable
{
    private readonly QuestTaskWorld _w = new();
    private readonly QuestTasksViewModel _vm;

    public QuestTasksViewModelTests()
    {
        _vm = new QuestTasksViewModel(_w.Tracker, () => _w.Level, schedule: _w.Timers.Arm, runner: _w.Runner);
    }

    public void Dispose()
    {
        _vm.Dispose();
        _w.Dispose();
    }

    private void Read(params string[] reply)
    {
        _w.Answers(reply);
        _w.Type("quest");
    }

    // The list shows quests until a task chip is picked; each chip lists its kind.
    [Fact]
    public void TheChips_ListTheTasksOfTheirKind()
    {
        Assert.Empty(_vm.Cards);
        Assert.Equal((4, 1), (_vm.DailyCount, _vm.WeeklyCount));

        _vm.Kind = QuestTaskKind.Daily;
        Assert.Equal(new[] { "Vermin Control", "Road Patrol", "Smuggler Investigation", "Healer's Supplies" },
            _vm.Cards.Select(c => c.Name));
        Assert.Equal("Vermin Control", _vm.Selected?.Name);

        _vm.Kind = QuestTaskKind.Weekly;
        Assert.Equal("Champion of the Labyrinth", Assert.Single(_vm.Cards).Name);
    }

    // The header under a task chip: the slots spent, the tasks by where they stand, and
    // what the slots left pay. A Goblin Mage's level 8 is 35,105 exp, and Vermin
    // Control paid 20% of it, 7,021 (user's turn-in screenshot, 2026-12-03).
    [Fact]
    public void TheHeaderTally_CountsTheSlotsAndWhatTheyStillPay()
    {
        using QuestTasksViewModel vm = new(_w.Tracker, () => _w.Level, schedule: _w.Timers.Arm, levelSpan: () => 35105);
        Read(Ledger("Road Patrol", 4, ("monsters killed on the Darkwood Forest main road", 7, 25)));
        _w.Tracker.Ledger()!.DoneToday.Add("Vermin Control");
        vm.Rebuild();

        vm.Kind = QuestTaskKind.Daily;
        Assert.Equal((1, 5), (vm.SlotsUsed, vm.SlotsTotal));
        Assert.Equal((2, 1, 0, 1), (vm.OpenCount, vm.UnderWayCount, vm.GivenUpCount, vm.DoneCount));
        Assert.Equal(4 * 7021L, vm.ExpLeft);

        vm.Kind = QuestTaskKind.Weekly;
        Assert.Equal((0, 1), (vm.SlotsUsed, vm.SlotsTotal));
        Assert.Equal(35105L, vm.ExpLeft);

        Assert.Null(_vm.ExpLeft);
    }

    // A task under way leads its list, with the server's counts on its card and goals.
    [Fact]
    public void TheTaskUnderWay_LeadsWithItsCounts()
    {
        Read(Ledger("Road Patrol", 4, ("monsters killed on the Darkwood Forest main road", 7, 25)));
        _vm.Kind = QuestTaskKind.Daily;

        QuestTaskCardViewModel card = _vm.Cards[0];
        Assert.Equal(("Road Patrol", "Under way", "7/25"), (card.Name, card.Status, card.ProgressText));
        Assert.Equal("monsters killed on the Darkwood Forest main road: 7 of 25", card.NextGoalText);
        Assert.Equal("7 of 25", Assert.Single(card.Goals).CountText);
        Assert.Equal("4 of 5 dailies left", _vm.DailiesLeftText);
        Assert.Equal("Open", _vm.Cards[1].Status);
    }

    [Fact]
    public void TheSearch_NarrowsTheTasks()
    {
        _vm.Kind = QuestTaskKind.Daily;

        _vm.Search("smug");

        Assert.Equal("Smuggler Investigation", Assert.Single(_vm.Cards).Name);
    }

    // Tasks for another level band are listed only on request.
    [Fact]
    public void AnotherBandsTasks_ShowOnlyWithAllGivers()
    {
        _w.Level = 20;
        _vm.Rebuild();
        _vm.Kind = QuestTaskKind.Daily;
        Assert.Empty(_vm.Cards);
        Assert.True(_vm.HasNoMatches);

        _vm.ShowAllGivers = true;

        Assert.Equal(4, _vm.Cards.Count);
        Assert.All(_vm.Cards, c => Assert.Equal("Other level", c.Status));
    }

    // Auto-run on a card starts the run; while it runs no card offers another.
    [Fact]
    public void AutoRun_StartsTheRun_AndTheCardsStopOfferingIt()
    {
        _w.Answers(Ledger(null, 5));
        _vm.Kind = QuestTaskKind.Daily;

        _vm.Cards.Single(c => c.Name == "Vermin Control").RunCommand!.Execute(null);

        Assert.True(_vm.RunActive);
        Assert.Equal(("Currently running:", "Vermin Control"), (_vm.RunLabel, _vm.RunName));
        Assert.False(_vm.RunningNotPicked);
        Assert.All(_vm.Cards, c => Assert.False(c.CanRun));
    }
}
