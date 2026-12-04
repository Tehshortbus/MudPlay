using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MudPlay.Game.Quests;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// QuestStepGraph drafts an ordered, followable step
// checklist for a quest flag from its TBInfo chains. Cases reproduce the
// real data-v1.11p shapes: a verb-led chain exposes its player command, a
// guard-led chain does not; the checkitem→takeitem→giveitem
// turn-in flow is surfaced; chains order by give-step; a line repeated verbatim
// collapses to one entry while lines that differ in their script stay apart, and
// the draft folds them back; and a chain belongs to the flag its terminal
// giveability grants. Synthetic seeded caches keep it deterministic and
// CI-portable.
public sealed class QuestStepGraphTests : IDisposable
{
    private readonly string _root;

    public QuestStepGraphTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "mudplay-queststep-tests-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* best-effort cleanup */ }
    }

    // Seeds a TBInfo table from (Action, CalledFrom) chains and activates the set.
    private GameDataCache CacheWith(params (string Action, string? CalledFrom)[] chains)
    {
        string dir = Path.Combine(_root, "test-set");
        Directory.CreateDirectory(dir);
        var rows = chains.Select(c => new Dictionary<string, object?>
        {
            ["Action"] = c.Action,
            ["Called From"] = c.CalledFrom,
        }).ToArray();
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), JsonSerializer.Serialize(rows));
        GameDataCache cache = new(_root);
        cache.SwitchSet("test-set");
        return cache;
    }

    // Seeds Monsters and numbered TBInfo blocks (Number, Action, CalledFrom): the shape of an
    // NPC's keyword block and the blocks that hang off it, which the ask resolution walks.
    private GameDataCache CacheWithBlocks(
        (int Number, string Name)[] monsters, params (int Number, string Action, string? CalledFrom)[] blocks)
    {
        string dir = Path.Combine(_root, "test-set");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "Monsters.json"), JsonSerializer.Serialize(
            monsters.Select(m => new Dictionary<string, object?> { ["Number"] = m.Number, ["Name"] = m.Name })));
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), JsonSerializer.Serialize(
            blocks.Select(b => new Dictionary<string, object?>
            {
                ["Number"] = b.Number,
                ["Action"] = b.Action,
                ["Called From"] = b.CalledFrom,
            })));
        GameDataCache cache = new(_root);
        cache.SwitchSet("test-set");
        return cache;
    }

    [Fact]
    public void Build_NoTbInfoTable_ReturnsEmpty()
    {
        Directory.CreateDirectory(Path.Combine(_root, "test-set"));
        GameDataCache cache = new(_root);
        cache.SwitchSet("test-set");

        Assert.Empty(QuestStepGraph.Build(cache, flag: 50));
    }

    [Fact]
    public void Build_GuardLedChain_SurfacesItemsButNoCommand()
    {
        // Flag 50 (MageBane): the chain leads with a failability guard, so it's
        // reached by dialogue branch — no player command, location is the anchor.
        GameDataCache cache = CacheWith(
            ("failability 50 850:class 2:minlevel 15 851:giveability 50 1:giveitem 646:text 400", "Textblock #398"));

        QuestStep step = Assert.Single(QuestStepGraph.Build(cache, 50));
        Assert.Equal(1, step.Order);
        Assert.Null(step.Command);
        Assert.Equal("Textblock #398", step.Location);
        Assert.Equal(new[] { 646 }, step.GrantedItems);
        Assert.Empty(step.TurnInItems);
        Assert.Empty(step.RequiredItems);
    }

    [Fact]
    public void Build_VerbLedChain_ExposesPlayerCommand()
    {
        // Flag 125 (Ice Sorceress): "sit throne" leads, so it's the command; the
        // give-step orders the step.
        GameDataCache cache = CacheWith(
            ("sit throne:nomonsters 1093:checkability 125 1:testability 125 1:minlevel 15 3383:addexp 750000:giveability 125 2:message 233",
             "Room 10/245"));

        QuestStep step = Assert.Single(QuestStepGraph.Build(cache, 125));
        Assert.Equal(2, step.Order);
        Assert.Equal("sit throne", step.Command);
        Assert.Equal("Room 10/245", step.Location);
    }

    [Fact]
    public void Build_TurnInFlow_CapturesCheckTakeGiveItems()
    {
        // Flag 126 step 6: prove the item you were sent for, hand it over, get the
        // reward — checkitem 622, takeitem 622, giveitem 642.
        GameDataCache cache = CacheWith(
            ("goodaligned -51 801:testability 126 5:checkability 126 5:checkitem 622 3208:takeitem 622:giveability 126 6:giveitem 642:addexp 150000:text 354",
             "Textblock #352"));

        QuestStep step = Assert.Single(QuestStepGraph.Build(cache, 126));
        Assert.Equal(6, step.Order);
        Assert.Equal(new[] { 622 }, step.RequiredItems);
        Assert.Equal(new[] { 622 }, step.TurnInItems);
        Assert.Equal(new[] { 642 }, step.GrantedItems);
    }

    [Fact]
    public void Build_OrdersByGiveStep()
    {
        GameDataCache cache = CacheWith(
            ("go altar:giveability 133 9", "Room 1/3"),
            ("giveability 133 1", "Room 1/1"),
            ("giveability 133 5", "Room 1/2"));

        int[] order = QuestStepGraph.Build(cache, 133).Select(s => s.Order).ToArray();
        Assert.Equal(new[] { 1, 5, 9 }, order);
    }

    [Fact]
    public void Build_KeywordLeadingStraightToTheStep_IsAskedOfTheNpc()
    {
        // Anomaly's one-level dispatch: Chancellor Annora's greeting block lists
        // `seal:11527`, and block 11527, the guard-led step, is called from that block.
        const string script = "goodaligned -51:checkability 126 36:testability 126 36:addexp 165000000:giveability 126 37:text 11497";
        GameDataCache cache = CacheWithBlocks(
            new[] { (244, "Chancellor Annora") },
            (11533, "seal:11527\nvolcano:11528", "Monster #244"),
            (11527, script, "Textblock #11533"));

        QuestStep step = Assert.Single(QuestStepGraph.Build(cache, 126));

        Assert.Equal(37, step.Order);
        Assert.Equal("ask chancellor annora seal", step.Command);
        Assert.Equal("Monster #244", step.Location);
        Assert.Equal(script, step.Script);
    }

    [Fact]
    public void Build_KeywordLeadingThroughATextblock_IsStillAskedOfTheNpc()
    {
        GameDataCache cache = CacheWithBlocks(
            new[] { (245, "Keeper") },
            (12000, "crystal:12010", "Monster #245"),
            (12010, "text:12011", "Textblock #12000"),
            (12011, "checkability 160 1:testability 160 1:giveability 160 2", "Textblock #12010"));

        QuestStep step = Assert.Single(QuestStepGraph.Build(cache, 160));

        Assert.Equal("ask keeper crystal", step.Command);
        Assert.Equal("Monster #245", step.Location);
    }

    [Fact]
    public void Build_AutoShownKeywordLeadingStraightToTheStep_IsNoAsk()
    {
        // The NPC shows `text` by itself, so there is nothing for the player to ask.
        GameDataCache cache = CacheWithBlocks(
            new[] { (246, "Herald") },
            (12100, "text:12101", "Monster #246"),
            (12101, "checkability 161 1:testability 161 1:giveability 161 2", "Textblock #12100"));

        QuestStep step = Assert.Single(QuestStepGraph.Build(cache, 161));

        Assert.Null(step.Command);
        Assert.Equal("Textblock #12100", step.Location);
    }

    [Fact]
    public void Build_GatherStepBehindAKeyword_IsAskedOfTheNpc()
    {
        // The hand-over a keyword runs is drafted as the ask that brings it, ahead of the
        // hand-in that takes the item.
        GameDataCache cache = CacheWithBlocks(
            new[] { (247, "Quartermaster") },
            (12200, "supplies:12201", "Monster #247"),
            (12201, "checkability 208 1:testability 208 1:failitem 3643:giveitem 3643", "Textblock #12200"),
            (12202, "hand over:checkability 208 1:checkitem 3643 9271:takeitem 3643:giveability 208 2", "Room 3/3"));

        QuestStep gather = Assert.Single(QuestStepGraph.Build(cache, 208), s => s.Gathers);

        Assert.Equal("ask quartermaster supplies", gather.Command);
        Assert.Equal("Monster #247", gather.Location);
        Assert.Equal(2, gather.Order);
    }

    [Fact]
    public void Build_FoldsAChainRepeatedVerbatim_ButNotOneThatDiffersInItsScript()
    {
        // The two real flag-125 chains differ only in their guard style (failability
        // vs checkability/testability): they read alike, yet are two steps, each with its
        // own script. A line the room's block repeats word for word folds into one.
        const string failability = "sit throne:failability 125:minlevel 15 3383:addexp 750000:addability 2 1:giveability 125 2:message 233";
        const string checkability = "sit throne:checkability 125 1:testability 125 1:minlevel 15 3383:addexp 750000:giveability 125 2:message 3384";
        GameDataCache cache = CacheWith(
            (failability, "Room 10/245"),
            (checkability, "Room 10/245"),
            (checkability, "Room 10/245"));

        Assert.Equal(new[] { failability, checkability }, QuestStepGraph.Build(cache, 125).Select(s => s.Script));
    }

    [Fact]
    public void Build_StepCarriesTheScriptLineItWasBuiltFrom()
    {
        // On every axis a step keeps its line as the data writes it, without the space
        // round it: a flag-advancing line, a value-axis line, and a gather line.
        const string advance = "sit throne:failability 125:giveability 125 2";
        const string climb = "turn key:checkability 50 1:addability 50 1:giveitem 300";
        const string hand = "checkability 208 1:testability 208 1:failitem 3643:giveitem 3643";
        const string take = "checkability 208 1:checkitem 3643 9271:takeitem 3643:giveability 208 2";
        GameDataCache cache = CacheWith(
            (advance + "\r", "Room 10/245"),
            (climb, "Room 2/2"),
            (hand, "Spell #5519"),
            ("  " + take, "Textblock #5215"));

        Assert.Equal(advance, Assert.Single(QuestStepGraph.Build(cache, 125)).Script);
        Assert.Equal(climb, Assert.Single(QuestStepGraph.Build(cache, 50, byAbilityValue: true)).Script);
        Assert.Equal(new[] { hand, take }, QuestStepGraph.Build(cache, 208).Select(s => s.Script));
    }

    [Fact]
    public void Draft_ListsOneStepForLinesThatDifferOnlyInTheirScript()
    {
        // Two class lines of one hand-in read the same: the value axis keeps every step it
        // is given, so the draft itself must fold the pair, and a line written twice.
        GameDataCache cache = CacheWith(
            ("ring bell:class 1:checkability 50 1:addability 50 1:giveitem 100", "Room 1/1"),
            ("ring bell:class 2:checkability 50 1:addability 50 1:giveitem 100", "Room 1/1"),
            ("ring bell:class 2:checkability 50 1:addability 50 1:giveitem 100", "Room 1/1"));

        IReadOnlyList<QuestStep> steps = QuestStepGraph.Build(cache, 50, byAbilityValue: true);

        Assert.Equal(2, steps.Count);
        Assert.Single(QuestItemGathering.Draft(cache, steps, byAbilityValue: true, givers: null, drops: null));
    }

    [Fact]
    public void AChainThatSetsTwoFlags_IsAStepOfEach_AtTheValueItSetsThatFlagTo()
    {
        // Anomaly's second alignment hand-in ends `giveability 128 4:giveability 251 1` for
        // seven of the classes (the weapon voucher). Read as the last flag's alone, the
        // hand-in was no step of the quest for them, and a run planned the pledge instead.
        GameDataCache cache = CacheWith(
            ("giveability 125 1:giveability 130 2", "Room 2/2"));

        Assert.Equal(1, Assert.Single(QuestStepGraph.Build(cache, 125)).Order);
        Assert.Equal(2, Assert.Single(QuestStepGraph.Build(cache, 130)).Order);
        Assert.Empty(QuestStepGraph.Build(cache, 131));
    }

    [Fact]
    public void Build_ByAbilityValue_OrdersStepsByClimbedValue_AndFoldsValueZeroGate()
    {
        // MageBane (flag 50) value-ladder: the default give-step path can't see the
        // addability-advanced tiers, but byAbilityValue walks them. The grant sits at
        // value 1, each `addability 50 1` climbs one tier (its Order is the value it
        // lands on), and the `checkability 50 0` witchhunter-only gate folds to value 1
        // rather than ordering at 0.
        GameDataCache cache = CacheWith(
            ("ask sword:giveability 50 1:giveitem 100", "Room 1/1"),
            ("show key:checkability 50 0:giveitem 200", "Room 1/2"),
            ("turn key:checkability 50 1:addability 50 1:giveitem 300", "Room 2/2"),
            ("open door:checkability 50 2:addability 50 1:giveitem 400", "Room 3/3"),
            ("slay draka:checkability 50 3:addability 50 1:giveitem 500", "Room 4/4"));

        int[] orders = QuestStepGraph.Build(cache, 50, byAbilityValue: true).Select(s => s.Order).ToArray();
        Assert.Equal(new[] { 1, 1, 2, 3, 4 }, orders);
    }

    [Fact]
    public void Build_ByAbilityValue_KeepsDistinctStepsSharingOneValue()
    {
        // Two distinct chains both gate on value 1 (different commands/rooms) — on the
        // value axis they share Order 1 but are not the same step, so both survive (the
        // give-step dedup only folds a step echoed verbatim from many rooms).
        GameDataCache cache = CacheWith(
            ("ask sword:giveability 50 1:giveitem 100", "Room 1/1"),
            ("read note:checkability 50 1:giveitem 200", "Room 1/2"));

        QuestStep[] steps = QuestStepGraph.Build(cache, 50, byAbilityValue: true).ToArray();
        Assert.Equal(2, steps.Length);
        Assert.All(steps, s => Assert.Equal(1, s.Order));
    }

    // A chain is passed over unread when the flag's digits are nowhere in it. The
    // digits are also there in a longer number, in another directive's argument and
    // in a flag written with leading zeros: the first two are no step, the last is.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Build_OnlyTheFlagItselfMakesAStep(bool byAbilityValue)
    {
        GameDataCache cache = CacheWith(
            ("sit throne:giveability 50 1:giveitem 100", "Room 1/1"),
            ("touch altar:giveability 150 1:giveitem 50", "Room 1/2"),
            ("pull lever:giveability 505 1:giveitem 300", "Room 1/3"),
            ("read sign:giveability 050 2:giveitem 400", "Room 1/4"),
            ("open box:giveability 7 1:giveitem 500\nring bell:giveability 50 3:giveitem 600", "Room 1/5"),
            ("light lamp:giveability 7 1:giveitem 700", "Room 1/6"));

        string?[] commands = QuestStepGraph.Build(cache, 50, byAbilityValue).Select(s => s.Command).ToArray();

        Assert.Equal(new[] { "sit throne", "read sign", "ring bell" }, commands);
    }
}
