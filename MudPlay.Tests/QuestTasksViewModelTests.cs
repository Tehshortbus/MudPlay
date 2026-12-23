using System;
using System.Linq;
using MudPlay.Game.Quests;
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

    // Both kinds are listed beside the quests until a kind is picked; each kind chip lists
    // its own, and the Standard chip (Listed off) none.
    [Fact]
    public void TheChips_ListTheTasksOfTheirKind()
    {
        Assert.Equal(5, _vm.Cards.Count);
        Assert.Equal((4, 1), (_vm.DailyCount, _vm.WeeklyCount));

        _vm.Kind = QuestTaskKind.Daily;
        Assert.Equal(new[] { "Vermin Control", "Road Patrol", "Smuggler Investigation", "Healer's Supplies" },
            _vm.Cards.Select(c => c.Name));
        Assert.Equal("Vermin Control", _vm.Selected?.Name);

        _vm.Kind = QuestTaskKind.Weekly;
        Assert.Equal("Champion of the Labyrinth", Assert.Single(_vm.Cards).Name);

        _vm.Listed = false;
        Assert.Empty(_vm.Cards);
    }

    // On the shelves beside the quests: a task taken or open to take is Available; with the
    // day's five spent, every daily not under way is Done, still listed and read but
    // offering no Auto-run, and the header's count turns red (paradigm-20261204-060805;
    // user, 2026-12-04: once the five are spent all dailies move into Done).
    [Fact]
    public void TasksGoOnTheShelves_AndTheSpentKindCantBeRun()
    {
        Read(Ledger("Road Patrol", 0, ("monsters killed on the Darkwood Forest main road", 7, 25)));
        _w.Tracker.Ledger()!.DoneToday.Add("Vermin Control");
        _vm.Rebuild();

        _vm.Kind = QuestTaskKind.Daily;
        QuestTaskCardViewModel Card(string name) => _vm.Cards.Single(c => c.Name == name);
        Assert.Equal((QuestShelf.Available, "Under way"), (Card("Road Patrol").Shelf, Card("Road Patrol").Status));
        Assert.Equal((QuestShelf.Done, false), (Card("Vermin Control").Shelf, Card("Vermin Control").CanRun));
        QuestTaskCardViewModel spent = Card("Smuggler Investigation");
        Assert.Equal((QuestShelf.Done, "✕ No dailies left", true, false), (spent.Shelf, spent.Status, spent.IsSpent, spent.CanRun));
        Assert.True(_vm.NoDailiesLeft);
        Assert.Equal(("1 of 1 weekly left", false), (_vm.WeeklyLeftText, _vm.NoWeeklyLeft));

        _vm.Kind = null;
        _vm.Shelf = QuestShelf.Available;
        Assert.Equal(new[] { "Road Patrol", "Champion of the Labyrinth" }, _vm.Cards.Select(c => c.Name));
        Assert.Equal((0, 3), (_vm.CountOn(QuestShelf.LockedOut), _vm.CountOn(QuestShelf.Done)));
    }

    // The same daily can fill every one of the day's five: one done today stays Available,
    // and can be run again, while a slot is left (user, 2026-12-04).
    [Fact]
    public void ADailyDoneToday_StaysAvailable_WhileASlotIsLeft()
    {
        Read(Ledger(null, 4));
        _w.Tracker.Ledger()!.DoneToday.Add("Vermin Control");
        _vm.Rebuild();
        _vm.Kind = QuestTaskKind.Daily;
        _vm.Shelf = QuestShelf.Available;

        QuestTaskCardViewModel vermin = _vm.Cards.Single(c => c.Name == "Vermin Control");
        Assert.Equal(("Done today", true), (vermin.Status, vermin.CanRun));
        Assert.Equal(4, _vm.Cards.Count);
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
        Assert.All(_vm.Cards, c => Assert.False(c.CanRun));
    }

    // A daily turned in with slots left: the strip offers to run it again, and that starts
    // a run of the same daily, while the day has a slot left.
    [Fact]
    public void ADailyTurnedIn_WithSlotsLeft_CanBeRunAgain()
    {
        _w.Rooms.SetLocated(Road);
        _w.Answers(Ledger("Vermin Control", 4, ("giant rats killed", 25, 25), ("Greater Rat defeated", 1, 1)));
        _vm.Kind = QuestTaskKind.Daily;
        _vm.Cards.Single(c => c.Name == "Vermin Control").RunCommand!.Execute(null);
        _w.Wait(TimeSpan.FromSeconds(2));
        _w.WalkThere();
        _w.Answers(Ledger(null, 3));
        _w.Wait(TimeSpan.FromSeconds(2));
        _w.Wait(TimeSpan.FromSeconds(2));

        Assert.Equal(("Turned in:", true), (_vm.RunLabel, _vm.CanRunAgain));
        Read(Ledger(null, 0));
        Assert.False(_vm.CanRunAgain);
        Read(Ledger(null, 3));
        Assert.True(_vm.CanRunAgain);

        _vm.RunAgainCommand.Execute(null);
        Assert.Equal(("Currently running:", "Vermin Control", false), (_vm.RunLabel, _vm.RunName, _vm.CanRunAgain));
    }

    // A task's STEPS picker lists the library as the Navigation window files it, folders
    // shut; a search keeps the folders holding a match, opened, matching a folder's name
    // too; a pick is saved for the task, and the run's own steps put back (user,
    // 2026-12-23: a search over the loops' folders, not a list of every loop).
    [Fact]
    public void AStepsPick_SearchesTheLoopsFolders_AndIsSavedForTheTask()
    {
        Game.Map.Loop Loop(string name, string folder) => new(name, Array.Empty<Game.Map.RoomKey>()) { Folder = folder };
        Game.Map.Loop[] library = { Loop("rat lap", "Sewers/Rats"), Loop("eel run", "Sewers"), Loop("patrol", "Town"), Loop("loose", "") };
        using QuestTasksViewModel vm = new(_w.Tracker, () => _w.Level, schedule: _w.Timers.Arm, runner: _w.Runner, loops: () => library);
        QuestTaskCardViewModel vermin = vm.Cards.Single(c => c.Name == "Vermin Control");
        ViewModels.Navigation.LoopPickerViewModel steps = vermin.Steps;
        string[] Shown() => steps.Rows.Select(r => r.Item switch
        {
            ViewModels.Navigation.NavFolderNodeViewModel f => $"{new string('>', r.Depth)}[{f.Name}]",
            ViewModels.Navigation.LoopRowViewModel l => $"{new string('>', r.Depth)}{l.Name}",
            _ => "?",
        }).ToArray();

        Assert.Equal(QuestTaskCardViewModel.OwnSteps, steps.CurrentText);
        Assert.Equal(new[] { "[Sewers]", "[Town]", "loose" }, Shown());

        steps.SearchText = "rat";
        Assert.Equal(new[] { "[Sewers]", ">[Rats]", ">>rat lap" }, Shown());
        steps.SearchText = "town";
        Assert.Equal(new[] { "[Town]", ">patrol" }, Shown());
        steps.SearchText = "nothing like it";
        Assert.True(steps.HasNoMatches);
        steps.SearchText = "";
        Assert.Equal(new[] { "[Sewers]", "[Town]", "loose" }, Shown());

        steps.SearchText = "rat";
        steps.PickCommand.Execute(steps.Rows.Select(r => r.Item).OfType<ViewModels.Navigation.LoopRowViewModel>().Single());
        QuestTask vermincontrol = QuestTaskCatalog.Read(_w.Cache).Single().Dailies.Single(t => t.Name == "Vermin Control");
        Assert.Equal("rat lap", _w.Tracker.LoopFor(vermincontrol));
        Assert.Equal("Sewers/Rats / rat lap", steps.CurrentText);

        steps.PickNoneCommand.Execute(null);
        Assert.Null(_w.Tracker.LoopFor(vermincontrol));
        Assert.Equal(QuestTaskCardViewModel.OwnSteps, steps.CurrentText);
    }
}
