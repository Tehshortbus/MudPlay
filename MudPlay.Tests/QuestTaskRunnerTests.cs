using System;
using System.Linq;
using MudPlay.Game.Map;
using MudPlay.Game.Quests.Runner;
using MudPlay.Game.Quests.Tasks;
using Xunit;
using static MudPlay.Tests.QuestTaskWorld;

namespace MudPlay.Tests;

// Auto-run of a daily task, driven through the client's real paths: the walker on the
// world's map, the tracker reading the server's `quest` replies and progress lines, and
// the run's timers. The ledger is the run's only proof that a task was taken, a goal
// done, or the task turned in.
public sealed class QuestTaskRunnerTests : IDisposable
{
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(2);
    private readonly QuestTaskWorld _w = new();

    public void Dispose() => _w.Dispose();

    private QuestTask Daily(string name) => QuestTaskCatalog.Read(_w.Cache).Single().Dailies.Single(t => t.Name == name);

    private string Reason => _w.Status.Reason ?? string.Empty;

    // Vermin Control from start to end: to the giver, `ask … daily` and `accept 1`, a hunt
    // through the sewer rooms until the server counts 25 rats, the Greater Rat's room and
    // its call, the fight, and back to the giver to turn it in.
    [Fact]
    public void ADaily_IsTaken_Done_AndTurnedIn()
    {
        _w.Rooms.SetLocated(Road);
        _w.Answers(Ledger(null, 5));

        Assert.Null(_w.Runner.Start(Daily("Vermin Control")));
        _w.Wait(Poll);
        Assert.Equal(Giver, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Poll);
        _w.Answers(Ledger("Vermin Control", 5, ("giant rats killed", 0, 25), ("Greater Rat defeated", 0, 1)));
        _w.Wait(TimeSpan.FromSeconds(4));
        _w.Wait(Poll);

        // The lap through the sewer's three lairs: out to the dead end and back.
        AssertHunting(Sewer, DeadEnd, SewerBend);
        _w.Feed.Line("giant rats killed: 25 of 25.");
        _w.Wait(Poll);
        Assert.Single(_w.HuntsStopped);
        Assert.Equal(DeadEnd, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Poll);
        Assert.Equal("call rat", _w.Sent[^1]);

        _w.Present.Add(GreaterRat);
        _w.Wait(Poll);
        _w.Wait(Poll);
        Assert.Equal(new[] { "Greater Rat" }, _w.Engaged);
        _w.Present.Clear();
        _w.Answers(Ledger("Vermin Control", 5, ("giant rats killed", 25, 25), ("Greater Rat defeated", 1, 1)));
        _w.Wait(Poll);
        _w.Wait(TimeSpan.FromSeconds(4));
        Assert.Equal(Giver, _w.Walker.Destination);
        _w.WalkThere();
        _w.Answers(Ledger(null, 4));
        _w.Wait(Poll);
        _w.Wait(Poll);

        Assert.Equal(QuestTaskRunState.Done, _w.Status.State);
        Assert.Equal(new[] { "quest", "ask noble paladin winterhawk daily", "accept 1", "quest", "call rat", "quest", "turn in", "quest" }, _w.Sent);
        Assert.Equal(new[] { "Vermin Control" }, _w.Tracker.Ledger()!.DoneToday);
    }

    // Auto-run Party (user, 2026-12-06): taking the task is said to the party first, so
    // every member's client types it too. A member the check (`@quest task`) finds without
    // it is asked for it again, which a member who has it is refused harmlessly.
    [Fact]
    public void APartyRun_AsksAgain_ForAMemberWhoDidntTakeTheTask()
    {
        _w.Party = 3;
        _w.MemberTasks["Bo"] = Holding("Vermin Control", ("giant rats killed", 0, 25), ("Greater Rat defeated", 0, 1));
        _w.MemberTasks["Cy"] = null;
        TakeVerminControl();

        Assert.Equal(new[]
        {
            "quest", ".@party ask noble paladin winterhawk daily", "ask noble paladin winterhawk daily",
            ".@party accept 1", "accept 1", "quest",
        }, _w.Sent);
        _w.Wait(TimeSpan.FromSeconds(5));                 // the check: Cy hasn't it
        Assert.Equal(".@party ask noble paladin winterhawk daily", _w.Sent[^1]);
        _w.Wait(TimeSpan.FromSeconds(4));
        Assert.Equal(".@party accept 1", _w.Sent[^1]);
        Assert.Empty(_w.Hunts);

        _w.MemberTasks["Cy"] = Holding("Vermin Control", ("giant rats killed", 0, 25), ("Greater Rat defeated", 0, 1));
        _w.Wait(TimeSpan.FromSeconds(5));
        _w.Wait(Poll);
        AssertHunting(Sewer, DeadEnd, SewerBend);
    }

