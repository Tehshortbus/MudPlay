using System;
using System.Linq;
using System.Threading.Tasks;
using MudPlay.Game.Map;
using MudPlay.Game.Quests.Runner;
using Xunit;
using static MudPlay.Tests.QuestRunWorld;

namespace MudPlay.Tests;

// A quest run whose walk is shut by items, and the waits its guide writes, on the real
// walker, quest graph and guide reader (QuestRunWorld's Feather quest, the shape of
// Anomaly's Phoenix Feather from the magical rod to the necromancer).
public sealed class QuestRunnerGatesTests : IDisposable
{
    private readonly QuestRunWorld _w = new();

    public void Dispose() => _w.Dispose();

    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(1);

    private const string AskPotion = "ask gnome alchemist potion";
    private const string ToTheCave = "1/40 (dig vein (1/40))";

    // The fork comes from somewhere the walk reaches for certain, as the gnome inventor's
    // free hand-over does in the game.
    private void ForkHasACertainSource() => _w.Shops[Fork] = new() { (RingShop, "Ring Shop", 10) };

    // ----- Gates -------------------------------------------------------------------------

    // Phoenix Feather at its flag 7 (user, 2026-12-04): the run never got the potion or the
    // fork, and the walk to the necromancer had no way in. The potion comes off the quest's
    // own line, paid for, before the walk; the fork rides on the walk's fetch order with
    // the potion and the rod, and the walk is planned through the gates they open.
    [Fact]
    public async Task AWalkShutByItems_GetsThemFirst_TheQuestsOwnPaidHandOverBeforeTheWalk()
    {
        ForkHasACertainSource();
        _w.ServerFlags[FeatherFlag] = 1;
        _w.Carry("quartz rod");
        _w.Present.Add(Alchemist);
        _w.Respond[AskPotion] = () => _w.Carry("quartz rod", "levitation potion");
        _w.Respond["dig vein"] = () => _w.ServerFlags[FeatherFlag] = 2;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(FeatherFlag, 0);
        Assert.True(preview.CanStart, preview.CannotStartReason);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[]
        {
            $"get levitation potion: {AskPotion} (1/36), for 10 Silver",
            $"get tin fork on the walk to {ToTheCave} (a hand-over, a shop or a summon)",
            "dig vein (1/40)",
        }, preview.NextActions);

        await _w.Runner.StartAsync(FeatherFlag, 0);
        Assert.Equal(AlchemistHut, _w.Walker.Destination);
        Assert.Empty(_w.WalkFetches);
        _w.WalkThere();
        _w.Wait(Settle);
        Assert.Equal(new[] { AskPotion }, _w.Sent);

        Assert.Equal(AmethystCave, _w.Walker.Destination);
        Assert.Equal(new[] { (Potion, 1), (Fork, 1), (Rod, 1) }, _w.WalkFetches);
        Assert.Equal(new[] { AmethystCave }, _w.WalksThroughGates);
        Assert.Equal(1, _w.Runner.KeepCountFor(Potion));
        Assert.Equal(1, _w.Runner.KeepCountFor(Fork));

