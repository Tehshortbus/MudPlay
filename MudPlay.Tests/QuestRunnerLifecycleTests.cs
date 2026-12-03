using System;
using System.Linq;
using System.Threading.Tasks;
using MudPlay.Game.Map;
using MudPlay.Game.Quests.Runner;
using MudPlay.Models.Profile;
using Xunit;
using static MudPlay.Tests.QuestRunWorld;

namespace MudPlay.Tests;

// A quest run's stops and holds on the real walker (QuestRunWorld): Stop and Pause end
// only the run's own walk, a disconnect holds the run until it is revalidated, a
// character change or a death ends it, survival keeps priority over every command, a
// missing NPC or boss pauses it after a bounded wait, and a kill step engages through the
// combat engine only with auto-combat on and is confirmed by the flag, not the death.
public sealed class QuestRunnerLifecycleTests : IDisposable
{
    private readonly QuestRunWorld _w = new();

    public void Dispose() => _w.Dispose();

    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(2);

    [Fact]
    public async Task Stop_EndsTheRunsOwnWalk()
    {
        await _w.Runner.StartAsync(RingFlag, 0);
        Assert.Equal(Hall, _w.Walker.Destination);

        _w.Runner.Stop();

        Assert.Equal(QuestRunState.Stopped, _w.Status.State);
        Assert.Null(_w.Walker.Destination);
        Assert.Equal(WalkState.Idle, _w.Walker.State);
        Assert.Empty(_w.Sent);
    }

    [Fact]
    public async Task Stop_LeavesAWalkTheRunDidntStart()
    {
        await _w.Runner.StartAsync(RingFlag, 0);
        _w.Runner.Pause();
        Assert.Null(_w.Walker.Destination);
        Assert.True(_w.Walker.WalkTo(Lair));      // the player walks somewhere of their own

        _w.Runner.Stop();

        Assert.Equal(QuestRunState.Stopped, _w.Status.State);
        Assert.Equal(Lair, _w.Walker.Destination);
    }

    [Fact]
    public async Task AnotherEngineTakingTheWalk_PausesTheRunAndLeavesThatWalk()
    {
        await _w.Runner.StartAsync(RingFlag, 0);

        Assert.True(_w.Walker.WalkTo(Lair));      // a walk of someone else's supersedes the run's

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("walk to 1/2 was stopped", _w.Status.Reason);
        Assert.Equal(Lair, _w.Walker.Destination);
    }

    [Fact]
    public async Task Start_IsRefusedWhileMovementBelongsToSomethingElse()
    {
        _w.MovementBusy = "a running loop";

        await _w.Runner.StartAsync(RingFlag, 0);

        Assert.Equal(QuestRunState.Idle, _w.Status.State);
        Assert.Contains("a running loop", _w.Status.Reason);
        Assert.Null(_w.Walker.Destination);
    }

    [Fact]
    public async Task ADoorWhoseKeyNothingYields_PausesTheRun_WithoutAWalk()
    {
        await _w.Runner.StartAsync(VaultFlag, 0);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.StartsWith("can't reach 1/6 for \"open chest\": ", _w.Status.Reason);   // and then the walker's own reason
        Assert.Null(_w.Walker.Destination);
        Assert.Empty(_w.Sent);
        _w.AssertNothingMoreHappens();
    }

    [Fact]
    public async Task ASourceThatExistsButCantBeReached_PausesWithTheWalkersReason_NotNoTrustedSource()
    {
        QuestRunPreview preview = await _w.Runner.PreviewAsync(TollFlag, 0);
        Assert.True(preview.CanStart);            // the way may be opened meanwhile
        Assert.Contains("no route as things stand from 1/1 to 1/6 (Vault Shop): the way needs vault key, which nothing a run can do supplies",
            preview.Unsupported);

        await _w.Runner.StartAsync(TollFlag, 0);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.StartsWith("can't reach Vault Shop (1/6) for vault coin: ", _w.Status.Reason);
        Assert.True(_w.Status.Reason!.Length > "can't reach Vault Shop (1/6) for vault coin: ".Length);
        Assert.DoesNotContain("no trusted source", _w.Status.Reason);
        Assert.Null(_w.Walker.Destination);
        Assert.Empty(_w.Sent);
        _w.AssertNothingMoreHappens();
    }

    [Fact]
    public async Task AWalkTheWalkerRefuses_PausesOnce_SayingWhatTheWalkWasFor()
    {
        int pausesShown = 0;
        _w.Runner.StatusChanged += () => { if (_w.Status.State == QuestRunState.Paused) pausesShown++; };

        await _w.Runner.StartAsync(TombFlag, 0);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("can't reach 1/7 for \"touch sarcophagus\": no path (nothing a walk can take leads there: go in yourself, then Resume)",
            _w.Status.Reason);
        Assert.Equal(1, pausesShown);
        Assert.Single(_w.Log.Snapshot(), e => e.Source == QuestRunner.LogCategory && e.Message.StartsWith("Paused", StringComparison.Ordinal));
        _w.AssertNothingMoreHappens();
    }

    // A condition can make the game refuse moves for a while (`You fumble in confusion!`):
    // the walker gives the walk up after its own retries. The run takes the walk up
    // again a few times, a wait apart, before it pauses with the walker's reason.
    [Fact]
    public async Task AWalkTheWalkerGivesUpPartWay_IsTakenUpAgain_ThenPausesWithTheWalkersReason()
    {
        await _w.Runner.StartAsync(RingFlag, 0);
        Assert.Equal(Hall, _w.Walker.Destination);

        for (int retry = 1; retry <= _w.Runner.MaxWalkRetries; retry++)
        {
            TheGameRefusesEveryMove();
            Assert.Equal(QuestRunState.Running, _w.Status.State);
            Assert.Null(_w.Walker.Destination);
            Assert.Contains($"trying again in 15 s ({retry} of 3)", _w.Status.Action);
            _w.Wait(_w.Runner.WalkRetryWait);
            Assert.Equal(Hall, _w.Walker.Destination);          // walking again, from a fresh read
        }

        TheGameRefusesEveryMove();
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.StartsWith("couldn't reach 1/2 (", _w.Status.Reason);
        Assert.Empty(_w.Sent);
        _w.AssertNothingMoreHappens();
    }

    // Each move the walker sends is refused until it gives the walk up.
    private void TheGameRefusesEveryMove()
    {
        for (int refusals = 0; refusals < 60 && _w.Walker.Destination is not null; refusals++) _w.Tracker.NoteMoveBlocked();
        Assert.Null(_w.Walker.Destination);
    }