    // A kill counts only for those attacking the monster when it dies (user, 2026-12-06):
    // with the leader's count met and a member's not, the party hunts on, and goes on to the
    // next goal once the member has it.
    [Fact]
    public void APartyRun_HuntsOn_UntilEveryMemberHasTheKills()
    {
        _w.Party = 2;
        _w.MemberTasks["Bo"] = Holding("Vermin Control", ("giant rats killed", 0, 25), ("Greater Rat defeated", 0, 1));
        TakeVerminControl();
        _w.Wait(TimeSpan.FromSeconds(5));
        _w.Wait(Poll);
        AssertHunting(Sewer, DeadEnd, SewerBend);

        _w.MemberTasks["Bo"] = Holding("Vermin Control", ("giant rats killed", 21, 25), ("Greater Rat defeated", 0, 1));
        _w.Feed.Line("giant rats killed: 25 of 25.");
        _w.Wait(Poll);
        _w.Wait(TimeSpan.FromSeconds(5));                 // the check: Bo is short
        _w.Wait(Poll);
        Assert.Equal(2, _w.Hunts.Count);                  // hunting on for Bo
        Assert.Null(_w.Walker.Destination);

        _w.MemberTasks["Bo"] = Holding("Vermin Control", ("giant rats killed", 25, 25), ("Greater Rat defeated", 0, 1));
        _w.Wait(_w.Runner.PartyRecheck);
        _w.Wait(TimeSpan.FromSeconds(5));
        _w.Wait(Poll);
        Assert.Equal(DeadEnd, _w.Walker.Destination);     // on to the Greater Rat
        Assert.Equal(2, _w.HuntsStopped.Count);
    }

    // Past the window, or for a member who gives no answer, the run goes on without them,
    // and the bug report says so.
    [Fact]
    public void APartyRun_GoesOnWithoutAMemberStillShort_AfterTheWindow()
    {
        _w.Party = 3;
        _w.Runner.PartyGoalWindow = TimeSpan.FromSeconds(20);
        _w.MemberTasks["Bo"] = Holding("Vermin Control", ("giant rats killed", 0, 25), ("Greater Rat defeated", 0, 1));
        _w.SilentMembers.Add("Cy");
        TakeVerminControl();
        _w.Wait(TimeSpan.FromSeconds(5));
        _w.Wait(Poll);
        _w.Feed.Line("giant rats killed: 25 of 25.");
        _w.Wait(Poll);
        _w.Wait(TimeSpan.FromSeconds(5));
        _w.Wait(Poll);
        Assert.Equal(2, _w.Hunts.Count);

        _w.Wait(_w.Runner.PartyRecheck);
        _w.Wait(TimeSpan.FromSeconds(5));
        _w.Wait(Poll);

        Assert.Equal(DeadEnd, _w.Walker.Destination);
        Assert.Contains("went on without Bo (giant rats killed)", _w.Runner.Describe());
        Assert.Contains("no @quest task answer from Cy", _w.Runner.Describe());
    }

    [Fact]
    public void APartyRun_WithNoPartyLed_DoesNotStart()
    {
        _w.Rooms.SetLocated(Road);
        _w.Answers(Ledger(null, 5));

        Assert.Equal(QuestRunner.NoPartyToRelayTo, _w.Runner.Start(Daily("Vermin Control"), party: true));
        Assert.Empty(_w.Sent);
        Assert.False(_w.Runner.Active);
    }

