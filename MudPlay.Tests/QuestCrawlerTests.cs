using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MudPlay.Game.Calculators;
using MudPlay.Game.Quests;
using MudPlay.Services;
using MudPlay.ViewModels.CharacterWorkshop;
using Xunit;

namespace MudPlay.Tests;

// QuestCrawler discovers quests and their rewards from
// TBInfo chains. Discovery is data-driven: every giveability target
// is a quest, including skill grants (Smash 32, Meditate 187, Perfect Stealth 186);
// the only number-based notion is gone. Cases reproduce shapes verified against
// real data-v1.11p: single-part quests key to step 0; a flag whose give/test/check
// minlevel gates form a strict per-level staircase splits into level tiers (the
// test/check gates surface tiers the give gates alone miss) while per-class variants
// of one step and non-monotonic gate sets stay single-part; addability off
// the quest-flag set are stat rewards and
// resolve to the requested class with a no-class default; giveitem never
// taken back is a keeper award. Synthetic seeded caches keep it deterministic and
// CI-portable, matching ClassCapabilitiesTests.
public sealed class QuestCrawlerTests : IDisposable
{
    private readonly string _root;

    public QuestCrawlerTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "mudplay-questcrawl-tests-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* best-effort cleanup */ }
    }

    // Seeds a TBInfo table (one Action string per chain) into a set and activates it.
    private GameDataCache CacheWithTbInfo(params string[] actions)
    {
        string dir = Path.Combine(_root, "test-set");
        Directory.CreateDirectory(dir);
        var rows = actions.Select(a => new Dictionary<string, object> { ["Action"] = a }).ToArray();
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), JsonSerializer.Serialize(rows));
        GameDataCache cache = new(_root);
        cache.SwitchSet("test-set");
        return cache;
    }

    // Seeds TBInfo plus a Classes name table so QuestTextFormatter.Requirements can
    // render class names (not #id fallbacks) alongside their per-class level gates.
    private GameDataCache CacheWithTbInfoAndClasses((int Number, string Name)[] classes, params string[] actions)
    {
        string dir = Path.Combine(_root, "test-set");
        Directory.CreateDirectory(dir);
        var tb = actions.Select(a => new Dictionary<string, object> { ["Action"] = a }).ToArray();
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), JsonSerializer.Serialize(tb));
        var cls = classes.Select(c => new Dictionary<string, object> { ["Number"] = c.Number, ["Name"] = c.Name }).ToArray();
        File.WriteAllText(Path.Combine(dir, "Classes.json"), JsonSerializer.Serialize(cls));
        GameDataCache cache = new(_root);
        cache.SwitchSet("test-set");
        return cache;
    }

    private static CrawledQuest Find(IReadOnlyList<CrawledQuest> all, int flag, int step) =>
        all.Single(q => q.Flag == flag && q.Step == step);

    [Fact]
    public void Crawl_NoTbInfoTable_ReturnsEmpty()
    {
        Directory.CreateDirectory(Path.Combine(_root, "test-set"));
        GameDataCache cache = new(_root);
        cache.SwitchSet("test-set");

        Assert.Empty(QuestCrawler.Crawl(cache, classId: null));
    }

    [Fact]
    public void Crawl_SingleFlagQuest_EmitsStepZeroWithClasslessBonus()
    {
        // Flag 125 (Ice Sorceress): a single reward chain, no class branch.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo("giveability 125 2:minlevel 15:addability 2 1"), classId: 7);

        CrawledQuest q = Assert.Single(quests);
        Assert.Equal(125, q.Flag);
        Assert.Equal(0, q.Step);              // single-part quest keys to step 0
        Assert.Equal(15, q.RequiredLevel);
        Assert.Equal(new[] { new QuestBonus(2, 1) }, q.Bonuses);
        Assert.Empty(q.AwardItems);
    }

    [Fact]
    public void Crawl_GateOnlyFlag_EmitsQuestWithoutReward()
    {
        // Flag 133 (Phoenix) reduced to gate steps with no reward: still a quest.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "giveability 133 1",
                "giveability 133 5",
                "giveability 133 9"), classId: null);

        CrawledQuest q = Assert.Single(quests);
        Assert.Equal(133, q.Flag);
        Assert.Equal(0, q.Step);
        Assert.Equal(0, q.RequiredLevel);
        Assert.Empty(q.Bonuses);
        Assert.Empty(q.AwardItems);
    }

    [Fact]
    public void Crawl_SkillGiveability_IsDiscoveredAsQuest()
    {
        // giveability 32 1 is Smash, granted by an NPC after a turn-in — that makes
        // it a quest, not something to filter out. The level gate resolves per class.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "class 1:minlevel 22:takeitem 1247:giveability 32 1",
                "class 2:minlevel 20:takeitem 1247:giveability 32 1"), classId: 2);

        CrawledQuest q = Assert.Single(quests);
        Assert.Equal(32, q.Flag);
        Assert.Equal(0, q.Step);            // per-class minlevels share one step → single-part
        Assert.Equal(20, q.RequiredLevel);  // class 2's gate
        Assert.Empty(q.Bonuses);
        Assert.Empty(q.AwardItems);         // the turn-in token is taken back, not kept
    }

    [Fact]
    public void Crawl_PerClassSkillQuest_ResolvesViewingClassGate_NotGlobalMinimum()
    {
        // Meditate (flag 187): a class-restricted skill quest gated per class — an
        // intro `minlevel 20` shared by every branch, then a per-class `minlevel`; the
        // game enforces both, so the higher is the requirement. Only Paladin(3)/Cleric(4)/Priest(5)
        // can learn it here. The viewing class must see *its own* gate; a class outside
        // the list — or no class at all — must see no gate, never the global minimum of
        // the other classes' gates (which would surface a misleading "Level 20" on a
        // Warrior who can't meditate).
        string[] chains =
        {
            "check class:class 3:minlevel 20 2614:takeitem 1351:addexp 5000:minlevel 27:failability 187:giveability 187 1",
            "check class:class 4:minlevel 20 2614:takeitem 1351:addexp 5000:minlevel 23:failability 187:giveability 187 1",
            "check class:class 5:minlevel 20 2614:takeitem 1351:addexp 5000:minlevel 20:failability 187:giveability 187 1",
        };

        Assert.Equal(27, Find(QuestCrawler.Crawl(CacheWithTbInfo(chains), classId: 3), 187, 0).RequiredLevel);
        Assert.Equal(20, Find(QuestCrawler.Crawl(CacheWithTbInfo(chains), classId: 5), 187, 0).RequiredLevel);

        // Warrior(1) is excluded → no applicable gate (not the others' min of 20).
        Assert.Equal(0, Find(QuestCrawler.Crawl(CacheWithTbInfo(chains), classId: 1), 187, 0).RequiredLevel);
        // Classless default profile → no gate either.
        Assert.Equal(0, Find(QuestCrawler.Crawl(CacheWithTbInfo(chains), classId: null), 187, 0).RequiredLevel);
    }

    [Fact]
    public void Crawl_ChainWithTwoLevelGates_RequiresTheHigher_WhicheverComesFirst()
    {
        // Paradigm's Meditate block: every class repeats one number in both gates except
        // class 15, whose chain reads `minlevel 27` then `minlevel 23`. The game stops a
        // chain at the first gate the character is below, so that class needs 27 — reading
        // the later number announced the quest four levels early (report
        // paradigm-20260925-123004).
        string[] chains =
        {
            "check class:class 4:minlevel 23 2614:takeitem 1351:message 2639:message 2640:addexp 5000:minlevel 23:failability 187:giveability 187 1:text 9026",
            "check class:class 15:minlevel 27 2614:takeitem 1351:message 2639:message 2640:addexp 5000:minlevel 23:failability 187:giveability 187 1:failitem 3314:giveitem 3314:text 9026",
        };

        CrawledQuest mystic = Find(QuestCrawler.Crawl(CacheWithTbInfo(chains), classId: 15), 187, 0);
        Assert.Equal(27, mystic.RequiredLevel);
        Assert.Equal(27, mystic.ClassLevels![15]);
        Assert.Equal(23, mystic.ClassLevels[4]);

        Assert.Equal(23, Find(QuestCrawler.Crawl(CacheWithTbInfo(chains), classId: 4), 187, 0).RequiredLevel);
    }

    [Fact]
    public void Crawl_TierLadder_ReadsTheHigherOfTwoGatesInOneChain()
    {
        // The middle chain's own gate is 20; a lower number later in it doesn't relax
        // that, so the flag keeps three tiers rather than folding the middle one into L10.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "minlevel 10:giveability 126 4",
                "minlevel 20:giveability 126 7:minlevel 10",
                "minlevel 30:giveability 126 10"),
            classId: null);

        Assert.Equal(new[] { 10, 20, 30 }, quests.Where(q => q.Flag == 126).Select(q => q.RequiredLevel).OrderBy(l => l));
    }

    [Fact]
    public void Crawl_ValueLadder_ReadsTheHigherOfTwoGatesInOneChain()
    {
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "class 2:minlevel 15:giveability 50 1:giveitem 100",
                "class 2:checkability 50 1:addability 50 1:giveitem 300",
                "class 2:minlevel 50:checkability 50 2:addability 50 1:minlevel 40:giveitem 500"),
            classId: 2);

        Assert.Equal(new[] { 15, 50 }, quests.Where(q => q.Flag == 50).OrderBy(q => q.Step).Select(q => q.RequiredLevel));
    }

    [Fact]
    public void Crawl_AddabilityIntoQuestFlag_IsProgressNotReward()
    {
        // addability 50 targets a discovered quest flag → progress marker, filtered;
        // addability 4 (max damage) is off the flag set → a real stat reward.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo("giveability 50 1:addability 50 1:addability 4 1"), classId: null);

        CrawledQuest q = Assert.Single(quests);
        Assert.Equal(50, q.Flag);
        Assert.Equal(new[] { new QuestBonus(4, 1) }, q.Bonuses);
    }

    [Fact]
    public void Crawl_KeeperItem_SurfacedAsAward_TurnInTokenExcluded()
    {
        // Flag 130: hand over item 499 (turn-in token), keep items 406 and 431 (the
        // rewards) plus a stat — only the kept items become awards.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "takeitem 499:giveitem 406:giveitem 431:minlevel 15:giveability 130 2:addability 22 3"),
            classId: null);

        CrawledQuest q = Assert.Single(quests);
        Assert.Equal(130, q.Flag);
        Assert.Equal(new[] { 406, 431 }, q.AwardItems);
        Assert.Equal(new[] { new QuestBonus(22, 3) }, q.Bonuses);
    }

    [Fact]
    public void Crawl_LastGiveabilityWins()
    {
        // A chain that grants two flags terminally grants the last one, so the reward
        // attaches to 130 and 125 is not discovered from this chain.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo("giveability 125 1:giveability 130 2:addability 22 3"), classId: null);

        CrawledQuest q = Assert.Single(quests);
        Assert.Equal(130, q.Flag);
        Assert.Equal(new[] { new QuestBonus(22, 3) }, q.Bonuses);
    }

    [Fact]
    public void Crawl_PerClassMinlevelVariants_StayOneQuest()
    {
        // Meditate (187): every class takes the same step 1, differing only in the
        // level gate — one minlevel band, not many, so it stays a single-part quest.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "class 3:minlevel 27:takeitem 1351:giveability 187 1",
                "class 5:minlevel 20:takeitem 1351:giveability 187 1",
                "class 6:minlevel 23:takeitem 1351:giveability 187 1"), classId: 5);

        CrawledQuest q = Assert.Single(quests);
        Assert.Equal(187, q.Flag);
        Assert.Equal(0, q.Step);
        Assert.Equal(20, q.RequiredLevel);
    }

    [Fact]
    public void Crawl_MultiPartFlag_SplitsIntoMinlevelBands()
    {
        // Flag 126 (Good Alignment) reduced to four giveability minlevel gates climbing
        // across give-steps → four tier quests. The lone reward group (give-step 8)
        // falls in the L20 band by the nearest milestone at/before its step (give-step
        // 7 = L20), even though its own chains declare no minlevel. (The real set has a
        // fifth tier surfaced only by the test/check gates; see the ladder-refines test.)
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "giveability 126 4:minlevel 10",
                "giveability 126 7:minlevel 20",
                "giveability 126 10:minlevel 30",
                "giveability 126 18:minlevel 40",
                "giveability 126 8:addability 4 1",
                "class 6:giveability 126 8:addability 117 6:addability 118 6:addability 27 1:addability 69 4"),
            classId: 6);

        Assert.Equal(new[] { 10, 20, 30, 40 }, quests.Where(q => q.Flag == 126).Select(q => q.Step).OrderBy(s => s));
        Assert.Empty(Find(quests, 126, 10).Bonuses);
        Assert.Empty(Find(quests, 126, 30).Bonuses);
        Assert.Empty(Find(quests, 126, 40).Bonuses);

        CrawledQuest band2 = Find(quests, 126, 20);
        Assert.Equal(20, band2.RequiredLevel);
        Assert.Equal(
            new[] { new QuestBonus(117, 6), new QuestBonus(118, 6), new QuestBonus(27, 1), new QuestBonus(69, 4) },
            band2.Bonuses);
    }

    [Fact]
    public void Crawl_MultiPartReward_ResolvesClassDefaultWhenNoBranch()
    {
        // Same 126 structure, but resolve for a class with no specific branch
        // (Warrior=1) and for the no-class request — both get the default bonus.
        string[] tbinfo =
        {
            "giveability 126 4:minlevel 10",
            "giveability 126 7:minlevel 20",
            "giveability 126 10:minlevel 30",
            "giveability 126 18:minlevel 40",
            "giveability 126 8:addability 4 1",
            "class 6:giveability 126 8:addability 117 6:addability 118 6:addability 27 1:addability 69 4",
        };

        Assert.Equal(
            new[] { new QuestBonus(4, 1) },
            Find(QuestCrawler.Crawl(CacheWithTbInfo(tbinfo), classId: 1), 126, 20).Bonuses);
        Assert.Equal(
            new[] { new QuestBonus(4, 1) },
            Find(QuestCrawler.Crawl(CacheWithTbInfo(tbinfo), classId: null), 126, 20).Bonuses);
    }

    [Fact]
    public void Crawl_MultiPartReward_BandFromDeclaredMinlevel_WhenClassChainOmitsIt()
    {
        // Flag 128 (Evil) structure: the reward group sits at give-step 4, above the
        // L10 gate (give-step 3) — the nearest-milestone rule alone would mis-band it
        // to L10. The default reward declares its own minlevel 20, so the whole group
        // (including the class-5 chain that omits minlevel) lands in the L20 band.
        string[] tbinfo =
        {
            "giveability 128 3:minlevel 10",
            "giveability 128 13:minlevel 40",
            "giveability 128 4:minlevel 20:addability 4 1",
            "class 5:giveability 128 4:addability 69 10:addability 70 1",
        };

        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(CacheWithTbInfo(tbinfo), classId: 5);

        Assert.Equal(new[] { 10, 20, 40 }, quests.Where(q => q.Flag == 128).Select(q => q.Step).OrderBy(s => s));
        Assert.Empty(Find(quests, 128, 10).Bonuses);
        Assert.Empty(Find(quests, 128, 40).Bonuses);
        Assert.Equal(
            new[] { new QuestBonus(69, 10), new QuestBonus(70, 1) },
            Find(quests, 128, 20).Bonuses);
    }

    [Fact]
    public void Crawl_EveryGiveabilityChainClassGuarded_RestrictsToUnionOfClasses()
    {
        // Smash (32): both granting chains carry a `class N` guard → the quest is
        // class-restricted to the union {1,2}; race is unguarded → open to all races.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "class 1:minlevel 22:takeitem 1247:giveability 32 1",
                "class 2:minlevel 20:takeitem 1247:giveability 32 1"), classId: null);

        CrawledQuest q = Assert.Single(quests);
        Assert.Equal(new[] { 1, 2 }, q.ClassIds);
        Assert.Null(q.RaceIds);
    }

    [Fact]
    public void Crawl_AnyUnguardedRealGiveabilityChain_LeavesQuestOpenToAllClasses()
    {
        // One granting chain is class-guarded, another is unguarded but does real quest
        // work (a stat reward) → conservative rule keeps the quest open to everyone
        // (ClassIds null), since some genuine path needs no class.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "class 1:giveability 60 1",
                "giveability 60 2:addability 4 1"), classId: null);

        CrawledQuest q = Assert.Single(quests);
        Assert.Null(q.ClassIds);
        Assert.Null(q.RaceIds);
    }

    [Fact]
    public void Crawl_DegenerateContinuationChain_DoesNotUnrestrictAClassLockedQuest()
    {
        // Smash's real shape: every entry grant is class-guarded, plus a bare
        // `failability 32:giveability 32 1` re-grant node with no quest content — its class
        // gate lives upstream in the textblock flow the crawl can't see. That bare node must
        // NOT count as an "open to all" path (the bug that made Smash visible to every
        // class); the quest stays restricted to the union {1,2} of its real grants.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "class 1:minlevel 22:takeitem 1247:giveability 32 1",
                "class 2:minlevel 20:takeitem 1247:giveability 32 1",
                "failability 32:giveability 32 1"), classId: null);

        CrawledQuest q = Assert.Single(quests);
        Assert.Equal(new[] { 1, 2 }, q.ClassIds);
        Assert.Null(q.RaceIds);
    }

    [Fact]
    public void Crawl_UnguardedTurnInThatNeedsTheFlagHeld_KeepsTheEntryClassLock()
    {
        // Paradigm's Conquest1 (208): only classes 1–4 can be handed the flag, and the
        // turn-in that moves it to 2 has no class guard but runs only for a character
        // already holding it (`testability 208 1:checkability 208 1`). It must not open
        // the quest to every class — a Mystic was told it was available (report
        // paradigm-20261011-230844).
        IReadOnlyList<CrawledQuest> crawled = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "class 1:minlevel 45:failability 208:giveability 208 1:text 5210",
                "class 4:minlevel 45:failability 208:giveability 208 1:text 5210",
                "checkability 208 1:testability 208 1:checkitem 3643 9271:takeitem 3643:"
                + "giveability 208 2:addability 96 10:addability 4 1:text 5217"), classId: 15);

        CrawledQuest q = Assert.Single(crawled);
        Assert.Equal(new[] { 1, 4 }, q.ClassIds);
        Assert.Equal(0, q.RequiredLevel);
        Assert.True(QuestEligibilityResolver.IsIneligible(q, 15, null, null, false, false, false));
        Assert.Equal(45, QuestCrawler.Crawl(CacheWithTbInfo(
            "class 1:minlevel 45:failability 208:giveability 208 1",
            "checkability 208 1:testability 208 1:takeitem 3643:giveability 208 2:addability 4 1"), classId: 1)
            .Single().RequiredLevel);
    }

    [Fact]
    public void Crawl_CheckAfterTheLineSetsTheFlag_IsNotAHeldGate()
    {
        // The She-Dragon ruby shape: the line sets the flag and only then checks it, so
        // it is an entry anyone can run, and leaves the quest open.
        IReadOnlyList<CrawledQuest> crawled = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "class 1:minlevel 35:giveability 131 1",
                "touch ruby:minlevel 35 541:failability 131:giveability 131 3:checkability 131 3:testability 131 3:addability 58 1"),
            classId: null);

        Assert.Null(Assert.Single(crawled).ClassIds);
    }

    [Fact]
    public void Crawl_EveryGiveabilityChainRaceGuarded_RestrictsToUnionOfRaces()
    {
        // A race-locked quest: every granting chain carries a `race N` guard → restricted
        // to the union {13}; class is unguarded → open to all classes.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "race 13:minlevel 5:giveability 57 1",
                "race 13:minlevel 5:giveability 57 2"), classId: null);

        CrawledQuest q = Assert.Single(quests);
        Assert.Null(q.ClassIds);
        Assert.Equal(new[] { 13 }, q.RaceIds);
    }

    [Fact]
    public void Crawl_UnrestrictedQuest_HasNullClassAndRaceSets()
    {
        // A plain single-part quest with no class/race guard anywhere → open to all.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo("giveability 125 2:minlevel 15:addability 2 1"), classId: null);

        CrawledQuest q = Assert.Single(quests);
        Assert.Null(q.ClassIds);
        Assert.Null(q.RaceIds);
    }

    [Fact]
    public void Crawl_MultiClassSkillQuest_PopulatesPerClassLevels()
    {
        // Smash (32): both granting chains are class-guarded and each carries its own
        // minlevel — the per-class gate map surfaces so "Requires: Classes …" can show
        // each class's distinct unlock level (Warrior-22, Mystic-20), the point of a
        // multi-class ability quest.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "class 1:minlevel 22:takeitem 1247:giveability 32 1",
                "class 2:minlevel 20:takeitem 1247:giveability 32 1"), classId: null);

        CrawledQuest q = Assert.Single(quests);
        Assert.NotNull(q.ClassLevels);
        Assert.Equal(22, q.ClassLevels![1]);
        Assert.Equal(20, q.ClassLevels[2]);
    }

    [Fact]
    public void Crawl_UnrestrictedQuest_HasNullClassLevels()
    {
        // No class guard anywhere → no per-class gate map (nothing to append).
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo("giveability 125 2:minlevel 15:addability 2 1"), classId: null);

        Assert.Null(Assert.Single(quests).ClassLevels);
    }

    [Fact]
    public void Requirements_MultiClassQuest_AppendsEachClassLevel()
    {
        // End-to-end: a crawled multi-class ability quest renders its Requirements line
        // with each class's own gate appended ("Warrior-22, Mystic-20"), not bare names.
        GameDataCache cache = CacheWithTbInfoAndClasses(
            new[] { (1, "Warrior"), (2, "Mystic") },
            "class 1:minlevel 22:takeitem 1247:giveability 32 1",
            "class 2:minlevel 20:takeitem 1247:giveability 32 1");

        CrawledQuest q = Assert.Single(QuestCrawler.Crawl(cache, classId: null));
        Assert.Equal("Classes: Warrior-22, Mystic-20", QuestTextFormatter.Requirements(cache, q));
    }

    [Fact]
    public void Crawl_MultiPartFlag_PropagatesRestrictionToEveryBand()
    {
        // A class-guarded multi-part flag: each band inherits the same {3,6} restriction.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "class 3:giveability 150 4:minlevel 10",
                "class 6:giveability 150 7:minlevel 20",
                "class 3:giveability 150 10:minlevel 30",
                "class 6:giveability 150 18:minlevel 40"), classId: null);

        Assert.Equal(new[] { 10, 20, 30, 40 }, quests.Select(q => q.Step).OrderBy(s => s));
        Assert.All(quests, q => Assert.Equal(new[] { 3, 6 }, q.ClassIds));
    }

    [Fact]
    public void Crawl_MultiPartKeeperItems_AttachToTheirBand()
    {
        // A two-band flag where each band's reward step hands over a keeper item:
        // band L10 gives item 700, band L20 gives item 800 — each lands in its band.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "giveability 140 2:minlevel 10",
                "giveability 140 8:minlevel 20",
                "giveability 140 3:minlevel 10:giveitem 700",
                "giveability 140 9:minlevel 20:giveitem 800"),
            classId: null);

        Assert.Equal(new[] { 700 }, Find(quests, 140, 10).AwardItems);
        Assert.Equal(new[] { 800 }, Find(quests, 140, 20).AwardItems);
    }

    [Fact]
    public void Crawl_MultiPartFlag_NumbersBandsAndCarriesGiveStepRanges()
    {
        // Flag 126 (Good): milestones 4→L10, 7→L20, 10→L30, 18→L40. Bands number
        // 1..4 in ascending level order; each band's give-step range spans from its
        // own milestone step to one below the next band's — band 1 lowered to 1 to
        // absorb pre-first steps, the last band raised to int.MaxValue to absorb
        // every overflow step. This mirrors the bonus-banding (nearest-milestone) rule.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "giveability 126 4:minlevel 10",
                "giveability 126 7:minlevel 20",
                "giveability 126 10:minlevel 30",
                "giveability 126 18:minlevel 40"),
            classId: null);

        CrawledQuest b1 = Find(quests, 126, 10);
        CrawledQuest b2 = Find(quests, 126, 20);
        CrawledQuest b3 = Find(quests, 126, 30);
        CrawledQuest b4 = Find(quests, 126, 40);

        Assert.Equal(new[] { 1, 2, 3, 4 }, new[] { b1.BandOrdinal, b2.BandOrdinal, b3.BandOrdinal, b4.BandOrdinal });

        Assert.Equal((1, 6), (b1.StepRangeStart, b1.StepRangeEnd));
        Assert.Equal((7, 9), (b2.StepRangeStart, b2.StepRangeEnd));
        Assert.Equal((10, 17), (b3.StepRangeStart, b3.StepRangeEnd));
        Assert.Equal((18, int.MaxValue), (b4.StepRangeStart, b4.StepRangeEnd));
    }

    [Fact]
    public void Crawl_SinglePartQuest_HasNoBandOrdinalOrStepRange()
    {
        // A single-part quest carries no band identity: ordinal 0 and an empty (0,0)
        // step range, so StepLines emits every give-step unfiltered.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo("giveability 125 2:minlevel 15:addability 2 1"), classId: null);

        CrawledQuest q = Assert.Single(quests);
        Assert.Equal(0, q.BandOrdinal);
        Assert.Equal((0, 0), (q.StepRangeStart, q.StepRangeEnd));
    }

    [Fact]
    public void Crawl_TestabilityGates_AddTierTheGiveGatesMiss()
    {
        // Real alignment shape: the giveability minlevel gates stop at L40 (four tiers),
        // but a fifth tier (L50) is gate-kept only by a test/check progress chain with
        // no giveability of its own. The ladder is built from give+test+check gates
        // together, so the L50 tier appears — and its give-step range opens at the
        // test-gate step (19), with the prior tier's upper bound shifted down to 18.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "giveability 126 4:minlevel 10",
                "giveability 126 7:minlevel 20",
                "giveability 126 10:minlevel 30",
                "giveability 126 18:minlevel 40",
                "testability 126 19:checkability 126 19:minlevel 50"),
            classId: null);

        Assert.Equal(
            new[] { 10, 20, 30, 40, 50 },
            quests.Where(q => q.Flag == 126).Select(q => q.Step).OrderBy(s => s));

        CrawledQuest tier4 = Find(quests, 126, 40);
        CrawledQuest tier5 = Find(quests, 126, 50);
        Assert.Equal(5, tier5.BandOrdinal);
        Assert.Equal((18, 18), (tier4.StepRangeStart, tier4.StepRangeEnd));
        Assert.Equal((19, int.MaxValue), (tier5.StepRangeStart, tier5.StepRangeEnd));
    }

    [Fact]
    public void Crawl_SinglePartAward_IsFinalStepKeeperOnly_MidChainItemsAreQuestUse()
    {
        // Phoenix (133) shape: the chain hands a note (step 2), paper (step 3), rod
        // (step 7) and key (step 8) used along the way, then the phoenix feather at the
        // final step 9. Only the last keeper is the prize; the mid-chain items are
        // consumed, not awarded — so the award is the feather alone.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "giveability 133 2:giveitem 989",
                "giveability 133 3:giveitem 991",
                "giveability 133 7:giveitem 996",
                "giveability 133 8:giveitem 987",
                "giveability 133 9:giveitem 1000"),
            classId: null);

        CrawledQuest q = Assert.Single(quests);
        Assert.Equal(new[] { 1000 }, q.AwardItems);
        Assert.False(q.AwardsAbility);
    }

    [Fact]
    public void Crawl_SinglePartNoKeeperNoBonus_AwardsTheAbilityItself()
    {
        // Smash (32): the turn-in token is taken back and the quest grants no stat — the
        // reward *is* the Smash skill it teaches, so AwardsAbility flags the flag itself.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "class 1:minlevel 22:takeitem 1247:giveability 32 1",
                "class 2:minlevel 20:takeitem 1247:giveability 32 1"), classId: 2);

        CrawledQuest q = Assert.Single(quests);
        Assert.Empty(q.AwardItems);
        Assert.Empty(q.Bonuses);
        Assert.True(q.AwardsAbility);
    }

    // Anomaly's NagaQuest (220): no keeper, no stat, only exp. The flag marks the quest
    // done and is no skill, so the exp is the reward, not "NagaQuest".
    [Fact]
    public void Crawl_SinglePartWhoseFlagIsOnlyAMarker_AwardsNoAbility()
    {
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo("checkitem 4439 12838:takeitem 4439:addexp 10000000:giveability 220 1"), classId: null);

        CrawledQuest q = Assert.Single(quests);
        Assert.Empty(q.AwardItems);
        Assert.Empty(q.Bonuses);
        Assert.False(q.AwardsAbility);
        Assert.Equal(10_000_000, q.ExpAward);
    }

    [Fact]
    public void Crawl_SinglePartWithKeeper_DoesNotAwardAbility()
    {
        // A quest that hands a kept item is rewarded by that item, not the ability — the
        // ability-award signal stays off whenever a keeper (or a stat bonus) is present.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo("giveability 134 12:giveitem 1180"), classId: null);

        CrawledQuest q = Assert.Single(quests);
        Assert.Equal(new[] { 1180 }, q.AwardItems);
        Assert.False(q.AwardsAbility);
    }

    [Fact]
    public void Crawl_BoundaryStepReward_BandsToTheCompletedTier_NotTheOpeningOne()
    {
        // A keeper handed at a tier's own gate step marks that tier *unlocking*, so it
        // caps the tier just completed. Milestones 5→L10, 10→L20: the ring at give-step
        // 10 (where L20 opens) is the reward for finishing tier 1, banding to L10 — the
        // strictly-less rule, the fix for alignment rings landing a tier too high.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "giveability 200 5:minlevel 10",
                "giveability 200 10:minlevel 20",
                "giveability 200 10:giveitem 900"),
            classId: null);

        Assert.Equal(new[] { 900 }, Find(quests, 200, 10).AwardItems);
        Assert.Empty(Find(quests, 200, 20).AwardItems);
    }

    [Fact]
    public void Crawl_MultiPartBand_PrunesMidTierQuestUseItem_KeepsFinalStepAward()
    {
        // Evil (128) tier shape: within one band a cloth pouch (step 6) is used mid-tier
        // and the chest (step 12) is the tier's prize. Milestones 4→L10, 14→L20 put both
        // keepers in the L10 band (strictly-less of 14), but only the final-step keeper
        // survives — the pouch is dropped as quest-use, the chest is the award.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "giveability 128 4:minlevel 10",
                "giveability 128 14:minlevel 20",
                "giveability 128 6:giveitem 960",
                "giveability 128 12:giveitem 958"),
            classId: null);

        Assert.Equal(new[] { 958 }, Find(quests, 128, 10).AwardItems);
        Assert.Empty(Find(quests, 128, 20).AwardItems);
    }

    [Fact]
    public void Crawl_MultiPartBand_ClassResolvesFinalStepAward_DropsOtherClassVariants()
    {
        // Alignment tabard shape: at the band's final step every class is handed its own
        // cloak (1310=class 2 … 1314=class 6) alongside a generic tabard (1309). With
        // milestones 4→L10, 8→L20 the step-19 tabards all land in the L20 band. Crawled
        // for class 6, only that class's item survives — the generic and other classes'
        // variants drop, mirroring how a stat bonus resolves to one class.
        string[] tbinfo =
        {
            "giveability 126 4:minlevel 10",
            "giveability 126 8:minlevel 20",
            "giveability 126 19:giveitem 1309",
            "class 2:giveability 126 19:giveitem 1310",
            "class 6:giveability 126 19:giveitem 1314",
        };

        Assert.Equal(
            new[] { 1314 },
            Find(QuestCrawler.Crawl(CacheWithTbInfo(tbinfo), classId: 6), 126, 20).AwardItems);
        // No class request → the generic tabard is the default award.
        Assert.Equal(
            new[] { 1309 },
            Find(QuestCrawler.Crawl(CacheWithTbInfo(tbinfo), classId: null), 126, 20).AwardItems);
    }

    [Fact]
    public void Crawl_SinglePartQuest_SurfacesAddExpAward()
    {
        // Golden-egg (133) shape: the final give-step hands a keeper and grants exp. The
        // crawl surfaces the exp as the quest's ExpAward — a guide-only reward figure.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo("giveability 133 9:giveitem 1000:addexp 1500000"), classId: null);

        CrawledQuest q = Assert.Single(quests);
        Assert.Equal(1_500_000, q.ExpAward);
        Assert.Equal(new[] { 1000 }, q.AwardItems);
    }

    [Fact]
    public void Crawl_ExpAward_NotMultipliedAcrossClassVariants()
    {
        // The same completion exp fans out across per-class chains at one give-step; the
        // crawl counts it once (keyed on the step), not once per class variant.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "class 1:giveability 132 4:addexp 4000000",
                "class 2:giveability 132 4:addexp 4000000",
                "class 3:giveability 132 4:addexp 4000000"), classId: 2);

        CrawledQuest q = Assert.Single(quests);
        Assert.Equal(4_000_000, q.ExpAward);
    }

    // Crash-20261114-072453: MudRev hands 500,000,000 exp a step, and a quest's
    // steps summed past int's range threw on the background quest warm-up.
    [Fact]
    public void Crawl_ExpAward_PastIntRange_IsSummed()
    {
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "giveability 150 2:addexp 750000000",
                "giveability 150 5:addexp 750000000",
                "giveability 150 9:giveitem 1000:addexp 750000000:addexp 2500000000"),
            classId: null);

        Assert.Equal(4_750_000_000L, Assert.Single(quests).ExpAward);
    }

    [Fact]
    public void Crawl_MultiPartExp_AttachesToItsBand()
    {
        // Two tiers (give-step 3 @ L10, give-step 9 @ L20), each granting its own exp.
        // Each band reports only the addexp handed at its own give-step.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "giveability 140 3:minlevel 10:addexp 1000000",
                "giveability 140 9:minlevel 20:addexp 5000000"),
            classId: null);

        Assert.Equal(1_000_000, Find(quests, 140, 10).ExpAward);
        Assert.Equal(5_000_000, Find(quests, 140, 20).ExpAward);
    }

    [Fact]
    public void Crawl_QuestWithoutAddExp_HasZeroExpAward()
    {
        // A quest whose chain carries no addexp reports no exp reward (the Experience
        // line stays hidden), distinct from a quest that grants exp.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo("giveability 125 2:minlevel 15:addability 2 1"), classId: 7);

        Assert.Equal(0, Assert.Single(quests).ExpAward);
    }

    [Fact]
    public void Experience_FormatsThousandsSeparatedWithSuffix()
    {
        var q = new CrawledQuest(133, 0, 0, Array.Empty<QuestBonus>(), Array.Empty<int>(), ExpAward: 1_500_000);
        Assert.Equal("1,500,000 exp", QuestTextFormatter.Experience(q.ExpAward));

        var none = new CrawledQuest(133, 0, 0, Array.Empty<QuestBonus>(), Array.Empty<int>());
        Assert.Equal(string.Empty, QuestTextFormatter.Experience(none.ExpAward));
    }

    [Fact]
    public void Crawl_NonMonotonicGivestepGates_WithoutAddabilityAdvance_StaySinglePart()
    {
        // A flag whose give-step minlevel gates are step1@L15, step0@L35, step4@L50 —
        // ordered by level the steps go 1 → 0 → 4, not a strictly climbing staircase, so
        // it forms no give-step ladder. With no `addability <flag>` advance either it is
        // not a value ladder, so it stays single-part (one quest at step 0). (Real
        // MageBane *does* carry an addability advance and is a value ladder — see the
        // ability-value-ladder test below.)
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "giveability 70 1:minlevel 15",
                "checkability 70 0:minlevel 35",
                "checkability 70 4:minlevel 50"),
            classId: null);

        CrawledQuest q = Assert.Single(quests);
        Assert.Equal(70, q.Flag);
        Assert.Equal(0, q.Step);
        Assert.Equal(0, q.BandOrdinal);
        Assert.Equal(15, q.RequiredLevel);
    }

    [Fact]
    public void Crawl_AbilityValueLadder_BandsByDistinctLevelGatesNotPerValue()
    {
        // MageBane (flag 50, Witchhunter=class 2) shape: granted once at value 1 (the
        // dwarven witchhunter sword, L15), then climbed to 2, 3, 4 by relative
        // `addability 50 1` increments gated on the current value, finishing at L50. The
        // give-step staircase can't see this (the lone giveability sits at value 1, the
        // rest carry no giveability of their own), so it bands on the value axis — but by
        // the distinct *level gates* that axis carries, not one card per value. Only value 1
        // (L15) and value 4 (L50) carry a real minlevel, so the ladder is two tiers: the
        // ungated intermediate values 2–3 fold up into the L50 finish. The
        // `checkability 50 0:minlevel 35` witchhunter-only turn-in proxy (value 0) folds
        // into the entry band rather than forming a tier of its own.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "class 2:minlevel 15:giveability 50 1:giveitem 100",        // value 1 grant + sword, L15
                "class 2:checkability 50 0:minlevel 35:giveitem 200",       // value-0 turn-in folds to entry band
                "class 2:checkability 50 1:addability 50 1:giveitem 300",   // value 1 → 2 (ungated)
                "class 2:checkability 50 2:addability 50 1:giveitem 400",   // value 2 → 3 (ungated)
                "class 2:checkability 50 3:addability 50 1:minlevel 50:giveitem 500"), // value 3 → 4, L50
            classId: 2);

        CrawledQuest[] bands = quests.Where(q => q.Flag == 50).OrderBy(q => q.Step).ToArray();

        // Two tiers, not four: the entry sword tier (Step = boundary value 1) and the finish
        // tier (Step = boundary value 4). Values 2–3 carry no level gate so they fold up.
        Assert.Equal(new[] { 1, 4 }, bands.Select(b => b.Step));
        Assert.All(bands, b => Assert.True(b.ProgressByValue));
        Assert.Equal(new[] { 1, 2 }, bands.Select(b => b.BandOrdinal));

        // Entry tier is level-gated at 15 (the value-0 L35 turn-in folds in but doesn't
        // raise the entry level); the finish tier completes at L50.
        Assert.Equal(new[] { 15, 50 }, bands.Select(b => b.RequiredLevel));

        // The award is each tier's top-value keeper: the sword (value-1 grant) caps the
        // entry tier; the value-4 finish keeper caps the last. Lower-value turn-in tokens
        // (the value-0 item 200, the intermediate 300/400) are dropped.
        Assert.Equal(new[] { 100 }, bands[0].AwardItems);
        Assert.Equal(new[] { 500 }, bands[1].AwardItems);

        // Step-range covers each tier's value span so the followable-step draft walks the
        // same axis: the entry tier is just value 1; the finish tier sweeps value 2 up.
        Assert.Equal((1, 1), (bands[0].StepRangeStart, bands[0].StepRangeEnd));
        Assert.Equal((2, int.MaxValue), (bands[1].StepRangeStart, bands[1].StepRangeEnd));

        // Every granting chain is class-2 guarded → the whole ladder restricts to {2}.
        Assert.All(bands, b => Assert.Equal(new[] { 2 }, b.ClassIds));
    }

    // ----- alignment-gate detection (RequiredAlignment) -----

    [Fact]
    public void Crawl_GoodAlignedGate_TagsRequiredAlignmentGood()
    {
        // A goodaligned gate (no evilaligned) on the granting chain → Good-only quest.
        CrawledQuest q = Assert.Single(QuestCrawler.Crawl(
            CacheWithTbInfo("goodaligned -51 801:giveability 200 1:minlevel 15"), classId: null));
        Assert.Equal(AlignmentBucket.Good, q.RequiredAlignment);
    }

    [Fact]
    public void Crawl_EvilAlignedGate_TagsRequiredAlignmentEvil()
    {
        CrawledQuest q = Assert.Single(QuestCrawler.Crawl(
            CacheWithTbInfo("evilaligned 60 865:giveability 201 1:minlevel 15"), classId: null));
        Assert.Equal(AlignmentBucket.Evil, q.RequiredAlignment);
    }

    [Theory]
    [InlineData("goodability -51 3154:giveability 200 1:minlevel 15", 2, AlignmentBucket.Good)]
    [InlineData("evilaligned -50 839:goodability 29 839:giveability 200 1:minlevel 15", 2, AlignmentBucket.Neutral)]
    [InlineData("goodability -51 3154:giveability 200 1:minlevel 15", 1, null)]
    [InlineData("evilaligned -50 839:goodability 29 839:giveability 200 1:minlevel 15", 1, AlignmentBucket.Evil)]
    public void Crawl_GoodAbilityGate_ReadsAsGoodAligned_OffStock(string chain, int legit, AlignmentBucket? expected)
    {
        // Off Stock (Info's Legit 2) goodability is goodaligned, as Anomaly's engine reads it:
        // its first number is an evil-points ceiling, no ability the quest touches. Stock's
        // engine passes over the word, so there it gates nothing.
        Directory.CreateDirectory(Path.Combine(_root, "test-set"));
        File.WriteAllText(Path.Combine(_root, "test-set", "Info.json"), $$"""[ { "Legit": {{legit}} } ]""");
        CrawledQuest q = Assert.Single(QuestCrawler.Crawl(CacheWithTbInfo(chain), classId: null));
        Assert.Equal(200, q.Flag);
        Assert.Equal(expected, q.RequiredAlignment);
    }

    [Fact]
    public void Crawl_BothAlignGates_BracketToNeutral()
    {
        // A "not too evil, not too good" bracket (both gate types) → Neutral-only.
        CrawledQuest q = Assert.Single(QuestCrawler.Crawl(
            CacheWithTbInfo("evilaligned -50 839:goodaligned 29 839:giveability 202 1:minlevel 15"), classId: null));
        Assert.Equal(AlignmentBucket.Neutral, q.RequiredAlignment);
    }

    [Fact]
    public void Crawl_NoAlignGate_LeavesRequiredAlignmentNull()
    {
        CrawledQuest q = Assert.Single(QuestCrawler.Crawl(
            CacheWithTbInfo("giveability 125 2:minlevel 15:addability 2 1"), classId: null));
        Assert.Null(q.RequiredAlignment);
    }

    [Fact]
    public void Crawl_CanonicalFlag128_ForcedEvil_EvenWhenGateShapeDisagrees()
    {
        // Ability 128 is the canonical Evil ladder — the canonical mapping wins over a
        // stray goodaligned gate on one of its chains.
        CrawledQuest q = Assert.Single(QuestCrawler.Crawl(
            CacheWithTbInfo("goodaligned -51 801:giveability 128 1:minlevel 15"), classId: null));
        Assert.Equal(AlignmentBucket.Evil, q.RequiredAlignment);
    }

    [Fact]
    public void Crawl_DirectGiveabilityValueTwo_WithoutAddability_StaysSinglePart()
    {
        // A flag set directly to value 2 by `giveability <flag> 2` with no `addability`
        // advance is *not* a value ladder — the value-ladder discriminator is the
        // addability climb into the granted-flag set, so a plain high-value direct grant
        // (e.g. flag 130's `giveability 130 2`) stays a single-part quest.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo("giveability 130 2:minlevel 15:giveitem 406"), classId: null);

        CrawledQuest q = Assert.Single(quests);
        Assert.Equal(130, q.Flag);
        Assert.Equal(0, q.Step);
        Assert.False(q.ProgressByValue);
        Assert.Equal(new[] { 406 }, q.AwardItems);
    }

    [Fact]
    public void Crawl_SinglePart_CompleteValueIsHighestGiveValue()
    {
        // Phoenix-shaped: gives climb 1 → 9; the quest completes at the top value (133(9)).
        CrawledQuest q = Assert.Single(QuestCrawler.Crawl(
            CacheWithTbInfo("giveability 133 1", "giveability 133 5", "giveability 133 9"), classId: null));
        Assert.Equal(9, q.CompleteValue);

        // Smash (32(1)) — a single give at value 1 completes at 1.
        CrawledQuest smash = Assert.Single(QuestCrawler.Crawl(
            CacheWithTbInfo("takeitem 1247:giveability 32 1"), classId: null));
        Assert.Equal(1, smash.CompleteValue);
    }

    [Fact]
    public void Crawl_ValueZeroComplete_IsUndetectable()
    {
        // Perfect Stealth (186(0)) tops out at value 0 — indistinguishable from "not started"
        // via abil, so the crawl reports no complete value (never auto-marked).
        CrawledQuest q = Assert.Single(QuestCrawler.Crawl(
            CacheWithTbInfo("giveability 186 0"), classId: null));
        Assert.Null(q.CompleteValue);
    }

    [Fact]
    public void Crawl_TierLadder_EachBandCompletesAfterItsRewardHandIn()
    {
        // A minlevel staircase in the Evil-alignment shape: each tier's reward hand-in is the
        // next tier's level-gated give (3 at level 20, 11 at level 30), and a tier is complete
        // after that hand-in (user, 2026-10-17) — 3 and 11, not the 2 and 4 given before it.
        // The last tier completes at the highest give it reaches.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "giveability 128 2:minlevel 10",
                "giveability 128 3:minlevel 20",
                "giveability 128 4",
                "giveability 128 11:minlevel 30",
                "giveability 128 12"), classId: null);

        int[] completes = quests.OrderBy(q => q.BandOrdinal).Select(q => q.CompleteValue ?? -1).ToArray();
        Assert.Equal(new[] { 3, 11, 12 }, completes);
    }

    [Fact]
    public void Crawl_AlignmentCheckHelperFlag_IsNotAQuest()
    {
        // 216 (GoodCheck) is granted ONLY inside a chain gated on the Good alignment quest
        // flag's progress (checkability 126 7) — a turn-in sub-marker, not a quest. 126 itself
        // stays a quest even though its conversion pledge cross-checks another alignment flag.
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "minlevel 20:checkability 126 7:testability 126 7:giveitem 684:giveability 216 1",
                "minlevel 10:giveability 126 2",
                "checkability 127 7:removeability 127:giveability 126 6"), classId: null);

        Assert.DoesNotContain(quests, q => q.Flag == 216);   // helper flag dropped
        Assert.Contains(quests, q => q.Flag == 126);         // the alignment quest itself stays
    }
    // GAME_MECHANICS "Quest start locks": a path's opening line fails on the other
    // paths' flags, so holding one of those shuts the quest. A flag the quest's own
    // lines grant is no lock on it, nor is one only some of its opening lines check.
    [Fact]
    public void StartLocks_AreTheFlagsEveryOpeningLineFailsOn()
    {
        GameDataCache cache = CacheWithTbInfo(
            "failability 127:failability 128:giveability 126 1",
            "checkability 126 1:giveability 126 2",
            "failability 126:failability 128:giveability 127 1",
            "failability 300:giveability 400 1",
            "checkability 400 1:giveability 300 1:giveability 400 2",
            "failability 500:giveability 600 1",
            "giveability 600 1");

        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(cache, null);

        Assert.Equal([127, 128], quests.First(q => q.Flag == 126).LockedBy);
        Assert.Equal([126, 128], quests.First(q => q.Flag == 127).LockedBy);
        Assert.Null(quests.First(q => q.Flag == 400).LockedBy);
        Assert.Null(quests.First(q => q.Flag == 600).LockedBy);
    }
    // A flag a quest sets at one of its steps and reads back to move on is a step of
    // that quest, not a quest (Anomaly's 3000 and its marker 3004, TBInfo #11754 /
    // #11728). A quest gated on another being done is still a quest of its own.
    [Fact]
    public void AMarkerAQuestSetsAndReadsBack_IsNoQuestOfItsOwn()
    {
        GameDataCache cache = CacheWithTbInfo(
            "giveability 3000 15",
            "checkability 3000 15:testability 3000 16:giveability 3004 1",
            "checkability 3000 16:checkability 3004 1:giveability 3000 17",
            "checkability 3000 17:giveability 3100 1");

        IReadOnlyList<int> flags = QuestCrawler.Crawl(cache, null).Select(q => q.Flag).Distinct().ToList();

        Assert.Contains(3000, flags);
        Assert.DoesNotContain(3004, flags);
        Assert.Contains(3100, flags);
        Assert.Equal(3000, QuestCrawler.StepFlags(cache)[3004]);
        Assert.False(QuestCrawler.StepFlags(cache).ContainsKey(3100));
    }

    // Anomaly v1.0.4's Last March (209, TBInfo 12084 / 12086 / 12087 / 22308): each boss's
    // kill hook sets its own flag to 1 and hands its hand over, and Brannoc's hand-in reads
    // both flags, takes both hands and moves 209 from 1 to 2. The two kill proofs are
    // markers 209 sets and reads back (StepFlags), so the crawl leaves them out before the
    // progress-mark read; the parent stays a quest.
    private static readonly string[] LastMarch =
    {
        "minlevel 60:checkability 208 2:giveability 209 1:text 12080",
        "checkability 209 1:testability 209 1:failitem 4457:giveability 238 1:giveitem 4457:message 12866",
        "checkability 209 1:testability 209 1:failitem 4458:giveability 239 1:giveitem 4458:message 12866",
        "checkability 209 1:testability 209 1:checkability 238 1:checkability 239 1:checkitem 4457:checkitem 4458"
            + ":takeitem 4457:takeitem 4458:giveability 209 2:giveitem 4456:text 12082",
    };

    [Fact]
    public void Crawl_KillProofsTheParentsHandInReads_AreItsStepFlags_TheParentAQuest()
    {
        GameDataCache cache = CacheWithTbInfo(LastMarch);
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(cache, classId: null);

        Assert.DoesNotContain(quests, q => q.Flag is 238 or 239);
        Assert.Equal(209, QuestCrawler.StepFlags(cache)[238]);
        Assert.Equal(209, QuestCrawler.StepFlags(cache)[239]);
        CrawledQuest march = Find(quests, 209, 0);
        Assert.False(march.IsProgressMark);
        Assert.Equal(60, march.RequiredLevel);
        Assert.Equal(2, march.CompleteValue);
        Assert.Equal(new[] { 4456 }, march.AwardItems);
    }

    [Fact]
    public void Crawl_TravelUnlockAndRewardVoucher_AreProgressMarks()
    {
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                // A roost mark (240): the keeper's greeting and the roost-mark spell set it,
                // and only another keeper's paid flight reads it (TBInfo 12202 / 12248 / 12247).
                "giveability 240 1:text 12193",
                "failability 240:giveability 240 1",
                "checkability 240 1 22004:price 200000 22003:text 12244:teleport 1 135",
                // The 5th-quest weapon voucher (250): granted with the alignment flag's final
                // value or for an old weapon traded back, read by the weapon choice (TBInfo
                // 9460 / 12862 / 12866).
                "goodaligned -51 801:checkability 126 26:testability 126 29:giveability 126 31:giveability 250 1:text 9461",
                "goodaligned -51 801:failability 250:takeitem 1498:giveability 250 1:text 12859",
                "class 1:checkability 250 1:text 12824"), classId: null);

        Assert.True(Find(quests, 240, 0).IsProgressMark);
        Assert.True(Find(quests, 250, 0).IsProgressMark);
    }

    [Fact]
    public void Crawl_BooleanFlagThatRewardsGatesOrStages_IsAQuest()
    {
        IReadOnlyList<CrawledQuest> quests = QuestCrawler.Crawl(
            CacheWithTbInfo(
                "giveability 300 1:giveitem 900",              // a keeper no line takes back
                "giveability 301 1:addexp 5000",               // experience
                "minlevel 20:giveability 302 1",               // a level gate
                "giveability 303 1:addability 46 1",           // a stat bonus
                "giveability 304 1",                           // set above 1 elsewhere: Paradigm's rune 152
                "minlevel 75:checkability 304 1:setability 304 2",
                "giveability 305 0"), classId: null);          // held at 0: Perfect Stealth's shape

        foreach (int flag in new[] { 300, 301, 302, 303, 304, 305 })
            Assert.False(Find(quests, flag, 0).IsProgressMark, $"flag {flag}");
    }
}
