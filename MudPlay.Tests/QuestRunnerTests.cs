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

        // The hand-in needs the ring, which a shop sells: the walk back to Annora gets it
        // on its way, through the client's path-item engines (the shop router buys it).
        Assert.Equal(Hall, _w.Walker.Destination);
        Assert.Equal(QuestRunPhase.Gathering, _w.Status.Phase);
        Assert.Equal(new[] { (Ring, 1) }, _w.WalkFetches);
        _w.Carry("sealed letter", "silver ring");
        _w.WalkThere();
        _w.Wait(Settle);                      // 2 → 3, complete

        Assert.Equal(new[] { "ask annora quest", "pull lever", "ask annora return" }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
        Assert.Equal("900 = 3", _w.Status.Progress);
        Assert.EndsWith("(900: 2 → 3)", _w.Status.Objective);   // the last step's own move, not 3 → 3
        Assert.Equal("abil read", _w.Status.ProgressSource);
        _w.AssertNothingMoreHappens();
    }

    // Auto-run Party (user, 2026-12-06): each step's command is said to the party first,
    // so every member's client types it too, and the run is the same run otherwise.
    [Fact]
    public async Task APartyRun_SaysEachStepToTheParty_BeforeSendingIt()
    {
        ServerPlaysTheRingQuest();
        _w.Party = 2;

        await _w.Runner.StartAsync(RingFlag, 0, party: true);
        Assert.True(_w.Runner.Party);
        _w.WalkThere();
        _w.Wait(Settle);
        _w.WalkThere();
        _w.Wait(Settle);
        _w.Carry("sealed letter", "silver ring");
        _w.WalkThere();
        _w.Wait(Settle);

        Assert.Equal(new[]
        {
            ".@party ask annora quest", "ask annora quest", ".@party pull lever", "pull lever",
            ".@party ask annora return", "ask annora return",
        }, _w.Sent);
        Assert.Equal(QuestRunState.Completed, _w.Status.State);
    }

    [Fact]
    public async Task APartyRun_WithNoPartyLed_DoesNotStart()
    {
        ServerPlaysTheRingQuest();

        await _w.Runner.StartAsync(RingFlag, 0, party: true);

        Assert.Equal(QuestRunState.Idle, _w.Status.State);
        Assert.Equal($"can't start: {QuestRunner.NoPartyToRelayTo}", _w.Status.Reason);
        Assert.Empty(_w.Sent);
    }

    // Each value a run reads off the server is kept on the quest log, as an `abil` the
    // player types is: the quest's card is ticked from it as each step is confirmed, and
    // marked complete at the last value.
    [Fact]
    public async Task EachValueTheRunReads_IsKeptOnTheQuestLog_AndTheLastMarksTheQuestComplete()
    {
        ServerPlaysTheRingQuest();
        MudPlay.Models.Profile.QuestProgress? Logged() =>
            _w.Profile.Current?.QuestLog?.FirstOrDefault(p => p.Flag == RingFlag);

        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();
        _w.Wait(Settle);                      // 0 → 1
        Assert.Equal(1, Logged()?.FlagValue);
        Assert.False(Logged()!.Complete);

        _w.WalkThere();
        _w.Wait(Settle);                      // 1 → 2
        Assert.Equal(2, Logged()?.FlagValue);

        _w.Carry("sealed letter", "silver ring");
        _w.WalkThere();
        _w.Wait(Settle);                      // 2 → 3, complete
        Assert.Equal(3, Logged()?.FlagValue);
        Assert.True(Logged()!.Complete);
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
    public async Task LinesBehindOneCommand_ThatWantDifferentItems_AreOneStep_AndTakeNothingNeedless()
    {
        _w.Present.Add(Annora);
        _w.Respond["ask annora gift"] = () => _w.ServerFlags[GiftFlag] = 1;

        QuestRunPreview preview = await _w.Runner.PreviewAsync(GiftFlag, 0);
        Assert.True(preview.CanStart);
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
        _w.Respond["ask annora return"] = () => { _w.Line(Responses[2].Line); _w.Carry("sealed letter"); };

        await _w.Runner.StartAsync(RingFlag, 0);
        _w.WalkThere();                       // to Annora
        _w.Wait(Settle);
        _w.WalkThere();                       // to the lever
        _w.Wait(Settle);
        _w.Carry("sealed letter", "silver ring");   // bought on the walk back
        _w.WalkThere();                       // back to Annora
        _w.Wait(Settle);

        Assert.Equal(new[] { "ask annora quest", "pull lever", "ask annora return" }, _w.Sent);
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
        _w.Carry("sealed letter", "silver ring");   // bought on the walk back
        _w.WalkThere();                       // back to Annora
        _w.Wait(Settle);
        _w.Carry("sealed letter");            // the fresh `i` the run asks for: the ring is gone
        _w.Wait(Settle);

        Assert.Equal(new[] { "ask annora quest", "pull lever", "ask annora return" }, _w.Sent);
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

}