    // A party run of Vermin Control up to the leader's ledger showing it taken.
    private void TakeVerminControl()
    {
        _w.Rooms.SetLocated(Road);
        _w.Answers(Ledger(null, 5));
        Assert.Null(_w.Runner.Start(Daily("Vermin Control"), party: true));
        Assert.True(_w.Runner.Party);
        _w.Wait(Poll);
        _w.WalkThere();
        _w.Wait(Poll);
        _w.Answers(Ledger("Vermin Control", 5, ("giant rats killed", 0, 25), ("Greater Rat defeated", 0, 1)));
        _w.Wait(TimeSpan.FromSeconds(4));
        _w.Wait(Poll);
    }

    // Auto-run pressed while the player's loop or Auto-Lair runs stops it and walks to the
    // giver (user, 2026-12-05); an errand isn't the player's to hand over, so the run waits.
    [Fact]
    public void AStart_TakesMovementBackFromThePlayersLoop_ButNotFromAnErrand()
    {
        _w.Rooms.SetLocated(Road);
        _w.Answers(Ledger(null, 5));
        _w.MovementBusy = "Auto-Lair";
        _w.MovementIsThePlayers = true;

        Assert.Null(_w.Runner.Start(Daily("Vermin Control")));
        _w.Wait(Poll);

        Assert.Equal(new[] { "Auto-Lair" }, _w.MovementTaken);
        Assert.Equal(Giver, _w.Walker.Destination);

        _w.Runner.Stop();
        _w.Walker.Stop("test");
        _w.MovementBusy = "an errand (deposit or sell trip)";
        _w.MovementIsThePlayers = false;
        Assert.Null(_w.Runner.Start(Daily("Vermin Control")));
        _w.Wait(Poll);

        Assert.Equal(QuestTaskRunState.Paused, _w.Status.State);
        Assert.Equal("movement belongs to an errand (deposit or sell trip)", Reason);
    }

    // Up to the Greater Rat's call: the daily taken, the 25 rats counted, the walk to the
    // dead end and `call rat`.
    private void RunToTheBossCall()
    {
        _w.Rooms.SetLocated(Road);
        _w.Answers(Ledger(null, 5));
        Assert.Null(_w.Runner.Start(Daily("Vermin Control")));
        _w.Wait(Poll);
        _w.WalkThere();
        _w.Wait(Poll);
        _w.Answers(Ledger("Vermin Control", 5, ("giant rats killed", 0, 25), ("Greater Rat defeated", 0, 1)));
        _w.Wait(TimeSpan.FromSeconds(4));
        _w.Wait(Poll);
        _w.Feed.Line("giant rats killed: 25 of 25. That part of your task is done.");
        _w.Wait(Poll);
        _w.WalkThere();
        _w.Wait(Poll);
        Assert.Equal("call rat", _w.Sent[^1]);
    }

    // The fight over before the run saw the boss in the room, the game's own lines end the
    // task: its count with "That part of your task is done." and the task's "is done"
    // line. The run walks to turn it in with no second call (paradigm-20261204-062632).
    [Fact]
    public void ABossKilledUnseen_IsReadFromTheGamesLines_AndTheRunTurnsIn()
    {
        RunToTheBossCall();
        _w.Sent.Clear();

        _w.Feed.Line("Greater Rat defeated: 1 of 1. That part of your task is done.");
        _w.Feed.Line("Vermin Control is done. Return to Noble Paladin Winterhawk at Silver Street, Western End (1/254) and type TURN IN.");
        _w.Wait(Poll);

        Assert.Equal(Giver, _w.Walker.Destination);
        Assert.DoesNotContain("call rat", _w.Sent);
    }

