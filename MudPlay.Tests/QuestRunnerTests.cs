using System;
using System.Linq;
using System.Threading.Tasks;
using MudPlay.Game;
using MudPlay.Game.Quests.Runner;
using MudPlay.Models.Profile;
using Xunit;
using static MudPlay.Tests.QuestRunWorld;

namespace MudPlay.Tests;

// The quest runner carrying a flag quest through its steps on the real walker, room
// search, quest graph and inventory (QuestRunWorld): each step chosen from a fresh flag
// read, walked to, set off, and confirmed only by the flag moving; items it needs bought
// within what Start disclosed; a hand-in never repeated on an unanswered reply.
public sealed class QuestRunnerTests : IDisposable
{
    private readonly QuestRunWorld _w = new();

    public void Dispose() => _w.Dispose();

    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(1);

    // The Silver Ring's server side: each command moves the flag and the pack as the game would.
    private void ServerPlaysTheRingQuest()
    {
        _w.Present.Add(Annora);
        _w.Respond["ask annora quest"] = () => { _w.ServerFlags[RingFlag] = 1; _w.Carry("sealed letter"); };
        _w.Respond["pull lever"] = () => _w.ServerFlags[RingFlag] = 2;
        _w.Respond["buy silver ring"] = () =>
        {
            _w.Line("You just bought silver ring for 25 copper farthings.");
            _w.Carry("sealed letter", "silver ring");
        };
        _w.Respond["ask annora return"] = () => { _w.ServerFlags[RingFlag] = 3; _w.Carry("sealed letter"); };
    }