        _w.Carry("quartz rod", "levitation potion", "tin fork");
        _w.WalkThere();
        _w.Wait(Settle);
        Assert.Equal(new[] { AskPotion, "dig vein" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // The potion is spent on use, so each member of the party needs one (GAME_MECHANICS
    // "Item-use teleports"): the alchemist is asked once a copy. The rod nothing gives
    // again goes with the one carried.
    [Fact]
    public async Task InAParty_AGateItemIsGotOnceForEachMember()
    {
        ForkHasACertainSource();
        _w.Party = 2;
        _w.ServerFlags[FeatherFlag] = 1;
        _w.Carry("quartz rod");
        _w.Present.Add(Alchemist);
        int asked = 0;
        _w.Respond[AskPotion] = () => _w.Carry("quartz rod", ++asked == 1 ? "levitation potion" : "2 levitation potion");

        QuestRunPreview preview = await _w.Runner.PreviewAsync(FeatherFlag, 0);
        Assert.Equal(2, preview.NextActions.Count(a => a.StartsWith($"get levitation potion: {AskPotion}", StringComparison.Ordinal)));
        Assert.Contains($"get 2 tin fork on the walk to {ToTheCave} (a hand-over, a shop or a summon)", preview.NextActions);

        await _w.Runner.StartAsync(FeatherFlag, 0);
        _w.WalkThere();
        _w.Wait(Settle);
        _w.Wait(Settle);

        Assert.Equal(new[] { AskPotion, AskPotion }, _w.Sent);
        Assert.Equal(AmethystCave, _w.Walker.Destination);
        Assert.Equal(new[] { (Potion, 2), (Fork, 2), (Rod, 1) }, _w.WalkFetches);
    }

    // An item a step of the quest made, that nothing gives again, isn't carried: the run
    // pauses naming that step before it pays for anything else the way wants.
    [Fact]
    public async Task AGateItemAnEarlierStepMade_NotCarried_PausesBeforeGettingAnything()
    {
        ForkHasACertainSource();
        _w.ServerFlags[FeatherFlag] = 1;
        _w.Present.Add(Alchemist);

        QuestRunPreview preview = await _w.Runner.PreviewAsync(FeatherFlag, 0);
        string lost = "the way to 1/40 needs quartz rod, which the step to 1 (ask annora rod (1/2)) handed over, "
            + "and none is carried: bring it back, then Resume";
        Assert.Contains(lost, preview.Unsupported);

        await _w.Runner.StartAsync(FeatherFlag, 0);
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal(lost, _w.Status.Reason);
        Assert.Null(_w.Walker.Destination);
        Assert.Empty(_w.Sent);
        _w.AssertNothingMoreHappens();
    }

    // ----- The guide's waits ----------------------------------------------------------------

    private const string FeatherGuide = "[](1/2) `ask annora rod`\n"
        + "-----wait 10 minutes or go die in arena (11/42)-----\n"
        + "[](1/40) `dig vein`";

    private void HoldingEverything() => _w.Carry("quartz rod", "levitation potion", "tin fork");

    // Morukai's components hand-in puts an unseen spell on the character that stops the
    // next step for 10 minutes, and only the guide says so (user, 2026-12-04): the run waits
    // that long from the flag reaching the value before the step, then goes on.
    [Fact]
    public async Task TheGuidesWait_HoldsTheNextStep_FromTheFlagReachingTheValueBeforeIt()
    {
        _w.Guides[FeatherFlag] = FeatherGuide;
        HoldingEverything();
        _w.Present.Add(Annora);
        _w.Respond["ask annora rod"] = () => _w.ServerFlags[FeatherFlag] = 1;
        _w.Respond["dig vein"] = () => _w.ServerFlags[FeatherFlag] = 2;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(FeatherFlag, 0);
        Assert.Equal(new[]
        {
            "ask annora rod (1/2)",
            "wait 10 min after the step to 1, as the quest's guide says",
            "dig vein (1/40)",
        }, preview.NextActions);

        await _w.Runner.StartAsync(FeatherFlag, 0);
        _w.WalkThere();
        _w.Wait(Settle);
        Assert.Equal(new[] { "ask annora rod" }, _w.Sent);
        Assert.Equal(QuestRunPhase.Waiting, _w.Status.Phase);
        Assert.StartsWith("waiting 10 min before dig vein", _w.Status.Action);
        Assert.Null(_w.Walker.Destination);

        _w.Wait(TimeSpan.FromMinutes(9));
        Assert.Null(_w.Walker.Destination);
        _w.Wait(TimeSpan.FromMinutes(1));
        Assert.Equal(AmethystCave, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Settle);
        Assert.Equal(new[] { "ask annora rod", "dig vein" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // Found already at the value, the run can't tell when the flag got there: it tries the
    // step, and a try that didn't move the flag waits the guide's whole wait before the next.
    [Fact]
    public async Task TheGuidesWait_FromAFlagFoundThere_IsWaitedAfterATryThatDidntMoveIt()
    {
        _w.Guides[FeatherFlag] = FeatherGuide;
        HoldingEverything();
        _w.ServerFlags[FeatherFlag] = 1;
        int dug = 0;
        _w.Respond["dig vein"] = () => { if (++dug == 2) _w.ServerFlags[FeatherFlag] = 2; };

        await _w.Runner.StartAsync(FeatherFlag, 0);
        _w.WalkThere();
        _w.Wait(Settle);
        Assert.Equal(new[] { "dig vein" }, _w.Sent);
        Assert.Equal(QuestRunPhase.Waiting, _w.Status.Phase);

        _w.Wait(TimeSpan.FromMinutes(9));
        Assert.Single(_w.Sent);
        _w.Wait(TimeSpan.FromMinutes(1));
        _w.Wait(Settle);
        Assert.Equal(new[] { "dig vein", "dig vein" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // ----- A gate item only one monster carries ------------------------------------------

    private const string TheWorkshop = "1/54 (smash crucible (1/54))";

    // The Apparatus Quest's run paused with "the way to 8/955 needs greasy leather
    // bracelet, and nothing the run knows of gives it" (the PR author's report,
    // 2026-12-04): the wererat emissary carries one, always, and stands in one room of
    // its own, so no farm on a loop fits. The plan names the kill before Start. The run
    // walks to that room and fights; what the monster carried lands on the floor with no
    // line of its own, the run takes it when the room's survey shows it, and walks on
    // through the gate.
    [Fact]
    public async Task AGateItemOnlyOneMonsterCarries_IsGotByKillingItWhereItStands_AndTakenOffTheFloor()
    {
        _w.Present.Add(WereratEnvoy);
        _w.Respond["smash crucible"] = () => _w.ServerFlags[CrucibleFlag] = 1;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(CrucibleFlag, 0);
        Assert.True(preview.CanStart, preview.CannotStartReason);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[]
        {
            $"kill wererat envoy for greasy bracelet (1/53), which the way to {TheWorkshop} needs",
            "smash crucible (1/54)",
        }, preview.NextActions);

        await _w.Runner.StartAsync(CrucibleFlag, 0);
        Assert.Equal(GuestRoom, _w.Walker.Destination);
        Assert.True(_w.Runner.Hunts(Bracelet));           // so the floor is looked at after the kill, whatever Auto-Get is set to
        _w.WalkThere();
        Assert.Equal(new[] { "wererat envoy" }, _w.Engaged);
        Assert.Empty(_w.Sent);

        _w.Present.Remove(WereratEnvoy);                  // it died, and the bracelet is on the floor
        _w.Line("You notice greasy bracelet here.");
        Assert.Equal(new[] { "get greasy bracelet" }, _w.Sent);
        _w.Carry("greasy bracelet");

        Assert.False(_w.Runner.Hunts(Bracelet));
        Assert.Equal(Workshop, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Settle);

        Assert.Equal(new[] { "get greasy bracelet", "smash crucible" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Single(_w.Engaged);
    }

    // The monster is dead already and what it carried lies in its room: the survey shows
    // the bracelet as the walk arrives, and the run takes it without a fight.
    [Fact]
    public async Task WhatTheMonsterCarriedAlreadyOnTheFloor_IsTaken_WithNoFight()
    {
        await _w.Runner.StartAsync(CrucibleFlag, 0);
        _w.WalkThere();

        _w.Line("You notice greasy bracelet here.");
        Assert.Equal(new[] { "get greasy bracelet" }, _w.Sent);
        _w.Carry("greasy bracelet");

        Assert.Equal(Workshop, _w.Walker.Destination);
        Assert.Empty(_w.Engaged);
    }

    // Fights that leave nothing in the pack are not repeated without end: after two the
    // run pauses and says what such a monster's drop is.
    [Fact]
    public async Task FightsThatLeaveNothing_PauseTheRun_SayingHowOftenTheMonsterCarriesIt()
    {
        _w.Present.Add(WereratEnvoy);
        await _w.Runner.StartAsync(CrucibleFlag, 0);
        _w.WalkThere();
        for (int fight = 1; fight <= 2; fight++)
        {
            Assert.Equal(fight, _w.Engaged.Count);
            _w.Present.Remove(WereratEnvoy);
            _w.Wait(TimeSpan.FromSeconds(2));
            _w.Wait(Settle);
            _w.Present.Add(WereratEnvoy);
            _w.Carry();
        }

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("2 fight(s) with wererat envoy ended without greasy bracelet in the pack, though the game data has it "
            + "always carrying one: look for it on the floor there, then Resume", _w.Status.Reason);
        Assert.Empty(_w.Sent);
        _w.AssertNothingMoreHappens();
    }

    // A monster that carries the item only some of the time is no kill of the run's: with
    // one room to find it in there is no loop to farm it on either. The plan lists the
    // gate under the pauses, naming the monster, its room and its chance, and the run
    // pauses with the same before it walks anywhere.
    [Fact]
    public async Task AGateItemAMonsterCarriesOnlySometimes_IsNoKillOfTheRuns_AndThePauseNamesIt()
    {
        _w.Present.Add(MarshHag);
        const string why = "the way to 1/56 needs bog charm, which marsh hag (1/55) carries 40% of the time: "
            + "with one room to find it in, that is no farm for a run. Get one, then Resume";

        QuestRunPreview preview = await _w.Runner.PreviewAsync(CandleFlag, 0);
        Assert.Equal(why, Assert.Single(preview.Unsupported));

        await _w.Runner.StartAsync(CandleFlag, 0);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal(why, _w.Status.Reason);
        Assert.Null(_w.Walker.Destination);
        Assert.Empty(_w.Engaged);
    }

    // The sleazy shopkeeper trades the moldy key the way to the wererat emissary wants for
    // the dark blue orb, which the dark-elf archmage always carries: a key nothing else
    // gives, behind a trade the game data knows. The plan lays the chain out before
    // Start, with the orb under what the run hands over; the run kills for what the
    // trade takes, makes the trade where the giver stands, and walks on through the gate.
    [Fact]
    public async Task AKeyOnlyATradeGives_IsTradedFor_WithWhatItTakesGotFirst()
    {
        _w.Trades[BogCharm] = new()
        {
            new QuestItemSource(QuestItemSourceKind.QuestGive, BogCharm, Hall, "ask annora charm", "Annora", Bracelet) { Npc = Annora },
        };
        _w.Present.Add(WereratEnvoy);
        _w.Present.Add(Annora);
        _w.Respond["ask annora charm"] = () => _w.Carry("bog charm");
        _w.Respond["light candle"] = () => _w.ServerFlags[CandleFlag] = 1;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(CandleFlag, 0);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[]
        {
            "kill wererat envoy for greasy bracelet (1/53)",
            "get bog charm: ask annora charm (1/2)",
            "light candle (1/56)",
        }, preview.NextActions);
        Assert.Equal(new[] { "1 greasy bracelet (ask annora charm)" }, preview.HandIns);

        await _w.Runner.StartAsync(CandleFlag, 0);
        Assert.Equal(GuestRoom, _w.Walker.Destination);
        _w.WalkThere();
        _w.Present.Remove(WereratEnvoy);
        _w.Line("You notice greasy bracelet here.");
        _w.Carry("greasy bracelet");

        Assert.Equal(Hall, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Settle);
        Assert.Equal(new[] { "get greasy bracelet", "ask annora charm" }, _w.Sent);

        Assert.Equal(Shrine, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Settle);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // A run hands over nothing its plan didn't list. A trade the plan shown at Start had
    // no need of (the charm was carried then) is not made later: the pause names it.
    [Fact]
    public async Task ATradeThePlanDidntList_IsNotMade_AndThePauseNamesIt()
    {
        _w.Trades[BogCharm] = new()
        {
            new QuestItemSource(QuestItemSourceKind.QuestGive, BogCharm, Hall, "ask annora charm", "Annora", Bracelet) { Npc = Annora },
        };
        _w.Carry("bog charm");
        await _w.Runner.StartAsync(CandleFlag, 0);
        Assert.Equal(Shrine, _w.Walker.Destination);

        _w.Runner.Pause();
        _w.Carry();                                       // the charm is gone
        _w.Runner.Resume();

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("the way to 1/56 needs bog charm, which Annora hands over for greasy bracelet (`ask annora charm`, 1/2): "
            + "the plan shown at Start listed no such trade, and a run makes none it didn't list. Make it yourself, then Resume",
            _w.Status.Reason);
        Assert.Empty(_w.Sent);
    }

    // From inside the dark-elf city the gnome inventor's fish-helm, which the moat on the
    // way to the wererat emissary wants, lies past the Large Hole, and the hole wants a
    // rope and grapple the city's own store sells. A walk's side trip to the inventor is
    // planned as if the hole were open, and it stood at the hole for good (a scratch-realm
    // run, 2026-12-04). The run goes to where the item is had by a walk of its own, which
    // gets what that way wants; the plan lays both walks out before Start.
    [Fact]
    public async Task WhereAnItemTheWalkGetsLiesBehindAGate_TheRunGoesThereFirst_WithWhatThatWayWants()
    {
        const int BronzeCog = 313;
        _w.Shops[BogCharm] = new() { (BogStall, "Bog Stall", 5) };
        _w.Respond["light candle"] = () => _w.ServerFlags[CandleFlag] = 1;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(CandleFlag, 0);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[]
        {
            "get bronze cog on the walk to 1/57 (where bog charm is had) (a hand-over, a shop or a summon)",
            "get bog charm at 1/57, for the way to 1/56 (light candle (1/56)) (a hand-over, a shop or a summon)",
            "light candle (1/56)",
        }, preview.NextActions);

        await _w.Runner.StartAsync(CandleFlag, 0);
        Assert.Equal(BogStall, _w.Walker.Destination);
        Assert.Equal(new[] { (BronzeCog, 1) }, _w.WalkFetches);
        Assert.Equal(new[] { BogStall }, _w.WalksThroughGates);

        _w.Carry("bronze cog");
        _w.WalkThere();
        Assert.Equal(Shrine, _w.Walker.Destination);
        Assert.Equal(new[] { (BronzeCog, 1), (BogCharm, 1) }, _w.WalkFetches);

        _w.Carry("bronze cog", "bog charm");
        _w.WalkThere();
        _w.Wait(Settle);
        Assert.Equal(new[] { "light candle" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // The Arcane Laboratory's command is worded `destroy apparatus`, `attack apparatus` and
    // `break apparatus`, one script. On Anomaly `attack` and `break` are verbs of the
    // game's own that keep the line: a run that typed `attack apparatus` was answered
    // "Your command had no effect." twice and paused at the quest's last step (a
    // scratch-realm run, 2026-12-04). The wording no such verb takes is the one typed.
    [Fact]
    public async Task OfARoomCommandsWordings_OneTheGamesOwnVerbsLeaveAloneIsTyped()
    {
        _w.Carry("greasy bracelet");

        QuestRunPreview preview = await _w.Runner.PreviewAsync(CrucibleFlag, 0);

        Assert.Equal(new[] { "smash crucible (1/54)" }, preview.NextActions);
    }

    // ----- Two ways in -----------------------------------------------------------------

    // The route search goes round every gate a longer way avoids, whatever that way wants
    // instead. From the bottom of the Large Hole it went round the hole's rope and grapple,
    // which a store sells, by a way that wanted two keys and the slavers' amber talisman,
    // which nothing gives a run, and the run paused on the talisman (a scratch-realm run,
    // 2026-12-04). The Lamp Room's short way wants lamp oil and its long way a lamp wick:
    // the search's own way is the long one. With only the oil to be had, the run takes
    // the short way, and its walk is told to go round nothing.
    [Fact]
    public async Task OfTwoWaysIn_TheRunTakesTheOneWhoseItemItCanGet()
    {
        _w.Shops[LampOil] = new() { (RingShop, "Ring Shop", 5) };
        _w.Respond["light lantern"] = () => _w.ServerFlags[LanternFlag] = 1;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(LanternFlag, 0);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[]
        {
            "get lamp oil on the walk to 1/58 (light lantern (1/58)) (a hand-over, a shop or a summon)",
            "light lantern (1/58)",
        }, preview.NextActions);

        await _w.Runner.StartAsync(LanternFlag, 0);
        Assert.Equal(LampRoom, _w.Walker.Destination);
        Assert.Equal(new[] { (LampOil, 1) }, _w.WalkFetches);
        Assert.Empty(_w.WalksRound[LampRoom]);

        _w.Carry("lamp oil");
        _w.WalkThere();
        _w.Wait(Settle);
        Assert.Equal(new[] { "light lantern" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // With only the wick to be had, the run takes the search's own way, and tells the
    // walk to go round the oil's gate: a walk planned through its gates takes every gate
    // for open, and left to itself would take the short way and stand at the oil's.
    [Fact]
    public async Task TheLongWayIn_IsWalkedRoundTheGateOfTheShortOne()
    {
        _w.Shops[LampWick] = new() { (RingShop, "Ring Shop", 5) };

        await _w.Runner.StartAsync(LanternFlag, 0);

        Assert.Equal(LampRoom, _w.Walker.Destination);
        Assert.Equal(new[] { (LampWick, 1) }, _w.WalkFetches);
        Assert.Equal(new[] { LampOil }, _w.WalksRound[LampRoom]);
    }

    // The way a walk was planned by can shut under it. The Dark Tower's door is counted
    // open for some minutes after the character comes out through it; two walks of the
    // Apparatus Quest were planned back through it and found it shut, and the run paused
    // with "couldn't reach" though a rope would have taken it round (a scratch-realm run,
    // 2026-12-04). Here the oil that opened the short way is gone by the time the walker
    // reaches its exit: the game refuses the step, the walker finds no other way, and the
    // run takes the walk up again by the long way, whose wick a shop sells.
    [Fact]
    public async Task AWalkWhoseWayShutUnderIt_IsTakenUpAgain_ByAWayTheRunCanOpen()
    {
        _w.Shops[LampWick] = new() { (RingShop, "Ring Shop", 5) };
        _w.Carry("lamp oil");
        await _w.Runner.StartAsync(LanternFlag, 0);
        Assert.Equal(LampRoom, _w.Walker.Destination);
        Assert.Empty(_w.WalkFetches);

        _w.Carry();                                       // the oil is gone
        _w.Arrive(Hall);
        for (int refusals = 0; refusals < 8 && _w.Walker.Destination is not null; refusals++)
            _w.Tracker.NoteMoveBlocked();
        Assert.Null(_w.Walker.Destination);
        Assert.Equal(QuestRunState.Running, _w.Status.State);

        _w.Wait(Settle);
        Assert.Equal(LampRoom, _w.Walker.Destination);
        Assert.Equal(new[] { (LampWick, 1) }, _w.WalkFetches);
        Assert.Equal(new[] { LampOil }, _w.WalksRound[LampRoom]);
    }

    // An item sold only behind the gate it opens can't be gone for: the run pauses and
    // says so. Left to the walk, the walker's side trip stood at that gate for good.
    [Fact]
    public async Task AnItemHadOnlyBehindItsOwnGate_PausesTheRun()
    {
        _w.Shops[LampOil] = new() { (LampRoom, "Lamp Room", 5) };

        await _w.Runner.StartAsync(LanternFlag, 0);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("the way to where lamp oil is had is shut by lamp oil itself: bring one, then Resume", _w.Status.Reason);
        Assert.Null(_w.Walker.Destination);
        _w.AssertNothingMoreHappens();
    }

    // A farm's item lands on the floor the same way: the run takes it from the survey
    // whatever Auto-Get is set to, and the pack ends the farm.
    [Fact]
    public async Task AFarmsItemOnTheFloor_IsTaken()
    {
        await _w.Runner.StartAsync(KeyFlag, 0);
        Assert.Single(_w.Hunts);

        _w.Line("You notice black serpent key here.");

        Assert.Equal(new[] { "get black serpent key" }, _w.Sent);
    }

    // ----- No route ------------------------------------------------------------------------

    // Inquisitor Thorand's preview said only "no route as things stand" (user, 2026-12-04):
    // the way is a teleport Settings → Teleports doesn't allow automatic walks, and the
    // preview names the line to tick, as a refused walk does.
    [Fact]
    public async Task ARoomOnlyAnUntickedTeleportReaches_IsPreviewedWithTheLineToTick()
    {
        _w.ServerFlags[OrdersFlag] = 1;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(OrdersFlag, 0);

        Assert.Equal($"no route as things stand from 1/1 to 1/17 (ring gong (1/17)): this is an automatic walk, and the way there "
            + $"uses a teleport it isn't allowed. Tick \"{HoleTeleport}\" on Settings → Teleports (Allow automatic walks to use the following teleports) to open it.",
            Assert.Single(preview.Unsupported));
    }
}