    // Each counted kill prints its count, so a hunt reads the ledger only after a long
    // spell with none (paradigm-20261204-060526).
    [Fact]
    public void AHunt_ReadsTheLedgerOnlyWhenNoCountHasComeForAWhile()
    {
        _w.Rooms.SetLocated(Road);
        _w.Answers(Ledger(null, 5));
        Assert.Null(_w.Runner.Start(Daily("Vermin Control")));
        _w.Wait(Poll);
        _w.WalkThere();
        _w.Wait(Poll);
        _w.Answers(Ledger("Vermin Control", 5, ("giant rats killed", 0, 25), ("Greater Rat defeated", 0, 1)));
        _w.Wait(TimeSpan.FromSeconds(4));
        _w.Wait(Poll);
        _w.Sent.Clear();

        for (int kill = 1; kill <= 4; kill++)
        {
            _w.Wait(TimeSpan.FromMinutes(2));
            _w.Feed.Line($"giant rats killed: {kill} of 25.");
        }
        Assert.DoesNotContain("quest", _w.Sent);

        _w.Wait(_w.Runner.HuntReadInterval);
        _w.Wait(Poll);
        Assert.Equal(new[] { "quest" }, _w.Sent);
    }

    // A boss whose note names no room (Morukai's sleeping sand dragon, "It sleeps in the
    // Sandy Mountain Cave ... It cannot be called."): the run walks to where most of the
    // records of that name are placed, the cavern (its placed and its woken form), not
    // the nearer road an unrelated record of the name is summoned on, and attacks it with
    // no call.
    [Fact]
    public void ABossTheNotePlacesNowhere_IsFoundWhereTheDataPlacesIt()
    {
        QuestTask weekly = QuestTaskCatalog.Read(_w.Cache).Single().Weekly!;
        string[] underWay =
        {
            "Daily: none.",
            "Weekly: Champion of the Labyrinth, for Noble Paladin Winterhawk.",
            "  minotaur champion defeated: 0 of 1",
            "Daily tasks reset in 5 hours, 17 minutes; weekly tasks in 5 days, 5 hours.",
            "You may finish 5 more daily tasks today.",
        };
        _w.Rooms.SetLocated(Road);
        _w.Answers(underWay);

        Assert.Null(_w.Runner.Start(weekly));
        _w.Wait(Poll);
        _w.Wait(TimeSpan.FromSeconds(4));
        _w.Wait(Poll);
        Assert.Equal(Cavern, _w.Walker.Destination);
        _w.WalkThere();
        _w.Present.Add(MinotaurChampion);
        _w.Wait(Poll);

        Assert.Equal(new[] { "minotaur champion" }, _w.Engaged);
        Assert.DoesNotContain(_w.Sent, s => s.StartsWith("call", StringComparison.Ordinal));
    }

    // The one hunt started: a loop through these rooms, counting giant rats.
    private void AssertHunting(params RoomKey[] rooms)
    {
        QuestRunHunt hunt = Assert.Single(_w.Hunts);
        Assert.Equal(rooms, hunt.Circuit);
        Assert.Equal(new[] { GiantRat }, hunt.Monsters);
    }


    // A run that starts farther from the lairs than a lap reaches still loops through the
    // lairs, laid from the one nearest it, not through the nearest rooms the kills count in
    // (the sewer's drain, which has no lair): Enemy Intelligence's hill giants lie farther
    // from Orthodox's room, and its run passed lairs beside its loop (user, 2026-12-23).
    [Fact]
    public void AHuntFarFromTheLairs_LoopsThroughThem_FromTheNearest()
    {
        _w.Rooms.SetLocated(FarEnd);
        _w.Answers(Ledger("Vermin Control", 4, ("giant rats killed", 0, 25), ("Greater Rat defeated", 0, 1)));

        Assert.Null(_w.Runner.Start(Daily("Vermin Control")));
        _w.Wait(Poll);
        _w.Wait(Poll);

        AssertHunting(Sewer, DeadEnd, SewerBend);
    }


    // Lairs the ways as things stand don't reach, behind a door the walk opens with a key
    // it fetches, are looped through all the same: the Shadow Fist Temple's, behind the
    // sewer door Rhudaur's skeleton key opens (user, 2026-12-23).
    [Fact]
    public void AHuntBehindAKeyedDoor_LoopsThroughItsLairs()
    {
        _w.Rooms.SetLocated(Cellar);
        _w.Answers(Ledger("Vermin Control", 4, ("giant rats killed", 0, 25), ("Greater Rat defeated", 0, 1)));

        Assert.Null(_w.Runner.Start(Daily("Vermin Control")));
        _w.Wait(Poll);
        _w.Wait(Poll);

        AssertHunting(Sewer, DeadEnd, SewerBend);
    }

