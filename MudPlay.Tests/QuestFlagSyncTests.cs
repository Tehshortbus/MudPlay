using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MudPlay.Game;
using MudPlay.Game.Quests;
using MudPlay.Models.Profile;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// The quest-flag completion sync: the two realm reply parsers, the one-way "which quests
// are newly complete" decision, and the sync's own read off the server feed onto the
// character's quest log.
public sealed class QuestFlagSyncTests
{
    // The sync's own read (`@quest update`, as the login sync reads) marks from each
    // reply's granted row: a quest whose grant has reached its complete value is marked,
    // and one that only gear and a spell carry past it is not.
    [Fact]
    public async Task UpdateNow_MarksFromTheGrantedRows_NotFromWhatGearOrSpellsAdd()
    {
        string root = Path.Combine(Path.GetTempPath(), "mudplay-flagsync-" + Path.GetRandomFileName());
        string dir = Path.Combine(root, "sync-set");
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "TBInfo.json"), JsonSerializer.Serialize(new[]
            {
                new Dictionary<string, object> { ["Action"] = "giveability 500 3" },
                new Dictionary<string, object> { ["Action"] = "giveability 501 2" },
            }));
            GameDataCache cache = new(root);
            cache.SwitchSet("sync-set");
            ProfileService profile = TestProfiles.Loaded();
            var feed = new ServerFeed();
            using QuestFlagProbe probe = new(command =>
            {
                if (command == "abil 500")
                    feed.Rows([
                        "granted: Quest500(500)         0003",
                        "worn:    Quest500(500)         0000",
                        "spells:  Quest500(500)         0000",
                    ]);
                else if (command == "abil 501")
                    feed.Rows([
                        "granted: Quest501(501)         0001",
                        "worn:    Quest501(501)         0007",
                        "spells:  Quest501(501)         0009",
                    ]);
            })
            { PerFlagPace = TimeSpan.Zero, SettleWindow = TimeSpan.Zero };
            probe.AttachLineExtractor(feed.Lines);
            QuestFlagSyncManager sync = new(
                cache, profile, new QuestStore(), probe,
                realm: () => RealmType.ParaMud, hasSysopPowers: () => false, characterName: () => "Masta",
                classId: () => null, enabled: () => false, isInRealm: () => true, reannounce: () => { },
                availableQuests: () => new[] { new QuestAvailabilityInfo(500, 0, "five hundred"), new QuestAvailabilityInfo(501, 0, "five oh one") });

            QuestFlagSyncManager.UpdateResult result = await sync.UpdateNowAsync();

            Assert.Equal(QuestFlagSyncManager.UpdateOutcome.Done, result.Outcome);
            Assert.Equal(new QuestFlagCompletion.QuestKey(500, 0), Assert.Single(result.Marked));
            List<QuestProgress> log = profile.Current!.QuestLog!.ToList();
            QuestProgress done = log.Single(q => q.Flag == 500);
            Assert.True(done.Complete);
            Assert.Equal(3, done.FlagValue);
            QuestProgress open = log.Single(q => q.Flag == 501);
            Assert.False(open.Complete);
            Assert.Equal(1, open.FlagValue);
            Assert.Equal(1, profile.Current.QuestFlagReads![501].Value);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); }
            catch (IOException) { /* best-effort cleanup of a temp folder */ }
        }
    }

    // ----- QuestFlagProbe.ParseStockBulk -----

    [Fact]
    public void ParseStockBulk_ReadsAllPairs()
    {
        // A real stock dump line (as LineExtractor reassembles it from the soft-wrap).
        const string line = "User abilities: 126(17) 2(1) 129(3) 69(6) 125(3) 133(9) 187(1) 82(0)";
        Dictionary<int, int> map = QuestFlagProbe.ParseStockBulk(line).ToDictionary(p => p.Flag, p => p.Value);

        Assert.Equal(17, map[126]);
        Assert.Equal(1, map[2]);
        Assert.Equal(9, map[133]);
        Assert.Equal(0, map[82]);   // a zero value is still read (the decision layer ignores it)
        Assert.Equal(8, map.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("You are carrying: a sword (1)")]  // no "abilities" header → not the dump
    [InlineData("[HP=654/MA=201]: (Resting)")]
    public void ParseStockBulk_IgnoresNonDumpLines(string line)
        => Assert.Empty(QuestFlagProbe.ParseStockBulk(line));

    [Fact]
    public async Task AnomalySourceRows_AutomaticProbeKeepsGrantedValuesFromTheServerFeed()
    {
        // Anomaly realm source-row shape; values are controlled regression inputs, not a live capture.
        var feed = new ServerFeed();
        using QuestFlagProbe probe = new(command =>
        {
            switch (command)
            {
                case "abil 32":
                    feed.Rows([
                        "granted: Smash(32)             0001",
                        "worn:    Smash(32)             0007",
                        "spells:  Smash(32)             0009",
                    ]);
                    break;
                case "abil 57":
                    feed.Rows([
                        "granted: SeeHidden(57)         0003",
                        "worn:    SeeHidden(57)         0000",
                        "spells:  SeeHidden(57)         0000",
                    ]);
                    break;
                case "abil 186":
                    feed.Rows([
                        "granted: PerfectStealth(186)   0000",
                        "worn:    PerfectStealth(186)   0015",
                        "spells:  PerfectStealth(186)   0006",
                    ]);
                    break;
                case "abil 187":
                    feed.Line("granted: Meditate(187)        0005");
                    break;
                default:
                    throw new InvalidOperationException($"Unexpected query: {command}");
            }
        });
        probe.AttachLineExtractor(feed.Lines);
        probe.PerFlagPace = TimeSpan.Zero;
        probe.SettleWindow = TimeSpan.Zero;

        IReadOnlyDictionary<int, int> values =
            await probe.ReadParadigmAsync(new[] { 32, 57, 186, 187 });

        Assert.Equal(1, values[32]);
        Assert.Equal(3, values[57]);
        Assert.Equal(0, values[186]);
        Assert.Equal(5, values[187]);
        Assert.Equal(4, values.Count);

        IReadOnlyList<QuestFlagCompletion.QuestKey> completed =
            QuestFlagCompletion.ResolveNewlyComplete(
                new[] { T(32, 0, 1), T(57, 0, 4), T(186, 0, 1), T(187, 0, 5) },
                values,
                new HashSet<QuestFlagCompletion.QuestKey>());
        Assert.Equal(new[] { 32, 187 }, completed.Select(quest => quest.Flag).OrderBy(flag => flag));
    }

    [Fact]
    public async Task AnomalySourceRows_AutomaticProbeDoesNotInventAValueWhenNoGrantedRowArrives()
    {
        // Anomaly realm source-row shape; a missing grant must stay missing.
        var feed = new ServerFeed();
        using QuestFlagProbe probe = new(_ => feed.Rows([
            "worn:    Smash(32)             0007",
            "spells:  Smash(32)             0009",
        ]));
        probe.AttachLineExtractor(feed.Lines);
        probe.PerFlagPace = TimeSpan.Zero;
        probe.SettleWindow = TimeSpan.Zero;

        IReadOnlyDictionary<int, int> values = await probe.ReadParadigmAsync(new[] { 32 });

        Assert.Empty(values);
    }

    // Two reads at once (a quest run's and the login sync's, or `@quest`'s): the second
    // waits for the first, so neither clears the other's replies nor cuts its gathering short.
    [Fact]
    public async Task TwoReadsAtOnce_EachGetsItsOwnReplies()
    {
        var feed = new ServerFeed();
        using QuestFlagProbe probe = new(command => feed.Line(command == "abil 32"
            ? "granted: Smash(32)             0001"
            : "granted: SeeHidden(57)         0003"));
        probe.AttachLineExtractor(feed.Lines);
        probe.PerFlagPace = TimeSpan.Zero;
        probe.SettleWindow = TimeSpan.FromMilliseconds(50);

        Task<IReadOnlyDictionary<int, int>> first = probe.ReadParadigmAsync(new[] { 32 });
        Task<IReadOnlyDictionary<int, int>> second = probe.ReadParadigmAsync(new[] { 57 });

        Assert.Equal(new Dictionary<int, int> { [32] = 1 }, await first);
        Assert.Equal(new Dictionary<int, int> { [57] = 3 }, await second);
    }

    [Fact]
    public async Task AnomalyAbilityListing_DuringProbeCollectUsesOnlyCharacterOwnedSections()
    {
        // Anomaly realm bare-abil listing arriving during the per-flag collection window.
        var feed = new ServerFeed();
        using QuestFlagProbe probe = new(_ => feed.Rows([
            "Class",
            "Smash(32)                  1",
            "Worn Items",
            "Smash(32)                  7",
            "SeeHidden(57)              1",
            "Spell effects",
            "Smash(32)                  9",
            "GrantedAbilities",
            "GoodQuest(126)             8",
        ]));
        probe.AttachLineExtractor(feed.Lines);
        probe.PerFlagPace = TimeSpan.Zero;
        probe.SettleWindow = TimeSpan.Zero;

        IReadOnlyDictionary<int, int> values = await probe.ReadParadigmAsync(new[] { 32 });

        Assert.Equal(1, values[32]);
        Assert.Equal(8, values[126]);
        Assert.DoesNotContain(57, values.Keys);
        Assert.Equal(2, values.Count);
    }

    [Fact]
    public async Task StockProbeKeepsBulkAbilityDumpValuesFromTheServerFeed()
    {
        // Stock realm: the existing real bulk-dump fixture, driven through the line feed.
        const string dump = "User abilities: 126(17) 2(1) 129(3) 69(6) 125(3) 133(9) 187(1) 82(0)";
        var feed = new ServerFeed();
        using QuestFlagProbe probe = new(_ => feed.Line(dump));
        probe.AttachLineExtractor(feed.Lines);
        probe.SettleWindow = TimeSpan.Zero;

        IReadOnlyDictionary<int, int> values = await probe.ReadStockAsync("Masta");

        Assert.Equal(8, values.Count);
        Assert.Equal(17, values[126]);
        Assert.Equal(1, values[2]);
        Assert.Equal(0, values[82]);
    }

    // ----- QuestFlagProbe.TryParseParadigmLine -----

    [Theory]
    [InlineData("GoodQuest(126)             8", 126, 8)]
    [InlineData("Smash(32)                  1", 32, 1)]
    [InlineData("AC(2)                      780", 2, 780)]
    [InlineData("SheDragonQuest(131)        0", 131, 0)]
    public void TryParseParadigmLine_ExtractsFlagAndValue(string line, int flag, int value)
    {
        Assert.True(QuestFlagProbe.TryParseParadigmLine(line, out int f, out int v));
        Assert.Equal(flag, f);
        Assert.Equal(value, v);
    }

    [Theory]
    [InlineData("")]
    [InlineData("[HP=324/MA=57]:abil 126")]        // the echoed command, not a reply
    [InlineData("You have removed griffon shield.")]
    [InlineData("worn:    GoodQuest(126)             0007")]
    [InlineData("spells:  GoodQuest(126)             0009")]
    [InlineData("other:   GoodQuest(126)             0009")]
    [InlineData(": GoodQuest(126)             8")]
    public void TryParseParadigmLine_RejectsNonReplies(string line)
        => Assert.False(QuestFlagProbe.TryParseParadigmLine(line, out _, out _));

    // ----- QuestFlagCompletion.ResolveNewlyComplete -----

    private static QuestFlagCompletion.Target T(int flag, int step, int? complete)
        => new(flag, step, complete);

    [Fact]
    public void ResolveNewlyComplete_MarksAtOrAboveThreshold()
    {
        var targets = new[] { T(133, 0, 9), T(131, 0, 3) };
        var observed = new Dictionary<int, int> { [133] = 9, [131] = 2 };  // 131 below its 3
        IReadOnlyList<QuestFlagCompletion.QuestKey> newly =
            QuestFlagCompletion.ResolveNewlyComplete(targets, observed, new HashSet<QuestFlagCompletion.QuestKey>());

        Assert.Single(newly);
        Assert.Equal(133, newly[0].Flag);
    }

    [Fact]
    public void ResolveNewlyComplete_MarksEveryReachedAlignmentTier()
    {
        // Evil tiers complete after their hand-ins, at 3 / 4 / 12; a live flag value of 12
        // has passed all three.
        var targets = new[] { T(128, 10, 3), T(128, 20, 4), T(128, 30, 12), T(128, 40, 14) };
        var observed = new Dictionary<int, int> { [128] = 12 };
        var marked = QuestFlagCompletion.ResolveNewlyComplete(
                targets, observed, new HashSet<QuestFlagCompletion.QuestKey>())
            .Select(k => k.Step).OrderBy(s => s).ToArray();

        Assert.Equal(new[] { 10, 20, 30 }, marked);   // 40 (needs 14) stays incomplete
    }

    [Fact]
    public void ResolveNewlyComplete_EvilFlag17_CompletesTiersOneThroughFour()
    {
        // The five Evil tiers complete after their hand-ins — 3 / 4 / 12 / 14 / 31. A live
        // 128(17) sits partway through tier 5, so tiers 1–4 read complete and tier 5 does
        // not. Bands keyed by their crawl step (band ordinal here for clarity).
        var targets = new[]
        {
            T(128, 1, 3), T(128, 2, 4), T(128, 3, 12), T(128, 4, 14), T(128, 5, 31),
        };
        var observed = new Dictionary<int, int> { [128] = 17 };
        var marked = QuestFlagCompletion.ResolveNewlyComplete(
                targets, observed, new HashSet<QuestFlagCompletion.QuestKey>())
            .Select(k => k.Step).OrderBy(s => s).ToArray();

        Assert.Equal(new[] { 1, 2, 3, 4 }, marked);   // tier 5 (needs 31) stays incomplete
    }

    [Fact]
    public void ResolveNewlyComplete_NeverReMarksOrClears()
    {
        var targets = new[] { T(133, 0, 9), T(126, 0, 8) };
        var observed = new Dictionary<int, int> { [133] = 9, [126] = 8 };
        var already = new HashSet<QuestFlagCompletion.QuestKey> { new(133, 0) };

        var newly = QuestFlagCompletion.ResolveNewlyComplete(targets, observed, already);
        Assert.Single(newly);          // 133 already complete → skipped; only 126 is new
        Assert.Equal(126, newly[0].Flag);
    }

    [Fact]
    public void ResolveNewlyComplete_SkipsUndetectable()
    {
        // null complete value (couldn't derive) and a ≤0 one (Perfect Stealth) are never marked,
        // even when a flag value is present.
        var targets = new[] { T(50, 0, null), T(186, 0, 0) };
        var observed = new Dictionary<int, int> { [50] = 4, [186] = 0 };
        Assert.Empty(QuestFlagCompletion.ResolveNewlyComplete(
            targets, observed, new HashSet<QuestFlagCompletion.QuestKey>()));
    }

    [Fact]
    public void FlagsToQuery_OnlyIncompleteDetectableFlags()
    {
        var targets = new[]
        {
            T(133, 0, 9),   // incomplete detectable → query
            T(126, 0, 8),   // already complete → skip
            T(50, 0, null), // undetectable → skip
            T(131, 0, 3),   // incomplete detectable → query
        };
        var already = new HashSet<QuestFlagCompletion.QuestKey> { new(126, 0) };
        var flags = QuestFlagCompletion.FlagsToQuery(targets, already).OrderBy(f => f).ToArray();
        Assert.Equal(new[] { 131, 133 }, flags);
    }

    // ----- in-progress flag values -------------------------------------

    [Fact]
    public void ResolveProgress_RecordsTheReadValueOnAnInProgressQuest()
    {
        // report paradigm-20260925-122911: DaoLordQuest(134) read 7 — the sunstone
        // wristband quest (reward at give-step 12) is mid-way, not complete, but the
        // read still says which steps are done.
        var got = QuestFlagCompletion.ResolveProgress(
            new[] { new QuestFlagCompletion.Band(134, 0, 0) },
            new Dictionary<int, int> { [134] = 7 });

        Assert.Equal(new[] { (new QuestFlagCompletion.QuestKey(134, 0), 7) }, got);
    }

    [Fact]
    public void ResolveProgress_SkipsZeroReadsAndUnreachedBands()
    {
        var got = QuestFlagCompletion.ResolveProgress(
            new[]
            {
                new QuestFlagCompletion.Band(50, 0, 0),       // read 0 — nothing done
                new QuestFlagCompletion.Band(126, 10, 1),     // band 1: reached
                new QuestFlagCompletion.Band(126, 20, 6),     // band 2 starts at 6: reached
                new QuestFlagCompletion.Band(126, 30, 11),    // band 3 starts at 11: not yet
                new QuestFlagCompletion.Band(999, 0, 0),      // flag not read
            },
            new Dictionary<int, int> { [50] = 0, [126] = 6 });

        Assert.Equal(new[] { 10, 20 }, got.Select(g => g.Key.Step));
        Assert.All(got, g => Assert.Equal(6, g.Value));
    }
}