    // ----- A walk the walker makes in legs ---------------------------------------------

    // The walker fetches some things a route needs by itself: it walks to the giver or
    // the summoning room first (a side trip), then on. Each leg starts and arrives on
    // its own; the side trip's arrival is not the end of the run's walk.
    [Fact]
    public async Task AWalkersSideTripArriving_IsNotTheEndOfTheRunsWalk()
    {
        _w.Present.Add(Annora);
        await _w.Runner.StartAsync(RingFlag, 0);
        Assert.Equal(Hall, _w.Walker.Destination);

        // As the client's path-item routers do it: a silent leg of the journey standing.
        _w.Walker.WalkTo(Lair, supersedeSilently: true);
        _w.WalkThere();

        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Null(_w.Status.Reason);
        Assert.Equal(Hall, _w.Walker.Journey?.Destination);
        _w.Wait(_w.Runner.WalkIdleWindow + _w.Runner.WalkIdleWindow);   // at the giver, the hand-over taking its time
        Assert.Equal(QuestRunState.Running, _w.Status.State);

        _w.Walker.WalkTo(Hall, supersedeSilently: true);
        _w.WalkThere();

        Assert.Equal(new[] { "ask annora quest" }, _w.Sent);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
    }

    // Stop during a side trip stops the walker: the leg is the run's walk as much as the
    // leg on would be.
    [Fact]
    public async Task Stop_DuringAWalkersSideTrip_StopsThatWalkToo()
    {
        await _w.Runner.StartAsync(RingFlag, 0);
        _w.Walker.WalkTo(Lair, supersedeSilently: true);
        Assert.Equal(Lair, _w.Walker.Destination);

        _w.Runner.Stop();

        Assert.Null(_w.Walker.Destination);
        Assert.Null(_w.Walker.Journey);
        Assert.Equal(QuestRunState.Stopped, _w.Status.State);
    }

    // A side trip can end the whole journey with no event a run could go by (the giver
    // hands nothing over and the router lets the trip go). The walker then stands idle
    // with no journey: after a moment the run takes its walk up again itself.
    [Fact]
    public async Task AWalkTheWalkerLetsGoWithoutAWord_IsTakenUpAgainAfterAMoment()
    {
        await _w.Runner.StartAsync(RingFlag, 0);
        _w.Walker.WalkTo(Lair, supersedeSilently: true);
        _w.WalkThere();
        _w.Walker.EndJourney();

        _w.Wait(Poll);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Null(_w.Walker.Destination);
        for (int tick = 0; tick < 10; tick++) _w.Wait(Poll);          // the idle window
        _w.Wait(_w.Runner.WalkRetryWait);

        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(Hall, _w.Walker.Destination);
        Assert.Contains(_w.Log.Snapshot(), e => e.Message.StartsWith(
            "The walk to 1/2 was given up part-way (the walker let it go without a word): trying again", StringComparison.Ordinal));
    }

    // A sell trip or a flee stops the walk and says it is coming back: the run waits, and
    // goes on when the errand takes the walk up again.
    [Fact]
    public async Task AWalkStoppedForAnErrandThatTakesItUpAgain_IsWaitedFor()
    {
        _w.Present.Add(Annora);
        await _w.Runner.StartAsync(RingFlag, 0);
        Assert.Equal(Hall, _w.Walker.Destination);
        WalkJourney journey = _w.Walker.Journey!;

        _w.MovementBusy = "an errand (deposit or sell trip)";
        _w.Walker.Stop("sell trip", willResume: true);
        for (int tick = 0; tick < 30; tick++) _w.Wait(Poll);          // a minute of errand
        Assert.Equal(QuestRunState.Running, _w.Status.State);

        _w.MovementBusy = null;
        Assert.True(_w.Walker.ResumeJourney(journey));
        _w.WalkThere();

        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(new[] { "ask annora quest" }, _w.Sent);
    }

    // The character is on an errand of the client's when the run comes to walk: it waits
    // for the errand to be over, then walks from wherever that left it.
    [Fact]
    public async Task AWalkThatComesDueDuringAnErrand_WaitsForIt_ThenSetsOff()
    {
        _w.Present.Add(Annora);
        _w.Respond["ask annora quest"] = () =>
        {
            _w.ServerFlags[RingFlag] = 1;
            _w.MovementBusy = "an errand (deposit or sell trip)";    // a sell trip starts as she answers
        };
        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();
        _w.Wait(Settle);

        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Null(_w.Walker.Destination);
        Assert.Equal("waiting: movement belongs to an errand (deposit or sell trip)", _w.Status.Action);

        _w.MovementBusy = null;
        _w.Wait(Poll);
        Assert.Equal(LeverRoom, _w.Walker.Destination);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
    }

    [Fact]
    public async Task MovementThatStaysSomethingElses_PausesTheRunAfterItsWindow()
    {
        _w.Present.Add(Annora);
        _w.Respond["ask annora quest"] = () =>
        {
            _w.ServerFlags[RingFlag] = 1;
            _w.MovementBusy = "Auto-Lair";
        };
        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();
        _w.Wait(Settle);

        for (int tick = 0; tick < 200 && _w.Status.State == QuestRunState.Running; tick++) _w.Wait(Poll);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("movement belongs to Auto-Lair", _w.Status.Reason);
        _w.AssertNothingMoreHappens();
    }