    // A daily done earlier today and taken again (all five slots may go to one) is done
    // only when a read after this turn-in no longer shows it.
    [Fact]
    public void ARepeatedDaily_IsDoneOnlyWhenAReadAfterItsTurnInDropsIt()
    {
        _w.Answers(Ledger("Vermin Control", 4, ("giant rats killed", 25, 25), ("Greater Rat defeated", 1, 1)));
        _w.Type("quest");
        _w.Tracker.Ledger()!.DoneToday.Add("Vermin Control");

        _w.Runner.Start(Daily("Vermin Control"));
        _w.Wait(Poll);
        Assert.Equal("turn in", _w.Sent[^1]);
        _w.Wait(Poll);
        Assert.Equal(QuestTaskRunState.Running, _w.Status.State);

        _w.Answers(Ledger(null, 3));
        _w.Type("quest");
        _w.Wait(Poll);

        Assert.Equal(QuestTaskRunState.Done, _w.Status.State);
    }

    // A task already under way is carried on: no ask, no accept.
    [Fact]
    public void ATaskUnderWay_IsCarriedOn_WithoutTakingItAgain()
    {
        _w.Answers(Ledger("Smuggler Investigation", 4, ("smugglers' desk searched", 0, 1), ("smugglers' bedding searched", 0, 1)));

        Assert.Null(_w.Runner.Start(Daily("Smuggler Investigation")));
        _w.Wait(Poll);
        Assert.Equal(Office, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Poll);
        Assert.Equal("search desk", _w.Sent[^1]);
        _w.Feed.Line("smugglers' desk searched: 1 of 1.");
        _w.Wait(TimeSpan.FromSeconds(4));
        Assert.Equal(Quarters, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Poll);

        Assert.Equal(new[] { "quest", "search desk", "search bedding" }, _w.Sent);
        Assert.Equal(QuestTaskRunState.Running, _w.Status.State);
    }

    // A command the server doesn't count is typed once in its room: the ledger is read
    // again, and with every room tried the run holds for the player.
    [Fact]
    public void ACommandThatDoesntCount_IsNotRetyped_AndTheRunPausesAfterARead()
    {
        _w.Rooms.SetLocated(Office);
        _w.Answers(Ledger("Smuggler Investigation", 4, ("smugglers' desk searched", 0, 1), ("smugglers' bedding searched", 0, 1)));
        _w.Runner.Start(Daily("Smuggler Investigation"));

        for (int i = 0; i < 6; i++) _w.Wait(Poll);

        Assert.Equal(new[] { "quest", "search desk", "quest" }, _w.Sent);
        Assert.Equal(QuestTaskRunState.Paused, _w.Status.State);
        Assert.Contains("typed in every room", Reason);
    }

    // The ledger behind the game's (five done before the client read them): the giver's
    // refusal of the ask ends the run with its words, and the ledger is read again
    // (user's screenshot, 2026-12-04: the run sat waiting after it).
    [Fact]
    public void AGiversRefusal_EndsTheRun_WithItsWords()
    {
        _w.Answers(Ledger(null, 5));
        _w.Respond["ask noble paladin winterhawk daily"] = () =>
            _w.Feed.Line("Noble Paladin Winterhawk says, \"You have done five tasks today. Come back tomorrow.\"");

        _w.Runner.Start(Daily("Vermin Control"));
        _w.Wait(Poll);

        Assert.Equal(QuestTaskRunState.Failed, _w.Status.State);
        Assert.Contains("You have done five tasks today", Reason);
        Assert.DoesNotContain("accept 1", _w.Sent);
        _w.Answers(AllDoneReply);
        _w.Wait(_w.Tracker.ReadDelay);
        Assert.Equal("quest", _w.Sent[^1]);
        Assert.Equal(0, _w.Tracker.Ledger()!.DailiesLeft);
    }

