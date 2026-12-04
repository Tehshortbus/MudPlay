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