    [Fact]
    public async Task WithTheKeyHeld_TheRunWalksThroughTheDoor()
    {
        _w.Carry("vault key");
        _w.Respond["open chest"] = () => _w.ServerFlags[VaultFlag] = 1;

        await _w.Runner.StartAsync(VaultFlag, 0);
        Assert.Equal(Vault, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(TimeSpan.FromSeconds(1));

        Assert.Equal(new[] { "open chest" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    [Fact]
    public async Task PauseThenResume_ReadsTheFlagAgainBeforeCarryingOn()
    {
        await _w.Runner.StartAsync(RingFlag, 0);
        int reads = _w.Reads;
        _w.Runner.Pause();
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Null(_w.Walker.Destination);

        _w.ServerFlags[RingFlag] = 1;             // the player asked Annora by hand meanwhile
        _w.Runner.Resume();

        Assert.Equal(reads + 1, _w.Reads);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(LeverRoom, _w.Walker.Destination);
    }

    [Fact]
    public async Task AStartWhoseFirstReadIsUnknown_DisclosesOnTheResumesRead()
    {
        _w.ServerFlags[RingFlag] = 2;
        _w.Respond["buy silver ring"] = () => _w.Carry("silver ring");
        _w.ReadsUnknown = true;
        await _w.Runner.StartAsync(RingFlag, 0);
        Assert.Equal(QuestRunState.Paused, _w.Status.State);

        _w.ReadsUnknown = false;
        _w.Runner.Resume();
        Assert.Equal(RingShop, _w.Walker.Destination);
        _w.WalkThere();

        Assert.Equal(new[] { "buy silver ring" }, _w.Sent);   // the buy was disclosed on the Resume's read
        Assert.Equal(Hall, _w.Walker.Destination);
    }

    [Fact]
    public async Task ADisconnect_HoldsTheRun_UntilItIsRevalidatedAndResumed()
    {
        await _w.Runner.StartAsync(RingFlag, 0);

        _w.Runner.OnDisconnected();
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("disconnected", _w.Status.Reason);
        Assert.Null(_w.Walker.Destination);

        _w.Reconnect();                           // the reconnect sets the flag data aside
        _w.Runner.Resume();
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("revalidate", _w.Status.Reason);
        Assert.Null(_w.Walker.Destination);

        _w.Runner.RevalidateAfterReconnect();
        Assert.Contains("revalidated", _w.Status.Reason);
        Assert.Equal(QuestRunState.Paused, _w.Status.State);   // still the player's call

        _w.Runner.Resume();
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(Hall, _w.Walker.Destination);
    }

    [Fact]
    public async Task AFlagDataResetMidRun_IsTreatedAsADisconnect()
    {
        _w.Present.Add(Annora);
        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();
        _w.Reconnect();                           // a session reset the run wasn't told of

        _w.Wait(Settle);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("revalidate", _w.Status.Reason);
    }

    [Fact]
    public async Task RevalidateAfterReconnect_UnderAnotherCharacter_StopsTheRun()
    {
        await _w.Runner.StartAsync(RingFlag, 0);
        _w.Runner.OnDisconnected();
        _w.Identity = "Test BBS/Realm/Someone Else";

        _w.Runner.RevalidateAfterReconnect();

        Assert.Equal(QuestRunState.Stopped, _w.Status.State);
        Assert.Contains("character or realm changed", _w.Status.Reason);
    }

    [Fact]
    public async Task ACharacterChange_StopsTheRun()
    {
        await _w.Runner.StartAsync(RingFlag, 0);

        _w.Identity = "Test BBS/Realm/Someone Else";
        _w.Runner.OnIdentityChanged();

        Assert.Equal(QuestRunState.Stopped, _w.Status.State);
        Assert.Null(_w.Walker.Destination);
    }

    [Fact]
    public async Task TheSameCharacterLoadedAgain_IsNoChange()
    {
        await _w.Runner.StartAsync(RingFlag, 0);

        _w.Runner.OnIdentityChanged();             // a reconnect reloads the same profile

        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(Hall, _w.Walker.Destination);
    }

    [Fact]
    public async Task ADeath_StopsTheRun()
    {
        await _w.Runner.StartAsync(RingFlag, 0);

        _w.Runner.OnPlayerDied();                 // mid-walk

        Assert.Equal(QuestRunState.Stopped, _w.Status.State);
        Assert.Contains("died", _w.Status.Reason);
        Assert.Null(_w.Walker.Destination);
        Assert.Equal(0, _w.Runner.KeepCountFor(Ring));
        _w.AssertNothingMoreHappens();
    }

    [Fact]
    public async Task AStopWhileAConfirmingReadIsOut_LeavesNothingArmed_AndTheLateAnswerIsDropped()
    {
        _w.Present.Add(Annora);
        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();
        _w.HoldReads = true;
        _w.Wait(Settle);
        Assert.Equal(1, _w.HeldReads);
        Assert.Equal(QuestRunPhase.Confirming, _w.Status.Phase);

        _w.Runner.Stop();
        _w.ServerFlags[RingFlag] = 1;             // the server did take the ask

        Assert.Equal(QuestRunState.Stopped, _w.Status.State);
        Assert.Single(_w.Sent);
        _w.AssertNothingMoreHappens();
    }

    [Fact]
    public async Task AStopWhileAKillStepsReadIsOut_LeavesNothingArmed()
    {
        await _w.Runner.StartAsync(RatFlag, 0);
        _w.HoldReads = true;
        _w.WalkThere();                           // the rat king isn't here: the flag is read
        Assert.Equal(1, _w.HeldReads);

        _w.Runner.Stop();
        _w.Wait(_w.Runner.PresenceWindow + Poll + Poll);

        Assert.Equal(QuestRunState.Stopped, _w.Status.State);
        Assert.Empty(_w.Engaged);
        _w.AssertNothingMoreHappens();
    }

    [Fact]
    public async Task ADisconnectWhileAReadIsOut_HoldsTheRun_AndTheReadDoesNotCarryItOn()
    {
        _w.Present.Add(Annora);
        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();
        _w.HoldReads = true;
        _w.Wait(Settle);

        _w.Runner.OnDisconnected();
        _w.ServerFlags[RingFlag] = 1;

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.True(_w.Runner.NeedsRevalidation);
        Assert.Null(_w.Walker.Destination);
        _w.AssertNothingMoreHappens();
    }

    [Fact]
    public async Task ARevalidationReadCutShortByStop_LeavesTheRunStopped()
    {
        await _w.Runner.StartAsync(RingFlag, 0);
        _w.Runner.OnDisconnected();
        _w.Reconnect();
        _w.HoldReads = true;
        _w.Runner.RevalidateAfterReconnect();
        Assert.Equal(1, _w.HeldReads);

        _w.Runner.Stop();

        Assert.Equal(QuestRunState.Stopped, _w.Status.State);
        _w.AssertNothingMoreHappens();
    }

    [Fact]
    public async Task NothingIsSentWhileTheCharacterIsBusyStayingAlive()
    {
        _w.Present.Add(Annora);
        await _w.Runner.StartAsync(RingFlag, 0);
        _w.SurvivalBusy = "in combat";
        _w.WalkThere();

        _w.Wait(TimeSpan.FromSeconds(30));
        Assert.Empty(_w.Sent);
        Assert.Equal("waiting: in combat", _w.Status.Action);

        _w.SurvivalBusy = null;
        _w.Wait(Poll);
        Assert.Equal(new[] { "ask annora quest" }, _w.Sent);
    }

    [Fact]
    public async Task SurvivalThatNeverEnds_PausesTheRunAfterItsWindow()
    {
        _w.Present.Add(Annora);
        await _w.Runner.StartAsync(RingFlag, 0);
        _w.SurvivalBusy = "resting";
        _w.WalkThere();

        _w.Wait(_w.Runner.SurvivalWindow + Poll + Poll);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("still busy (resting)", _w.Status.Reason);
        _w.AssertNothingMoreHappens();
    }

    [Fact]
    public async Task AMissingNpc_PausesAfterTheWait_WithoutPollingOn()
    {
        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();                           // Annora isn't in the hall

        _w.Wait(_w.Runner.PresenceWindow + Poll + Poll);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("Annora isn't here", _w.Status.Reason);
        Assert.Empty(_w.Sent);
        _w.AssertNothingMoreHappens();
    }

    [Fact]
    public async Task AKillStep_WithAutoCombatOff_PausesSayingSo()
    {
        _w.AutoCombatOn = false;
        _w.Present.Add(RatKing);
        await _w.Runner.StartAsync(RatFlag, 0);
        Assert.Equal(Lair, _w.Walker.Destination);

        _w.WalkThere();

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("Auto-combat is off", _w.Status.Reason);
        Assert.Empty(_w.Engaged);
    }

    [Fact]
    public async Task AKillStep_EngagesOnce_AndOnlyTheFlagConfirmsIt()
    {
        _w.Present.Add(RatKing);
        await _w.Runner.StartAsync(RatFlag, 0);
        _w.WalkThere();
        Assert.Equal(new[] { "rat king" }, _w.Engaged);

        _w.Wait(Poll);                            // still fighting
        Assert.Single(_w.Engaged);
        Assert.Equal(QuestRunState.Running, _w.Status.State);

        _w.Present.Remove(RatKing);               // it died; this character got the credit
        _w.ServerFlags[RatFlag] = 1;
        _w.Wait(Poll);
        _w.Wait(Settle);

        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Single(_w.Engaged);
        Assert.Empty(_w.Sent);
    }

    [Fact]
    public async Task AnEngineKillHook_IsFoughtWhereTheMonsterIsPlaced_AndConfirmedByTheFlag()
    {
        _w.Present.Add(GhoulLord);
        await _w.Runner.StartAsync(GhoulFlag, 0);
        Assert.Equal(LeverRoom, _w.Walker.Destination);
        _w.WalkThere();
        Assert.Equal(new[] { "ghoul lord" }, _w.Engaged);

        _w.Present.Remove(GhoulLord);
        _w.ServerFlags[GhoulFlag] = 1;
        _w.Wait(Poll);
        _w.Wait(Settle);

        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    [Fact]
    public async Task AKillStep_WhoseMonsterAttacksOnSight_IsWatched_NotWaitedOut()
    {
        _w.Present.Add(RatKing);
        await _w.Runner.StartAsync(RatFlag, 0);
        _w.Fighting = true;                       // it jumps the character as the walk arrives
        _w.SurvivalBusy = "in combat";
        _w.WalkThere();
        Assert.Empty(_w.Engaged);                 // the engine already has the fight
        Assert.Equal("fighting rat king", _w.Status.Action);

        _w.Present.Remove(RatKing);
        _w.Fighting = false;
        _w.SurvivalBusy = null;
        _w.ServerFlags[RatFlag] = 1;
        _w.Wait(Poll);
        _w.Wait(Settle);

        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Empty(_w.Engaged);
    }

    [Fact]
    public async Task AKillStep_WhoseMonsterDiedOnTheWayIn_IsConfirmedWithoutAPause()
    {
        await _w.Runner.StartAsync(RatFlag, 0);
        _w.ServerFlags[RatFlag] = 1;              // killed in the doorway, this character credited

        _w.WalkThere();

        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Empty(_w.Engaged);
    }

    [Fact]
    public async Task AKillStep_WhoseMonsterIsAbsent_ReadsTheFlagAgain_ThenPauses()
    {
        await _w.Runner.StartAsync(RatFlag, 0);
        _w.WalkThere();
        int reads = _w.Reads;                     // the read at Start and the one on arrival

        _w.Wait(_w.Runner.PresenceWindow + Poll + Poll);

        Assert.Equal(reads + 1, _w.Reads);        // and one more before the pause
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("rat king isn't here", _w.Status.Reason);
        Assert.Empty(_w.Engaged);
    }

    [Fact]
    public async Task AFightLeftWithoutTheKill_PausesSayingSo()
    {
        _w.Present.Add(RatKing);
        await _w.Runner.StartAsync(RatFlag, 0);
        _w.WalkThere();
        _w.Present.Remove(RatKing);               // the character fled the room
        _w.Wait(Poll);
        _w.Present.Add(RatKing);                  // back, and it is still there
        _w.Wait(Settle);
        Assert.Equal(2, _w.Engaged.Count);
        _w.Present.Remove(RatKing);               // fled again
        _w.Wait(Poll);
        _w.Wait(Settle);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("the fight with rat king was left 2 time(s) without the kill counting", _w.Status.Reason);
    }

    [Fact]
    public async Task AListedMonsterNothingFights_WithTheFlagMoved_IsConfirmedWithinTheSettle_NotAfterTheFightWindow()
    {
        _w.Present.Add(RatKing);
        await _w.Runner.StartAsync(RatFlag, 0);
        _w.WalkThere();
        Assert.Single(_w.Engaged);
        _w.ServerFlags[RatFlag] = 1;              // the kill counted; a stale roster still lists it

        for (int i = 0; i < 5; i++) _w.Wait(Poll);   // ten seconds, a poll at a time

        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Single(_w.Engaged);
    }

    [Fact]
    public async Task AListedMonsterNothingFights_WithTheFlagUnmoved_EngagesOnceMore_ThenPausesSayingSo()
    {
        _w.Present.Add(RatKing);
        await _w.Runner.StartAsync(RatFlag, 0);
        _w.WalkThere();

        for (int i = 0; i < 15; i++) _w.Wait(Poll);  // thirty seconds, well inside the five-minute FightWindow

        Assert.Equal(2, _w.Engaged.Count);
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("the fight with rat king was left 2 time(s) without the kill counting", _w.Status.Reason);
    }

    [Fact]
    public async Task AFightTheEngineReallyHas_IsNotCutShortByTheSettle()
    {
        _w.Present.Add(RatKing);
        await _w.Runner.StartAsync(RatFlag, 0);
        _w.Fighting = true;
        _w.SurvivalBusy = "in combat";
        _w.WalkThere();
        int reads = _w.Reads;

        for (int i = 0; i < 30; i++) _w.Wait(Poll);  // a minute-long fight, a poll at a time

        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(reads, _w.Reads);            // no read cut it short
        Assert.Empty(_w.Engaged);

        _w.Present.Remove(RatKing);
        _w.Fighting = false;
        _w.SurvivalBusy = null;
        _w.ServerFlags[RatFlag] = 1;
        _w.Wait(Poll);
        _w.Wait(Settle);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    [Fact]
    public async Task AKillWithoutCredit_IsNotTakenForProgress_AndAnAbsentBossPauses()
    {
        _w.Present.Add(RatKing);
        await _w.Runner.StartAsync(RatFlag, 0);
        _w.WalkThere();

        _w.Present.Remove(RatKing);               // died, but the flag didn't move
        _w.Wait(Poll);
        _w.Wait(Settle);
        Assert.Equal(QuestRunState.Running, _w.Status.State);

        _w.Wait(_w.Runner.PresenceWindow + Poll + Poll);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("rat king isn't here", _w.Status.Reason);
        Assert.Single(_w.Engaged);
    }

    // The Markus shape: at flag value 1 his death hands over the head and the box, which
    // `present proof` then takes.
    private void ServerPlaysMarkus()
    {
        _w.ServerFlags[MarkusFlag] = 1;
        _w.Present.Add(Markus);
        _w.Respond["present proof"] = () =>
        {
            _w.Carry();
            _w.ServerFlags[MarkusFlag] = 2;
        };
    }

    [Fact]
    public async Task AKillForItems_IsFought_AndAFreshPackConfirmsThem_ThenTheyAreHandedIn()
    {
        ServerPlaysMarkus();
        await _w.Runner.StartAsync(MarkusFlag, 0);
        Assert.Equal(Quarters, _w.Walker.Destination);
        _w.WalkThere();
        Assert.Equal(new[] { "Commander Markus" }, _w.Engaged);

        _w.Present.Remove(Markus);                // he died
        _w.Wait(Poll);
        _w.Wait(Settle);
        Assert.Equal(1, _w.InventoryRefreshes);   // the pack, not the flag, says what the death gave
        _w.Carry("severed head", "locked box");

        Assert.Equal(Square, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Settle);

        Assert.Equal(new[] { "present proof" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Single(_w.Engaged);
    }

    [Fact]
    public async Task AKillThatHandsNothingOver_IsFoughtTwice_ThenPausesSayingSo()
    {
        ServerPlaysMarkus();
        await _w.Runner.StartAsync(MarkusFlag, 0);
        _w.WalkThere();
        for (int fight = 1; fight <= 2; fight++)
        {
            Assert.Equal(fight, _w.Engaged.Count);
            _w.Present.Remove(Markus);            // dead, but the line didn't run for this character
            _w.Wait(Poll);
            _w.Wait(Settle);
            _w.Present.Add(Markus);               // back for the next try
            _w.Carry();
        }

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("2 fight(s) for severed head ended without it in the pack (not credited with the kill, "
            + "or the death's line didn't run for this character)", _w.Status.Reason);
        Assert.Equal(2, _w.Engaged.Count);
        Assert.Empty(_w.Sent);
        _w.AssertNothingMoreHappens();
    }

    // The combat engine can kill the monster as the character walks into its room, before
    // the fight is the run's to start: nobody is there and what the death handed over is
    // in the pack, unannounced (a client whose pack the server doesn't send). A fresh pack
    // is read at once, before the run waits for him or calls him missing.
    [Fact]
    public async Task AKillForItemsThatHappenedOnTheWayIn_IsSeenInAFreshPack_AndTheRunGoesOn()
    {
        ServerPlaysMarkus();
        _w.Present.Remove(Markus);
        await _w.Runner.StartAsync(MarkusFlag, 0);
        _w.WalkThere();
        Assert.Equal(1, _w.InventoryRefreshes);
        _w.Carry("severed head", "locked box");

        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(Square, _w.Walker.Destination);
        Assert.Empty(_w.Engaged);
    }

    // The same kill where the server sends the pack as it changes (Anomaly's item
    // package): the head and the box are in the pack the client holds before the walk
    // into his room is over for the run. His line stops at a head already carried, and
    // that is no reason the run can't have the head it is carrying: the fetch is over.
    [Fact]
    public async Task AKillForItemsWhoseItemsAreInThePackBeforeTheWalkIsOver_IsNoPause_AndTheRunGoesOn()
    {
        ServerPlaysMarkus();
        await _w.Runner.StartAsync(MarkusFlag, 0);
        Assert.Equal(Quarters, _w.Walker.Destination);

        _w.Carry("severed head", "locked box");               // he died to the combat engine as the character walked in

        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Null(_w.Status.Reason);
        Assert.Contains(_w.Log.Snapshot(), e => e.Message
            == "Got severed head: commander markus died before the fight was the run's to start, and severed head is in the pack.");
        Assert.Equal(new[] { "present proof" }, _w.Sent);
        Assert.Empty(_w.Engaged);
        _w.Wait(Settle);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    [Fact]
    public async Task AKillForItemsWhoseMonsterIsGone_WithNothingInTheFreshPack_PausesSayingSo()
    {
        ServerPlaysMarkus();
        _w.Present.Remove(Markus);
        await _w.Runner.StartAsync(MarkusFlag, 0);
        _w.WalkThere();
        Assert.Equal(1, _w.InventoryRefreshes);
        _w.Carry();
        // He doesn't show: the wait runs out a poll at a time, and a fresh `i` is asked for once more.
        for (int polls = 0; polls < 20 && _w.InventoryRefreshes == 1; polls++) _w.Wait(Poll);
        Assert.Equal(2, _w.InventoryRefreshes);
        _w.Carry();

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("isn't here (not spawned yet, or killed by someone else)", _w.Status.Reason);
        Assert.Empty(_w.Engaged);
        _w.AssertNothingMoreHappens();
    }

    [Fact]
    public async Task AKillACarriedItemWouldStop_PausesBeforeAnyFight()
    {
        ServerPlaysMarkus();
        _w.Carry("severed head");

        await _w.Runner.StartAsync(MarkusFlag, 0);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("only to a character not carrying severed head", _w.Status.Reason);
        Assert.Null(_w.Walker.Destination);
        Assert.Empty(_w.Engaged);
    }

    // The scratch runs stood at Commander Markus on an attack the game had refused: he is
    // lawful good and the character's evil warnings were on. A run does the quest for the
    // player, that fight included (user, 2026-12-02): it switches the warnings off, asks
    // for the same fight again, and switches them back on once the fight is over. The
    // refusal spends no try.
    [Fact]
    public async Task AnAttackRefusedForEvilWarnings_SwitchesThemOff_FightsAgain_AndSwitchesThemBackOnAfterTheKill()
    {
        ServerPlaysMarkus();
        await _w.Runner.StartAsync(MarkusFlag, 0);
        _w.WalkThere();
        Assert.Equal(new[] { "Commander Markus" }, _w.Engaged);

        _w.Line("To do this action, you must turn off your evil warnings.");
        Assert.Equal(new[] { "set warning off" }, _w.Sent);
        Assert.Single(_w.Engaged);                // the attack waits for the game's answer
        _w.Wait(Settle);
        Assert.Equal(2, _w.Engaged.Count);
        Assert.Equal(QuestRunState.Running, _w.Status.State);

        _w.Kill(Markus);
        _w.Wait(Poll);
        Assert.Equal(new[] { "set warning off", "set warning on" }, _w.Sent);
        _w.Wait(Settle);
        _w.Carry("severed head", "locked box");
        _w.WalkThere();
        _w.Wait(Settle);

        Assert.Equal(new[] { "set warning off", "set warning on", "present proof" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Equal(2, _w.Engaged.Count);
    }

    // The head and the box can reach the pack before the run's watch sees the fight over
    // (the live run's order): the run goes on at once, and the warnings still go back on.
    [Fact]
    public async Task TheKillsItemsArrivingBeforeTheFightIsSeenOver_StillSwitchTheWarningsBackOn()
    {
        ServerPlaysMarkus();
        await _w.Runner.StartAsync(MarkusFlag, 0);
        _w.WalkThere();
        _w.Line("To do this action, you must turn off your evil warnings.");
        _w.Wait(Settle);

        _w.Carry("severed head", "locked box");   // the death's line handed them over

        Assert.Equal(new[] { "set warning off", "set warning on" }, _w.Sent);
        Assert.Equal(Square, _w.Walker.Destination);
    }

    // An attack still refused with the warnings off is not asked for a third time, and the
    // warnings are not left off behind the pause.
    [Fact]
    public async Task AnAttackStillRefusedWithTheWarningsOff_Pauses_AndTheWarningsGoBackOn()
    {
        ServerPlaysMarkus();
        await _w.Runner.StartAsync(MarkusFlag, 0);
        _w.WalkThere();
        _w.Line("To do this action, you must turn off your evil warnings.");
        _w.Wait(Settle);

        _w.Line("To do this action, you must turn off your evil warnings.");

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("the game still refuses the attack on Commander Markus after `set warning off`: "
            + "\"To do this action, you must turn off your evil warnings.\"", _w.Status.Reason);
        Assert.Equal(new[] { "set warning off", "set warning on" }, _w.Sent);
        Assert.Equal(2, _w.Engaged.Count);
        _w.AssertNothingMoreHappens();
    }

    // Too far to the evil side, or lawful: no setting of the character's changes that.
    [Fact]
    public async Task AnAttackRefusedForAReasonNoSettingChanges_PausesWithTheGamesLine_AndSendsNothing()
    {
        ServerPlaysMarkus();
        await _w.Runner.StartAsync(MarkusFlag, 0);
        _w.WalkThere();

        _w.Line("You have progressed too far to the evil side to do this action.");

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("the game refused the attack on Commander Markus: "
            + "\"You have progressed too far to the evil side to do this action.\"", _w.Status.Reason);
        Assert.Empty(_w.Sent);
        Assert.Single(_w.Engaged);
        _w.AssertNothingMoreHappens();
    }

    // The connection drops with the warnings off: nothing is typed into a dead connection,
    // and they are switched back on when the run next ends a fight.
    [Fact]
    public async Task WarningsOffWhenTheConnectionDrops_AreSwitchedBackOnAfterTheResumedFight()
    {
        ServerPlaysMarkus();
        await _w.Runner.StartAsync(MarkusFlag, 0);
        _w.WalkThere();
        _w.Line("To do this action, you must turn off your evil warnings.");
        _w.Wait(Settle);

        _w.Runner.OnDisconnected();
        Assert.Equal(new[] { "set warning off" }, _w.Sent);
        Assert.Contains("evil warnings switched off by this run", _w.Runner.Describe());

        _w.Reconnect();
        _w.Runner.RevalidateAfterReconnect();
        _w.Runner.Resume();
        Assert.Equal(3, _w.Engaged.Count);        // they are still off: the game takes the attack
        _w.Kill(Markus);
        _w.Wait(Poll);

        Assert.Equal(new[] { "set warning off", "set warning on" }, _w.Sent);
        Assert.DoesNotContain("evil warnings switched off", _w.Runner.Describe());
    }

    [Fact]
    public async Task ARoomOnlyASysGotoReaches_IsReachedByTheWalkersJump()
    {
        _w.SysGotos.Add(new SysopGotoLocation { Name = "tomb", Map = 1, Room = 7 });
        _w.Respond["touch sarcophagus"] = () => _w.ServerFlags[TombFlag] = 1;

        await _w.Runner.StartAsync(TombFlag, 0);
        Assert.Equal(new[] { "tomb" }, _w.SysGotosFired);
        _w.Land(Tomb);
        _w.Wait(Settle);

        Assert.Equal(new[] { "touch sarcophagus" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // One fight for the key: the dark monk dies, the run looks at the floor, and the
    // test answers with the survey the game would print (a drop, or none).
    private void KillTheMonk(bool dropsTheKey)
    {
        _w.Kill(DarkMonk);
        _w.Respond["look"] = () => { if (dropsTheKey) _w.Line("You notice black serpent key here."); };
        _w.Wait(Poll);                            // the fight is over: the run looks
        _w.Wait(Settle);                          // and reads the floor, then the pack
    }

    [Fact]
    public async Task ADoorKeyOnlyMonstersDrop_IsHunted_PickedUpOffTheFloor_ThenTheRunGoesThroughTheDoor()
    {
        _w.Present.Add(DarkMonk);
        _w.Respond["get black serpent key"] = () => _w.Carry("black serpent key");
        _w.Respond["read ledger"] = () => _w.ServerFlags[LedgerFlag] = 1;

        await _w.Runner.StartAsync(LedgerFlag, 0);
        Assert.Equal(MonkCells, _w.Walker.Destination);   // the lair nearest the door, on this side of it
        _w.WalkThere();
        Assert.Equal(new[] { "dark monk" }, _w.Engaged);

        KillTheMonk(dropsTheKey: false);
        Assert.Equal(1, _w.InventoryRefreshes);
        _w.Carry();                               // the fresh `i`: no key
        Assert.Equal(QuestRunState.Running, _w.Status.State);

        _w.Present.Add(DarkMonk);                 // another one comes while the run looks round
        _w.Wait(Poll);
        Assert.Equal(2, _w.Engaged.Count);
        KillTheMonk(dropsTheKey: true);

        Assert.Equal(new[] { "look", "look", "get black serpent key" }, _w.Sent);
        Assert.Equal(Study, _w.Walker.Destination);       // through the door now
        Assert.Equal(1, _w.Runner.KeepCountFor(SerpentKey));
        _w.WalkThere();
        _w.Wait(Settle);

        Assert.Equal("read ledger", _w.Sent[^1]);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Contains(_w.Log.Snapshot(), e => e.Message == "black serpent key is carried after 2 kill(s) — on to 1/10 for \"read ledger\".");
    }

    // The player's own run stood 30 seconds in each of four road rooms the dark monk only
    // wanders into. A lair fills as the character walks in, so one with no dropper in it is
    // left after a look for the next lair, and a room that is no lair is never walked to.
    [Fact]
    public async Task AnEmptyLair_IsLeftAfterALook_ForTheNextLair_WhereADropperIsFought()
    {
        await _w.Runner.StartAsync(LedgerFlag, 0);
        Assert.Equal(MonkCells, _w.Walker.Destination);   // not the Gatehouse, which is nearer and no lair
        _w.WalkThere();
        DateTimeOffset arrived = _w.Now;

        _w.Wait(Poll);

        Assert.Equal(MonkYard, _w.Walker.Destination);
        Assert.Equal(TimeSpan.FromSeconds(2), _w.Now - arrived);
        Assert.Empty(_w.Engaged);

        _w.Present.Add(DarkMonk);
        _w.WalkThere();
        Assert.Equal(new[] { "dark monk" }, _w.Engaged);

        KillTheMonk(dropsTheKey: false);
        _w.Carry();
        _w.Wait(Poll);                            // nothing more in the Monk Yard
        Assert.Equal(BellTower, _w.Walker.Destination);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
    }

    // With every lair of the ground looked at, the run stays where it is until the first
    // of them can have filled again (the server's own word for the lair when it gave one),
    // and only then walks back to it.
    [Fact]
    public async Task WithEveryLairLookedAt_TheHuntWaitsForTheFirstToFillAgain_ThenGoesBackToIt()
    {
        await _w.Runner.StartAsync(LedgerFlag, 0);
        _w.LairReady[MonkCells] = _w.Now + TimeSpan.FromSeconds(60);
        foreach (RoomKey lair in new[] { MonkCells, MonkYard, BellTower })
        {
            Assert.Equal(lair, _w.Walker.Destination);
            _w.WalkThere();
            _w.Wait(Poll);
        }

        Assert.Null(_w.Walker.Destination);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.StartsWith("waiting for a lair to fill again (1/11 in 54 s", _w.Status.Action);

        _w.Wait(TimeSpan.FromSeconds(53));
        Assert.Null(_w.Walker.Destination);
        _w.Wait(TimeSpan.FromSeconds(1));

        Assert.Equal(MonkCells, _w.Walker.Destination);
        Assert.Empty(_w.Sent);
        Assert.Empty(_w.Engaged);
    }

    // A dropper dies to the combat engine on the walk to the ground as readily as in a
    // lair: the key is picked up where the floor shows it, a whole `i` makes sure of it,
    // and the run drops the walk it no longer needs and goes straight through the door.
    [Fact]
    public async Task AKeyOnTheFloorOnTheWalkToTheGround_IsPickedUp_AndTheRunGoesStraightToTheDoor()
    {
        _w.Respond["get black serpent key"] = () => _w.Carry("black serpent key");
        _w.Respond["read ledger"] = () => _w.ServerFlags[LedgerFlag] = 1;
        await _w.Runner.StartAsync(LedgerFlag, 0);
        Assert.Equal(MonkCells, _w.Walker.Destination);

        _w.Arrive(Gatehouse);
        _w.Line("You notice black serpent key here.");

        Assert.Equal(new[] { "get black serpent key" }, _w.Sent);
        Assert.Equal(Study, _w.Walker.Destination);
        Assert.Empty(_w.Engaged);
        Assert.Contains(_w.Log.Snapshot(), e => e.Message == "black serpent key is carried before the hunt's first kill — on to 1/10 for \"read ledger\".");
        _w.Arrive(MonkCells);                     // the step that was already on its way lands
        _w.WalkThere();
        _w.Wait(Settle);

        Assert.Equal("read ledger", _w.Sent[^1]);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // A dropper the engine leaves alone once its own fight is over is pointed at, once;
    // one it still won't fight is no kill and no reason to stand in the lair.
    [Fact]
    public async Task ADropperNothingFights_IsEngagedOnce_ThenItsLairIsLeft()
    {
        _w.Present.Add(DarkMonk);
        _w.Fighting = true;                       // the engine has a fight here already: the run watches
        await _w.Runner.StartAsync(LedgerFlag, 0);
        _w.WalkThere();
        Assert.Empty(_w.Engaged);

        _w.Fighting = false;                      // that fight is over and the monk still stands
        for (int i = 0; i < 4; i++) _w.Wait(Poll);
        Assert.Equal(new[] { "dark monk" }, _w.Engaged);

        for (int i = 0; i < 4; i++) _w.Wait(Poll);

        Assert.Equal(MonkYard, _w.Walker.Destination);
        Assert.Single(_w.Engaged);
        Assert.DoesNotContain("look", _w.Sent);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
    }

    [Fact]
    public async Task AKeyHunt_EndsAtItsKillBound_WithAPauseSayingWhatNext()
    {
        _w.Runner.MaxKeyHuntKills = 2;
        _w.Present.Add(DarkMonk);
        await _w.Runner.StartAsync(LedgerFlag, 0);
        _w.WalkThere();
        KillTheMonk(dropsTheKey: false);
        _w.Present.Add(DarkMonk);
        _w.Carry();
        KillTheMonk(dropsTheKey: false);
        _w.Carry();
        Assert.Equal(QuestRunState.Running, _w.Status.State);   // the last kill's drop gets its look first
        _w.Wait(_w.Runner.ItemWindow);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("2 kill(s) of dark monk brought no black serpent key (20% a kill): Resume to hunt up to 2 more, "
            + "or bring the key yourself and Resume", _w.Status.Reason);
        Assert.Equal(2, _w.Engaged.Count);
        Assert.DoesNotContain("read ledger", _w.Sent);
        _w.AssertNothingMoreHappens();
    }

    // The player's own combat engine kills a dropper as the character walks into its lair,
    // before the hunt's look round can name it. Those are the hunt's kills all the same: a
    // scratch run killed nine dark monks that way with the count still at 0, so the bound
    // on kills bound nothing.
    [Fact]
    public async Task DroppersTheEngineKillsBeforeTheHuntLooks_CountTowardItsKillBound()
    {
        _w.Runner.MaxKeyHuntKills = 2;
        await _w.Runner.StartAsync(LedgerFlag, 0);
        foreach (RoomKey lair in new[] { MonkCells, MonkYard })
        {
            Assert.Equal(lair, _w.Walker.Destination);
            _w.WalkThere();
            _w.Kill(DarkMonk);                    // dead before the hunt has looked round
            _w.Wait(Poll);
        }
        _w.Wait(_w.Runner.ItemWindow);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.StartsWith("2 kill(s) of dark monk brought no black serpent key", _w.Status.Reason);
        Assert.Empty(_w.Engaged);
        Assert.Contains(_w.Log.Snapshot(), e => e.Message == "Killed a dark monk at 1/18: kill 2 of at most 2 for black serpent key.");
        _w.AssertNothingMoreHappens();
    }

    // The bound's last kill may be the one that drops the key: the pause waits for the
    // client's look after that kill, and a key lying there is picked up, not reported missing.
    [Fact]
    public async Task TheLastKillTheBoundAllows_StillHasItsDropPickedUp()
    {
        _w.Runner.MaxKeyHuntKills = 1;
        _w.Respond["get black serpent key"] = () => _w.Carry("black serpent key");
        await _w.Runner.StartAsync(LedgerFlag, 0);
        _w.WalkThere();
        _w.Kill(DarkMonk);
        _w.Wait(Poll);
        Assert.Equal(QuestRunState.Running, _w.Status.State);

        _w.Line("You notice black serpent key here.");

        Assert.Equal(new[] { "get black serpent key" }, _w.Sent);
        Assert.Equal(Study, _w.Walker.Destination);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
    }

    [Fact]
    public async Task AKeyHunt_WithNoDropperShowing_EndsAtItsTimeBound()
    {
        _w.Runner.KeyHuntWindow = TimeSpan.FromMinutes(1);
        await _w.Runner.StartAsync(LedgerFlag, 0);
        for (int i = 0; i < 60 && _w.Status.State == QuestRunState.Running; i++)
        {
            if (_w.Walker.Destination is not null) _w.WalkThere();
            _w.Wait(Poll);
        }

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("1 minute(s) hunting dark monk for black serpent key round the 3 lairs nearest the door at 1/9 (0 kill(s)) brought none: "
            + "Resume to hunt again, or bring the key yourself and Resume", _w.Status.Reason);
        Assert.Empty(_w.Engaged);
        _w.AssertNothingMoreHappens();
    }

    [Fact]
    public async Task AKeyHunt_WithAutoCombatOff_PausesBeforeAnyWalk()
    {
        _w.AutoCombatOn = false;
        await _w.Runner.StartAsync(LedgerFlag, 0);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("which only dark monk can drop: hunting it needs Auto-combat on", _w.Status.Reason);
        Assert.Null(_w.Walker.Destination);
    }

    [Fact]
    public async Task ADeathDuringAKeyHunt_PausesTheRun_SayingWhereTheHuntStood()
    {
        _w.Present.Add(DarkMonk);
        await _w.Runner.StartAsync(LedgerFlag, 0);
        _w.WalkThere();

        _w.Runner.OnPlayerDied();

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("the character died hunting dark monk for black serpent key (0 kill(s) of at most 15): "
            + "once back on your feet, Resume to read the flag and hunt again, or bring the key yourself", _w.Status.Reason);
        _w.AssertNothingMoreHappens();
    }

    // The Outpost is reached only by the Hill's hole, a teleport no automatic walk may use
    // unless the player lists it. The run never takes it unasked: it pauses before that
    // walk, names the teleport, and a Resume allows it for this run and no other walk.
    [Fact]
    public async Task AWalkThatNeedsATeleport_PausesToAsk_AndResumeAllowsItForThisRunAlone()
    {
        _w.ServerFlags[OrdersFlag] = 1;
        _w.Respond["ring gong"] = () => _w.ServerFlags[OrdersFlag] = 2;

        await _w.Runner.StartAsync(OrdersFlag, 0);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal($"the way to 1/17 for \"ring gong\" uses the teleport \"{HoleTeleport}\", which automatic walks may not use "
            + "(Settings → Teleports): Resume to let this run use it, or go there yourself and Resume", _w.Status.Reason);
        Assert.Null(_w.Walker.Destination);

        _w.Runner.Resume();

        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(Outpost, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Settle);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Empty(_w.AutomaticTeleports);                  // the setting is the player's
        Assert.False(_w.Walker.WalkTo(Square));               // and a walk of anyone else's is still refused the hole
    }

    [Fact]
    public async Task ATeleportAllowedOnThePreview_IsTakenWithNoPause()
    {
        _w.ServerFlags[OrdersFlag] = 1;
        _w.Respond["ring gong"] = () => _w.ServerFlags[OrdersFlag] = 2;
        QuestRunPreview preview = await _w.Runner.PreviewAsync(OrdersFlag, 0);

        await _w.Runner.StartAsync(OrdersFlag, 0, preview.Teleports.SelectMany(t => t.Exits).ToList());

        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(Outpost, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Settle);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }
}