    // A slot spent or another daily under way: the run ends before it moves.
    [Fact]
    public void NoDailiesLeft_OrAnotherDailyUnderWay_EndsTheRunBeforeItMoves()
    {
        _w.Answers(Ledger(null, 0));
        _w.Runner.Start(Daily("Vermin Control"));
        _w.Wait(Poll);
        Assert.Equal((QuestTaskRunState.Failed, "no dailies are left today"), (_w.Status.State, Reason));

        _w.Answers(Ledger("Road Patrol", 5, ("monsters killed on the Darkwood Forest main road", 3, 25)));
        _w.Runner.Start(Daily("Vermin Control"));
        _w.Wait(Poll);
        Assert.Equal(QuestTaskRunState.Failed, _w.Status.State);
        Assert.StartsWith("Road Patrol is under way", Reason);

        Assert.Null(_w.Walker.Destination);
        Assert.Equal(new[] { "quest", "quest" }, _w.Sent);
    }

    // A goal the directions give the run no way to do pauses it with them; the player
    // does it, Resume reads the ledger again, and the run turns the task in. Here the data
    // places no apple climb.
    [Fact]
    public void AGoalTheRunCantDo_PausesWithTheDirections_AndResumeCarriesOn()
    {
        using QuestTaskWorld w = new(withOrchard: false);
        QuestTask healers = QuestTaskCatalog.Read(w.Cache).Single().Dailies.Single(t => t.Name == "Healer's Supplies");
        w.Answers(Ledger("Healer's Supplies", 4, ("apples carried", 0, 10)));
        w.Runner.Start(healers);
        w.Wait(Poll);

        Assert.Equal(QuestTaskRunState.Paused, w.Status.State);
        Assert.Contains("Buy a wooden ladder", w.Status.Reason);

        w.Answers(Ledger("Healer's Supplies", 4, ("apples carried", 10, 10)));
        w.Runner.Resume();
        w.Wait(Poll);

        Assert.Equal("turn in", w.Sent[^1]);
    }

    private void Apples(int carried) => _w.Answers(Ledger("Healer's Supplies", 4, ("apples carried", carried, 10)));

    // A climb and the read after it: the game prints no count for what is carried, so
    // `quest` is read once the climb's 4 s hold is over.
    private void Climb()
    {
        Assert.Equal("climb apple tree", _w.Sent[^1]);
        _w.Wait(_w.Runner.GatherWait);
        _w.Wait(_w.Tracker.ReadDelay);
        _w.Wait(Poll);
    }

    // Healer's Supplies: the ladder bought on the walk to the nearest tree, apples picked
    // there until a climb gives none, then the next tree, and the turn-in at ten (user's
    // captures, 2026-12-04: a tree gives one apple a climb until it is picked bare, and
    // only `quest` shows the count, with no line at ten).
    [Fact]
    public void AGather_BuysTheLadder_PicksATreeBare_ThenTheNext_AndTurnsIn()
    {
        _w.CertainSources.Add(Ladder);
        Apples(0);
        Assert.Null(_w.Runner.Start(Daily("Healer's Supplies")));
        _w.Wait(Poll);

        Assert.Equal(Orchard, _w.Walker.Destination);
        Assert.Equal(1, Assert.Single(_w.Fetches)[Ladder]);
        _w.Carried[Ladder] = 1;
        _w.WalkThere();
        _w.Wait(Poll);

        Apples(1);
        Climb();
        Climb();
        Assert.Equal(OrchardEdge, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Poll);
        Apples(10);
        Climb();

        Assert.Equal(Giver, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Poll);
        Assert.Equal("turn in", _w.Sent[^1]);
        Assert.Equal(new[] { "quest", "climb apple tree", "quest", "climb apple tree", "quest", "climb apple tree", "quest", "turn in" }, _w.Sent);
    }