    [Fact]
    public async Task Start_CarriesTheQuestThroughEveryStep_InFlagOrder()
    {
        ServerPlaysTheRingQuest();

        await _w.Runner.StartAsync(RingFlag, 0);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(Hall, _w.Walker.Destination);

        _w.WalkThere();                       // to Annora
        Assert.Equal(new[] { "ask annora quest" }, _w.Sent);
        Assert.Equal(QuestRunPhase.Confirming, _w.Status.Phase);
        _w.Wait(Settle);                      // flag read: 0 → 1

        Assert.Equal(LeverRoom, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Settle);                      // 1 → 2

        Assert.Equal(RingShop, _w.Walker.Destination);   // the hand-in needs the ring
        Assert.Equal(QuestRunPhase.Gathering, _w.Status.Phase);
        _w.WalkThere();                       // bought on arrival

        Assert.Equal(Hall, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Settle);                      // 2 → 3, complete

        Assert.Equal(new[] { "ask annora quest", "pull lever", "buy silver ring", "ask annora return" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Equal("900 = 3", _w.Status.Progress);
        Assert.EndsWith("(900: 2 → 3)", _w.Status.Objective);   // the last step's own move, not 3 → 3
        Assert.Equal("abil read", _w.Status.ProgressSource);
        _w.AssertNothingMoreHappens();
    }

    // Stock has no `abil` for a quest flag: with sys-god powers for the BBS each read is
    // the god dump, the way the login sync reads (user, 2026-12-03: runs on every realm).
    [Fact]
    public async Task OnStock_EachStep_IsConfirmedByTheSysGodDump()
    {
        ServerPlaysTheRingQuest();
        _w.Realm = RealmType.Stock;
        _w.SysGodPowers = true;
        _w.ServerFlags[RingFlag] = 2;
        _w.Carry("silver ring");

        await _w.Runner.StartAsync(RingFlag, 0);
        Assert.Equal("sys god abil read", _w.Status.ProgressSource);
        _w.WalkThere();
        _w.Wait(Settle);

        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Equal("900 = 3", _w.Status.Progress);
        Assert.Equal("sys god abil read", _w.Status.ProgressSource);
    }

    // The walker's coin reserve is shared with the training walk and the spell-shop trip.
    // A run that holds none leaves theirs alone when it starts, pauses and stops.
    [Fact]
    public async Task ARunHoldingNoReserve_LeavesAnotherEnginesReserveAlone()
    {
        ServerPlaysTheRingQuest();
        _w.Reserved = 300;

        await _w.Runner.StartAsync(RingFlag, 0);
        Assert.Equal(Hall, _w.Walker.Destination);   // to Annora: nothing to buy yet
        _w.Runner.Pause();
        _w.Runner.Stop();

        Assert.Equal(300, _w.Reserved);
    }

    [Fact]
    public async Task Start_TakesTheStepsAlreadyDone_FromTheFreshFlagRead()
    {
        ServerPlaysTheRingQuest();
        _w.ServerFlags[RingFlag] = 2;
        _w.Carry("silver ring");

        await _w.Runner.StartAsync(RingFlag, 0);
        Assert.Equal(Hall, _w.Walker.Destination);
        _w.WalkThere();
        _w.Wait(Settle);

        Assert.Equal(new[] { "ask annora return" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    [Fact]
    public async Task AStepThatMovesTheFlagFurtherThanDrafted_TheRunGoesOnFromTheValueRead()
    {
        _w.Present.Add(Annora);
        // This server's quest line skips the lever: the ask lands the flag on 2.
        _w.Respond["ask annora quest"] = () => { _w.ServerFlags[RingFlag] = 2; _w.Carry("sealed letter", "silver ring"); };
        _w.Respond["ask annora return"] = () => { _w.ServerFlags[RingFlag] = 3; _w.Carry("sealed letter"); };

        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();
        _w.Wait(Settle);
        _w.Wait(Settle);

        Assert.Equal(new[] { "ask annora quest", "ask annora return" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    [Fact]
    public async Task AStepThatMovesTheFlagOnlyPartway_IsTakenAgainFromTheValueRead_NeverTheOneBefore()
    {
        _w.Respond["ring bell"] = () => _w.ServerFlags[GateFlag] = 1;
        int opens = 0;
        _w.Respond["open gate"] = () => _w.ServerFlags[GateFlag] = ++opens == 1 ? 2 : 3;   // 1 → 2, then 2 → 3

        await _w.Runner.StartAsync(GateFlag, 0);
        _w.Wait(Settle);
        _w.Wait(Settle);
        _w.Wait(Settle);

        Assert.Equal(new[] { "ring bell", "open gate", "open gate" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    [Fact]
    public async Task AHandInWhoseFreshPackNeverComes_PausesWithoutRepeatingIt()
    {
        _w.Present.Add(Annora);
        _w.ServerFlags[RingFlag] = 2;
        _w.Carry("silver ring");

        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();
        _w.Wait(Settle);                          // no reply moved the flag; the `i` is asked for
        Assert.Equal(1, _w.InventoryRefreshes);
        _w.Wait(_w.Runner.InventoryWindow);       // and never answered

        Assert.Single(_w.Sent, "ask annora return");
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("no fresh inventory after a hand-in", _w.Status.Reason);
        _w.AssertNothingMoreHappens();
    }

    [Fact]
    public async Task Start_OnAQuestTheServerAlreadyHasComplete_SendsNothing()
    {
        _w.ServerFlags[RingFlag] = 3;

        await _w.Runner.StartAsync(RingFlag, 0);

        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Empty(_w.Sent);
        Assert.Null(_w.Walker.Destination);
    }

    [Fact]
    public async Task AStepTheFlagDoesntConfirm_IsTriedAgainOnce_ThenThePauseSaysWhy()
    {
        _w.ServerFlags[RingFlag] = 1;   // the lever does nothing on this server

        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();
        _w.Wait(Settle);                // still 1: the run looks again, from the same room
        _w.Wait(Settle);

        Assert.Equal(new[] { "pull lever", "pull lever" }, _w.Sent);
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("tried 2 time(s)", _w.Status.Reason);
        Assert.Contains("stayed at 1", _w.Status.Reason);
        _w.AssertNothingMoreHappens();
    }

    [Fact]
    public async Task AHandInThatTookTheItemsButNotTheFlag_IsNeverRepeated()
    {
        _w.Present.Add(Annora);
        _w.ServerFlags[RingFlag] = 2;
        _w.Carry("silver ring");
        // The ring goes, the flag doesn't move (a lost reply, a script the server refused late).
        _w.Respond["ask annora return"] = () => _w.Carry();

        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();
        _w.Wait(Settle);
        Assert.Equal(1, _w.InventoryRefreshes);   // the pack is read before any repeat
        _w.Carry();                               // the fresh `i`: no ring

        Assert.Single(_w.Sent, "ask annora return");
        Assert.Equal(QuestRunState.Failed, _w.Status.State);
        Assert.Contains("not repeating the hand-in", _w.Status.Reason);
    }

    [Fact]
    public async Task TheFreshPack_IsAskedForOnlyOnceTheCharacterIsIdle()
    {
        _w.Present.Add(Annora);
        _w.ServerFlags[RingFlag] = 2;
        _w.Carry("silver ring");

        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();
        _w.SurvivalBusy = "in combat";            // a monster wandered in after the hand-in
        _w.Wait(Settle);
        _w.Wait(TimeSpan.FromSeconds(10));
        Assert.Equal(0, _w.InventoryRefreshes);

        _w.SurvivalBusy = null;
        _w.Wait(TimeSpan.FromSeconds(2));
        Assert.Equal(1, _w.InventoryRefreshes);
    }

    [Fact]
    public async Task AHandInThatTookNothing_IsRepeatedOnlyAfterAFreshPackShowsTheItemsStillHeld()
    {
        _w.Present.Add(Annora);
        _w.ServerFlags[RingFlag] = 2;
        _w.Carry("silver ring");

        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();
        _w.Wait(Settle);
        Assert.Single(_w.Sent);
        _w.Respond["ask annora return"] = () => { _w.ServerFlags[RingFlag] = 3; _w.Carry(); };
        _w.Carry("silver ring");                  // the fresh `i`: the ring is still here

        Assert.Equal(2, _w.Sent.Count(s => s == "ask annora return"));
        _w.Wait(Settle);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    [Fact]
    public async Task APurchase_StaysWithinWhatStartDisclosed()
    {
        ServerPlaysTheRingQuest();
        _w.ServerFlags[RingFlag] = 2;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(RingFlag, 0);
        Assert.True(preview.CanStart);
        Assert.Equal(new[] { "1 silver ring at Ring Shop (1/4) for 25 copper" }, preview.Purchases);
        Assert.Equal(new[] { "1 silver ring (hand over 1 silver ring: ask annora return (1/2))" }, preview.HandIns);

        await _w.Runner.StartAsync(RingFlag, 0);
        Assert.Equal(RingShop, _w.Walker.Destination);
        Assert.Equal(25, _w.Reserved);            // held back from the walk's tolls
        _w.Shops[Ring][0] = (RingShop, "Ring Shop", 40);   // the price went up on the way
        _w.WalkThere();

        Assert.Empty(_w.Sent);
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("wasn't in the plan shown at Start", _w.Status.Reason);
        Assert.Equal(0, _w.Reserved);
    }

    [Fact]
    public async Task ABuyWhoseReplyIsLost_IsCheckedInAFreshPack_AndNotBoughtTwice()
    {
        ServerPlaysTheRingQuest();
        _w.ServerFlags[RingFlag] = 2;
        _w.Respond.Remove("buy silver ring");     // the sale's lines never arrive

        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();
        _w.Wait(_w.Runner.ItemWindow);
        Assert.Equal(1, _w.InventoryRefreshes);
        _w.Carry("silver ring");                  // the fresh `i`: it was bought after all

        Assert.Single(_w.Sent, "buy silver ring");
        Assert.Equal(Hall, _w.Walker.Destination);
        Assert.Contains("spent 25/25 copper", _w.Runner.Describe());
    }

    [Theory]
    [InlineData("You cannot carry that much!")]
    [InlineData("You cannot afford silver ring.")]
    [InlineData("You cannot buy silver ring here!")]
    public async Task ABuyTheGameRefuses_PausesNamingTheGamesReason_AndNothingIsSoldOrDropped(string refusal)
    {
        ServerPlaysTheRingQuest();
        _w.ServerFlags[RingFlag] = 2;
        _w.Respond["buy silver ring"] = () => _w.Line(refusal);

        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();

        Assert.Equal(new[] { "buy silver ring" }, _w.Sent);
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains(refusal.StartsWith("You cannot afford", StringComparison.Ordinal) ? "can't be afforded" : refusal,
            _w.Status.Reason);
        _w.AssertNothingMoreHappens();
    }

    [Fact]
    public async Task APurchase_PausesWhenTheMoneyIsShort()
    {
        _w.ServerFlags[RingFlag] = 2;
        _w.Spendable = 10;

        await _w.Runner.StartAsync(RingFlag, 0);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("not enough money for silver ring", _w.Status.Reason);
        Assert.Null(_w.Walker.Destination);
    }

    [Fact]
    public async Task ARouteItemTheStartDidntDisclose_PausesNamingIt_AndResumeAgrees()
    {
        ServerPlaysTheRingQuest();
        _w.ServerFlags[RingFlag] = 1;
        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();                                    // at the lever
        _w.RouteFetches[(LeverRoom, RingShop)] = new[] { Letter };   // the shop door now wants a key
        _w.Wait(Settle);                                   // 1 → 2, next the ring

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("needs sealed letter", _w.Status.Reason);
        Assert.Null(_w.Walker.Destination);

        _w.Runner.Resume();
        Assert.Equal(RingShop, _w.Walker.Destination);
    }

    [Fact]
    public async Task AMissingFreshReading_PausesWithoutActing()
    {
        _w.ReadsUnknown = true;

        await _w.Runner.StartAsync(RingFlag, 0);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("no current reading of flag 900", _w.Status.Reason);
        Assert.Empty(_w.Sent);
        Assert.Null(_w.Walker.Destination);
    }

    [Fact]
    public async Task AFlagThatGoesDown_FailsTheRun()
    {
        ServerPlaysTheRingQuest();
        _w.ServerFlags[RingFlag] = 1;
        _w.Respond["pull lever"] = () => _w.ServerFlags[RingFlag] = 0;

        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();
        _w.Wait(Settle);

        Assert.Equal(QuestRunState.Failed, _w.Status.State);
        Assert.Contains("went down from 1 to 0", _w.Status.Reason);
    }

    [Fact]
    public async Task AStepNothingTraces_IsShownInThePreview_AndPausesTheRun()
    {
        QuestRunPreview preview = await _w.Runner.PreviewAsync(LostFlag, 0);
        Assert.False(preview.CanStart);
        Assert.Contains("nothing traced", Assert.Single(preview.Unsupported));

        await _w.Runner.StartAsync(LostFlag, 0);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("step to 1 can't be run", _w.Status.Reason);
        Assert.Empty(_w.Sent);
    }

    [Fact]
    public async Task LinesBehindOneCommand_ThatWantDifferentItems_AreOneStep_AndBuyNothingNeedless()
    {
        _w.Present.Add(Annora);
        _w.Respond["ask annora gift"] = () => _w.ServerFlags[GiftFlag] = 1;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(GiftFlag, 0);
        Assert.True(preview.CanStart);
        Assert.Empty(preview.Purchases);          // the line that takes nothing is enough
        Assert.Contains("1 silver ring", Assert.Single(preview.HandIns));   // disclosed: it may be taken

        await _w.Runner.StartAsync(GiftFlag, 0);
        _w.WalkThere();
        _w.Wait(Settle);

        Assert.Equal(new[] { "ask annora gift" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    [Fact]
    public async Task LinesForAnotherClass_AreLeftOut_SoTheCharactersOwnLineRuns()
    {
        _w.ClassId = 1;
        _w.Respond["pray"] = () => _w.ServerFlags[DevotionFlag] = 1;

        await _w.Runner.StartAsync(DevotionFlag, 0);
        _w.Wait(Settle);

        Assert.Equal(new[] { "pray" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    [Fact]
    public async Task ClassLinesForACharacterOfUnknownClass_StayAmbiguous()
    {
        await _w.Runner.StartAsync(DevotionFlag, 0);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Contains("ambiguous", _w.Status.Reason);
        Assert.Empty(_w.Sent);
    }

    [Fact]
    public async Task ALineThatChecksAnotherQuestsFlag_GivesWayToTheQuestsOwnLine()
    {
        _w.Respond["swear"] = () => _w.ServerFlags[OathFlag] = 1;

        await _w.Runner.StartAsync(OathFlag, 0);
        _w.Wait(Settle);

        Assert.Equal(new[] { "swear" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    [Fact]
    public async Task WordingsOfOneScript_AreOneStep()
    {
        _w.Respond["kneel at altar"] = () => _w.ServerFlags[AltarFlag] = 1;
        _w.Respond["kneel"] = () => _w.ServerFlags[AltarFlag] = 1;

        await _w.Runner.StartAsync(AltarFlag, 0);
        _w.Wait(Settle);

        Assert.Contains(Assert.Single(_w.Sent), new[] { "kneel", "kneel at altar" });   // either wording runs the script
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // On Stock without sys-god powers the quest's own responses are the reads: each step's
    // response, seen on the wire, records the value it sets on the quest log, which the
    // run reads back as the guide, and the run goes on to the end (user, 2026-12-03).
    [Fact]
    public async Task OnStockWithoutSysGodPowers_EachStepIsConfirmedByItsResponse_ToTheEnd()
    {
        _w.Realm = RealmType.Stock;
        _w.Present.Add(Annora);
        _w.Respond["ask annora quest"] = () => { _w.Line(Responses[0].Line); _w.Carry("sealed letter"); };
        _w.Respond["pull lever"] = () => _w.Line(Responses[1].Line);
        _w.Respond["buy silver ring"] = () =>
        {
            _w.Line("You just bought silver ring for 25 copper farthings.");
            _w.Carry("sealed letter", "silver ring");
        };
        _w.Respond["ask annora return"] = () => { _w.Line(Responses[2].Line); _w.Carry("sealed letter"); };

        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();                       // to Annora
        _w.Wait(Settle);
        _w.WalkThere();                       // to the lever
        _w.Wait(Settle);
        _w.WalkThere();                       // to the ring shop
        _w.WalkThere();                       // back to Annora
        _w.Wait(Settle);

        Assert.Equal(new[] { "ask annora quest", "pull lever", "buy silver ring", "ask annora return" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Equal("the quest guide", _w.Status.ProgressSource);
        Assert.Equal(0, _w.Reads);
    }

    // A Stock step whose response the client doesn't know shows nothing done, and doing it
    // again isn't safe to guess at: the run pauses for the player, whose tick on the card
    // carries it on at Resume. A hand-in that took its items needs no tick: on Stock the
    // pack is that step's proof.
    [Fact]
    public async Task OnStock_ASilentStepPausesForATick_AndASilentHandInIsProvedByThePack()
    {
        _w.Realm = RealmType.Stock;
        _w.Present.Add(Annora);
        _w.Respond["ask annora quest"] = () => { _w.Line(Responses[0].Line); _w.Carry("sealed letter"); };
        _w.Respond["pull lever"] = () => { };                                   // prints nothing the client knows
        _w.Respond["buy silver ring"] = () =>
        {
            _w.Line("You just bought silver ring for 25 copper farthings.");
            _w.Carry("sealed letter", "silver ring");
        };
        _w.Respond["ask annora return"] = () => _w.Carry("sealed letter");      // takes the ring, says nothing known

        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();
        _w.Wait(Settle);
        _w.WalkThere();                       // to the lever
        _w.Wait(Settle);
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.StartsWith("on Stock the client saw nothing that shows pull lever", _w.Status.Reason);
        Assert.Equal(new[] { "ask annora quest", "pull lever" }, _w.Sent);

        _w.Runner.Resume(guideStage: 2);      // the player ticked the lever's line
        _w.WalkThere();                       // to the ring shop
        _w.WalkThere();                       // back to Annora
        _w.Wait(Settle);
        _w.Carry("sealed letter");            // the fresh `i` the run asks for: the ring is gone
        _w.Wait(Settle);

        Assert.Equal(new[] { "ask annora quest", "pull lever", "buy silver ring", "ask annora return" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    // On Stock without sys-god powers nothing reads the flag: a run starts from the guide
    // (user, 2026-12-03), the value its card shows reached, and sends no read.
    [Fact]
    public async Task OnStockWithoutSysGodPowers_StartsFromTheGuide_AndSendsNoRead()
    {
        _w.Realm = RealmType.Stock;
        _w.ServerFlags[RingFlag] = 2;            // the server's, which nothing reads here
        _w.Carry("silver ring");

        QuestRunPreview preview = await _w.Runner.PreviewAsync(RingFlag, 0, guideStage: 2);
        Assert.True(preview.CanStart, preview.CannotStartReason);
        Assert.Equal(new[] { "hand over 1 silver ring: ask annora return (1/2)" }, preview.NextActions);

        await _w.Runner.StartAsync(RingFlag, 0, guideStage: 2);
        Assert.Equal("the quest guide", _w.Status.ProgressSource);
        Assert.Equal(Hall, _w.Walker.Destination);
        Assert.Equal(0, _w.Reads);
    }

    [Fact]
    public async Task OfflineThePreviewSaysNotInTheGame_NotTheServersKind()
    {
        _w.InGame = false;
        _w.Identity = null;                       // no character in a game

        QuestRunPreview preview = await _w.Runner.PreviewAsync(RingFlag, 0);

        Assert.False(preview.CanStart);
        Assert.Equal("not in the game: connect and enter the realm first", preview.CannotStartReason);
        Assert.Equal(0, _w.Reads);
    }

    [Fact]
    public async Task KeepCountFor_HoldsTheRingOnlyWhileARunStillNeedsIt()
    {
        ServerPlaysTheRingQuest();
        _w.ServerFlags[RingFlag] = 2;
        _w.Carry("silver ring");
        Assert.Equal(0, _w.Runner.KeepCountFor(Ring));

        await _w.Runner.StartAsync(RingFlag, 0);
        Assert.Equal(1, _w.Runner.KeepCountFor(Ring));
        Assert.Equal(0, _w.Runner.KeepCountFor(Letter));

        _w.WalkThere();
        _w.Wait(Settle);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Equal(0, _w.Runner.KeepCountFor(Ring));
    }

    private const string PresentProof = "hand over 1 severed head, 1 locked box: present proof (1/1)";

    // Markus is lawful good, so the fight is an evil act: the preview says so before Start,
    // and that Start asks the player to agree; it is no pause.
    private const string KillMarkus = "kill commander markus for severed head, locked box (1/8) (an evil act: Start asks you to agree to it)";

    [Fact]
    public async Task AMonsterWhoseDeathHandsOverTheItems_IsTheirSource_OneFightForBoth()
    {
        _w.ServerFlags[MarkusFlag] = 1;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(MarkusFlag, 0);

        Assert.True(preview.CanStart, preview.CannotStartReason);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[] { KillMarkus, PresentProof }, preview.NextActions);
        Assert.Equal(new[] { "Commander Markus" }, preview.EvilActs);   // what Start asks the player to agree to
    }

    [Fact]
    public async Task TheKill_IsPlannedAtTheValueTheStepsBeforeItLeave()
    {
        QuestRunPreview preview = await _w.Runner.PreviewAsync(MarkusFlag, 0);   // flag at 0: the kill runs at 1

        Assert.True(preview.CanStart, preview.CannotStartReason);
        Assert.Equal(new[] { "take oath (1/1)", KillMarkus, PresentProof }, preview.NextActions);
    }

    [Fact]
    public async Task AKillWhoseLineACarriedItemStops_IsNamed_NotPlannedAsAFight()
    {
        _w.ServerFlags[MarkusFlag] = 1;
        _w.Carry("severed head");                 // the box comes after `failitem 304`

        QuestRunPreview preview = await _w.Runner.PreviewAsync(MarkusFlag, 0);

        Assert.False(preview.CanStart);
        Assert.Equal("commander markus's death hands over locked box only to a character not carrying severed head "
            + "(its line stops there), and a run never drops anything, which " + PresentProof + " needs",
            Assert.Single(preview.Unsupported));
        Assert.DoesNotContain(preview.NextActions, a => a.StartsWith("kill", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ARoomOnlyASysGotoReaches_IsPreviewedWithTheJump_WhenTheCharacterHasOne()
    {
        QuestRunPreview walking = await _w.Runner.PreviewAsync(TombFlag, 0);
        Assert.Equal("no route as things stand from 1/1 to 1/7 (touch sarcophagus (1/7))", Assert.Single(walking.Unsupported));

        _w.SysGotos.Add(new SysopGotoLocation { Name = "tomb", Map = 1, Room = 7 });
        QuestRunPreview jumping = await _w.Runner.PreviewAsync(TombFlag, 0);

        Assert.True(jumping.CanStart, jumping.CannotStartReason);
        Assert.Empty(jumping.Unsupported);
        Assert.Equal(new[] { "sys goto tomb, then walk on to 1/7", "touch sarcophagus (1/7)" }, jumping.NextActions);
    }

    private const string HuntLine =
        "hunt dark monk for black serpent key round the 3 lairs nearest the door at 1/9 "
        + "(the nearest 1/11; a round meets about 3.5, 20% a kill; at most 15 kills or 20 minutes), then through the door to 1/10";

    [Fact]
    public async Task ADoorKeyOnlyMonstersDrop_IsAHuntInThePreview_RoundTheLairsNearestTheDoor()
    {
        QuestRunPreview preview = await _w.Runner.PreviewAsync(LedgerFlag, 0);

        Assert.True(preview.CanStart, preview.CannotStartReason);
        Assert.Empty(preview.Unsupported);
        Assert.Equal(new[] { HuntLine, "read ledger (1/10)" }, preview.NextActions);
    }

    // A monster's Summoned By lists the rooms it wanders into beside its lairs. Only a lair
    // is known to hold anything: the Gatehouse, one step from the start and no lair, is no
    // part of the ground, and neither is the Inner Cloister's lair behind the door. The
    // rest are ranked from the door, each counted by its slots and its own monster list.
    [Fact]
    public void AKeyHuntsGround_IsTheDroppersLairsOnThisSideOfTheDoor_NearestTheDoorFirst()
    {
        QuestKeyHunt hunt = _w.KeyHunt(Square, Study)!;

        Assert.Equal(SerpentKey, hunt.KeyItemId);
        Assert.Equal(Gatehouse, hunt.Door);
        Assert.Equal(new[] { MonkCells, MonkYard, BellTower }, hunt.Lairs.Select(l => l.Room));
        Assert.Equal(new[] { 1.0, 0.5, 2.0 }, hunt.Lairs.Select(l => l.Droppers));
        Assert.Equal(new[] { 1, 2, 3 }, hunt.Lairs.Select(l => l.Steps));
    }

    // The shape of the walk from Balthazar to Commander Markus: the step after the hunted
    // door is reached only by a teleport automatic walks may not use, and the way to it
    // leads back out through that door. Laid out before Start, the teleport is the
    // player's to allow; allowed, nothing is left to pause for; and one already on
    // Settings → Teleports is never asked about.
    [Fact]
    public async Task ATeleportALaterWalkNeeds_IsNamedInThePreviewBeforeStart_AndNoPauseOnceAllowed()
    {
        QuestRunPreview preview = await _w.Runner.PreviewAsync(OrdersFlag, 0);

        QuestRunTeleport teleport = Assert.Single(preview.Teleports);
        Assert.Equal(HoleTeleport, teleport.Title);
        Assert.Equal("1/17 (ring gong (1/17))", teleport.For);
        Assert.Equal(new[] { (Hill, Tunnel), (Tunnel, Hill) }, teleport.Exits);
        Assert.Equal($"the way to 1/17 (ring gong (1/17)) uses the teleport \"{HoleTeleport}\", which automatic walks may not use "
            + "(Settings → Teleports): allow it for this run before Start, or the run pauses before that walk and asks",
            Assert.Single(preview.Unsupported));
        string[] plan =
        {
            HuntLine, "read orders (1/10)", "through the door to 1/17 with the black serpent key", "ring gong (1/17)",
        };
        Assert.Equal(plan, preview.NextActions);
        Assert.True(preview.CanStart, preview.CannotStartReason);

        QuestRunPreview allowed = _w.Runner.PreviewAt(OrdersFlag, 0, preview.Stage!.Value, teleport.Exits);
        Assert.Empty(allowed.Teleports);
        Assert.Empty(allowed.Unsupported);
        Assert.Equal(plan, allowed.NextActions);

        _w.AutomaticTeleports.UnionWith(teleport.Exits);
        QuestRunPreview listed = await _w.Runner.PreviewAsync(OrdersFlag, 0);
        Assert.Empty(listed.Teleports);
        Assert.Empty(listed.Unsupported);
    }

    [Fact]
    public async Task ADoorKeyWhoseDroppersAllLairBehindIt_IsNamedInThePreview_AndPausesTheRunAtTheDoor()
    {
        QuestRunPreview preview = await _w.Runner.PreviewAsync(CryptFlag, 0);

        Assert.Equal("1/13 (light candle (1/13)) is past a door that wants crypt key, which only crypt ghoul can drop (20% a kill), "
            + "and none of their lairs can be reached from 1/1 without that door: bring the key, or go in yourself, then Resume",
            Assert.Single(preview.Unsupported));

        await _w.Runner.StartAsync(CryptFlag, 0);

        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.Equal("1/13 for \"light candle\" is past a door that wants crypt key, which only crypt ghoul can drop (20% a kill), "
            + "and none of their lairs can be reached from 1/1 without that door: bring the key, or go in yourself, then Resume",
            _w.Status.Reason);
        Assert.Null(_w.Walker.Destination);
        Assert.Empty(_w.Engaged);
    }
}