    // A tree picked bare stays bare while you stand there and fills again once you leave
    // (user's capture, 2026-12-04: 1/2468 gave nothing for 15 climbs, then apples after a
    // step west and back). So a bare tree sends the run to the nearest other one, and back.
    [Fact]
    public void AGather_StepsFromABareTreeToTheNext_AndBackOnceItIsLeft()
    {
        _w.Carried[Ladder] = 1;
        _w.Rooms.SetLocated(Orchard);
        Apples(0);
        _w.Runner.Start(Daily("Healer's Supplies"));
        _w.Wait(Poll);

        Apples(1);
        Climb();
        Climb();
        Assert.Equal(OrchardEdge, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Poll);
        Climb();
        Assert.Equal(Orchard, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Poll);
        Apples(2);
        Climb();

        Assert.Equal(("climb apple tree", Orchard), (_w.Sent[^1], _w.Rooms.State.CurrentRoom!.Key));
        Assert.Equal(QuestTaskRunState.Running, _w.Status.State);
        Assert.Empty(_w.Fetches);
    }

    // Trees that give nothing as soon as the run reaches them, one after another, mean
    // something else is wrong: the run holds.
    [Fact]
    public void AGather_Holds_WhenTreeAfterTreeGivesNothingOnArrival()
    {
        _w.Carried[Ladder] = 1;
        _w.Rooms.SetLocated(Orchard);
        Apples(0);
        _w.Runner.Start(Daily("Healer's Supplies"));
        _w.Wait(Poll);

        Climb();
        _w.WalkThere();
        _w.Wait(Poll);
        Climb();

        Assert.Equal(QuestTaskRunState.Paused, _w.Status.State);
        Assert.Contains("gave nothing in 2 room(s) in a row", Reason);
        Assert.Equal(2, _w.Sent.Count(c => c == "climb apple tree"));
    }

    // The game never shows the task taken: the run pauses rather than guess.
    [Fact]
    public void AnAcceptTheLedgerNeverShows_PausesTheRun()
    {
        _w.Answers(Ledger(null, 5));
        _w.Runner.Start(Daily("Vermin Control"));
        _w.Wait(Poll);
        _w.Wait(TimeSpan.FromSeconds(4));
        Assert.Equal("accept 1", _w.Sent.Last(c => c != "quest"));

        _w.Wait(_w.Runner.LedgerWait + Poll);

        Assert.Equal(QuestTaskRunState.Paused, _w.Status.State);
        Assert.Contains("after `accept 1`", Reason);
    }

    // The loop engine stopping the hunt, or Auto-combat off, holds the run.
    [Fact]
    public void AHuntThatStops_OrAutoCombatOff_PausesTheRun()
    {
        _w.Answers(Ledger("Vermin Control", 5, ("giant rats killed", 3, 25), ("Greater Rat defeated", 0, 1)));
        _w.AutoCombatOn = false;
        _w.Runner.Start(Daily("Vermin Control"));
        _w.Wait(Poll);
        Assert.Equal(QuestTaskRunState.Paused, _w.Status.State);
        Assert.Contains("Auto-combat", Reason);
        Assert.Empty(_w.Hunts);

        _w.AutoCombatOn = true;
        _w.Runner.Resume();
        _w.Wait(Poll);
        Assert.Single(_w.Hunts);
        _w.Runner.OnHuntEnded("stopped by the user");

        Assert.Equal(QuestTaskRunState.Paused, _w.Status.State);
        Assert.Contains("hunt for giant rats killed stopped", Reason);
        Assert.Equal(new[] { "stopped by the user" }, _w.HuntsStopped);
    }

    // A boss that never comes is called MaxCalls times, then the run holds.
    [Fact]
    public void ABossThatNeverComes_IsCalledAFewTimes_ThenTheRunPauses()
    {
        _w.Rooms.SetLocated(DeadEnd);
        _w.Answers(Ledger("Vermin Control", 5, ("giant rats killed", 25, 25), ("Greater Rat defeated", 0, 1)));
        _w.Runner.Start(Daily("Vermin Control"));

        for (int i = 0; i < 10; i++) _w.Wait(_w.Runner.BossWait);

        Assert.Equal(_w.Runner.MaxCalls, _w.Sent.Count(c => c == "call rat"));
        Assert.Equal(QuestTaskRunState.Paused, _w.Status.State);
        Assert.Contains("nothing came", Reason);
    }

    // Another run holding the character, or a task outside its level band: no start.
    [Fact]
    public void AStart_IsRefused_ForAQuestRunUnderWay_OrTheWrongLevel()
    {
        _w.OtherRun = "a quest run";
        Assert.Equal("a quest run holds the character", _w.Runner.Start(Daily("Vermin Control")));

        _w.OtherRun = null;
        _w.Level = 20;
        Assert.Equal("Vermin Control is for levels 1 to 14", _w.Runner.Start(Daily("Vermin Control")));
        Assert.Empty(_w.Sent);
        Assert.Equal(QuestTaskRunState.Idle, _w.Status.State);
    }

    // ----- A loop the player picked -------------------------------------------------

    // Vermin Control on the player's own loop (user, 2026-12-23): taken as ever, then the
    // loop runs in place of the hunt, the Greater Rat's walk and its call, on from one goal
    // to the next, until the ledger shows every goal done; then it is ended and the task
    // turned in.
    [Fact]
    public void APickedLoop_RunsInPlaceOfTheSteps_UntilEveryGoalIsDone()
    {
        QuestTask vermin = Daily("Vermin Control");
        _w.Tracker.SetLoop(vermin, "rat lap");
        _w.Rooms.SetLocated(Road);
        _w.Answers(Ledger(null, 5));

        Assert.Null(_w.Runner.Start(vermin));
        _w.Wait(Poll);
        _w.WalkThere();
        _w.Wait(Poll);
        _w.Answers(Ledger("Vermin Control", 5, ("giant rats killed", 0, 25), ("Greater Rat defeated", 0, 1)));
        _w.Wait(TimeSpan.FromSeconds(4));
        _w.Wait(Poll);

        QuestRunHunt hunt = Assert.Single(_w.Hunts);
        Assert.Equal("rat lap", hunt.Loop);
        Assert.Null(hunt.Circuit);
        Assert.Contains(GiantRat, hunt.Monsters);
        Assert.Contains("your loop rat lap", _w.Status.Doing, StringComparison.Ordinal);

        // The loop takes the character on through the sewer.
        _w.Rooms.SetLocated(SewerBend);
        _w.Feed.Line("giant rats killed: 25 of 25.");
        _w.Wait(Poll);
        _w.Wait(Poll);
        Assert.Empty(_w.HuntsStopped);
        Assert.Null(_w.Walker.Destination);
        Assert.Single(_w.Hunts);

        _w.Feed.Line("Greater Rat defeated: 1 of 1.");
        _w.Wait(Poll);
        Assert.Single(_w.HuntsStopped);
        Assert.Equal(Giver, _w.Walker.Destination);
        _w.WalkThere();
        _w.Answers(Ledger(null, 4));
        _w.Wait(Poll);
        _w.Wait(Poll);

        Assert.Equal(QuestTaskRunState.Done, _w.Status.State);
        Assert.DoesNotContain("call rat", _w.Sent);
        Assert.Contains("turn in", _w.Sent);
    }

    // A picked loop the loop engine won't start pauses the run with why; unpicked, the run's
    // own steps are back.
    [Fact]
    public void APickedLoopThatWontStart_PausesTheRun_AndUnpickedTheOwnStepsAreBack()
    {
        QuestTask vermin = Daily("Vermin Control");
        _w.Tracker.SetLoop(vermin, "rat lap");
        _w.HuntRefusal = "no loop named 'rat lap' is loaded";
        _w.Answers(Ledger("Vermin Control", 5, ("giant rats killed", 0, 25), ("Greater Rat defeated", 0, 1)));

        Assert.Null(_w.Runner.Start(vermin));
        _w.Wait(Poll);
        _w.Wait(Poll);

        Assert.Equal(QuestTaskRunState.Paused, _w.Status.State);
        Assert.Contains("couldn't start your loop rat lap: no loop named 'rat lap' is loaded", Reason, StringComparison.Ordinal);

        _w.Tracker.SetLoop(vermin, null);
        Assert.Null(_w.Tracker.LoopFor(vermin));
        _w.HuntRefusal = null;
        _w.Runner.Resume();
        _w.Wait(Poll);
        _w.Wait(Poll);
        QuestRunHunt hunt = Assert.Single(_w.Hunts);
        Assert.Null(hunt.Loop);
        Assert.NotNull(hunt.Circuit);
    }
}
