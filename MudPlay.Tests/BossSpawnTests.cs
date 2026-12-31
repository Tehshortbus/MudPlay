using MudPlay.Game;
using MudPlay.Game.Combat;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using Xunit;

namespace MudPlay.Tests;

// A Paradigm realm with personal boss spawns: the `<time>` forms its lines print, the
// kill's mark / natural-kill / lootbox lines read off the wire (wrapped rows joined),
// and the boss marks the character holds, learned from those lines and the room's
// (Petrified) tag and cleared when the monster shows untagged.
public sealed class BossSpawnTests
{
    // ----- the <time> forms --------------------------------------------

    [Theory]
    [InlineData("126s", 126)]
    [InlineData("42m", 42 * 60)]
    [InlineData("5h", 5 * 3600)]
    [InlineData("6d 23h 14m", 6 * 86400 + 23 * 3600 + 14 * 60)]
    public void TimeLeft_ReadsEveryForm(string text, int seconds)
    {
        Assert.True(EngineTimeLeft.TryParse(text, out TimeSpan left));
        Assert.Equal(TimeSpan.FromSeconds(seconds), left);
    }

    [Theory]
    [InlineData("")]
    [InlineData("soon")]
    [InlineData("5 hours")]
    public void TimeLeft_RejectsOtherText(string text) =>
        Assert.False(EngineTimeLeft.TryParse(text, out _));

    // ----- the lines ----------------------------------------------------

    [Fact]
    public void EngageRefused_NamesTheMonsterAndTime()
    {
        Assert.True(BossSpawnLines.TryEngageRefused(
            "You cannot engage the stone giant again so soon! (42m remaining)", out string monster, out TimeSpan left));
        Assert.Equal("stone giant", monster);
        Assert.Equal(TimeSpan.FromMinutes(42), left);
    }

    [Fact]
    public void Marked_ReadsBothForms()
    {
        Assert.True(BossSpawnLines.TryMarked("You are marked by the death of the stone giant for 5h.", out string m1, out TimeSpan t1));
        Assert.Equal(("stone giant", TimeSpan.FromHours(5)), (m1, t1));
        Assert.True(BossSpawnLines.TryMarked(
            "You are marked by the death of the stone giant and cannot engage any stage for 6d 23h 14m.", out string m2, out _));
        Assert.Equal("stone giant", m2);
    }

    // Every row of a wrapped line stays out of the message-candidate queue, the
    // continuation rows included.
    [Theory]
    [InlineData("You are marked by the death of the stone giant")]
    [InlineData("for 6d 23h 14m.")]
    [InlineData("A dark force prevents your healing magic here!")]
    [InlineData("You have earned a summoning charge. (1/3)")]
    [InlineData("You expend a summoning charge. (2 remaining)")]
    [InlineData("A lootbox for Raijin materializes on the ground!")]
    public void EveryLineIsKnown(string line) => Assert.True(BossSpawnLines.IsKnown(line));

    // ----- the watcher, off the wire -----------------------------------

    private static (BossSpawnWatcher watcher, ServerFeed feed, List<string> heard) Watcher()
    {
        MessageRouter router = new();
        DefaultPatterns.Seed(router);
        BossSpawnWatcher watcher = new(router);
        List<string> heard = new();
        watcher.Marked += (m, t) => heard.Add($"marked {m} {t}");
        watcher.NaturalKill += (m, t) => heard.Add($"natural {m} {t}");
        watcher.LootboxAppeared += o => heard.Add($"lootbox {o}");
        return (watcher, new ServerFeed(router), heard);
    }

    [Fact]
    public void Watcher_ReadsTheKillLinesInOrder()
    {
        var (watcher, feed, heard) = Watcher();
        using (watcher)
        {
            feed.Line("A lootbox for Raijin materializes on the ground!");
            feed.Line("The stone giant crumbles to dust.");
            feed.Line("You gain 5000 experience.");
            feed.Line("*Combat Off*");
            feed.Line("You are marked by the death of the stone giant for 6d 23h 14m.");
            feed.Line("Natural kill! stone giant can respawn in 5h.");
        }

        Assert.Equal(new[]
        {
            "lootbox Raijin",
            $"marked stone giant {TimeSpan.FromMinutes(6 * 1440 + 23 * 60 + 14)}",
            $"natural stone giant {TimeSpan.FromHours(5)}",
        }, heard);
    }

    // The mark line wraps at 80 columns with a long name.
    [Fact]
    public void Watcher_JoinsAWrappedMarkLine()
    {
        var (watcher, feed, heard) = Watcher();
        using (watcher)
        {
            feed.Line("You are marked by the death of the Ancient Stone Giant Lord of the Deep Halls and");
            feed.Line("cannot engage any stage for 42m.");
        }

        Assert.Equal(new[] { $"marked Ancient Stone Giant Lord of the Deep Halls {TimeSpan.FromMinutes(42)}" }, heard);
    }

    // A prompt ends whatever was held: a row that only looked like an opener reads
    // as nothing, and the next line is read on its own.
    [Fact]
    public void Watcher_APromptDropsAHeldRow()
    {
        var (watcher, feed, heard) = Watcher();
        using (watcher)
        {
            feed.Line("You are marked by the death of the stone giant");
            feed.Prompt();
            feed.Line("Natural kill! stone giant can respawn in 126s.");
        }

        Assert.Equal(new[] { $"natural stone giant {TimeSpan.FromSeconds(126)}" }, heard);
    }

    // ----- the marks held ---------------------------------------------

    private static (BossMarks marks, ManualClock clock) Marks()
    {
        ManualClock clock = new();
        return (new BossMarks(TestProfiles.Loaded(), species: n => n, now: () => clock.Now), clock);
    }

    private static RoomEntity Monster(string name, bool petrified = false) =>
        new(name, name, EntityKind.Monster, 1, Petrified: petrified);

    [Fact]
    public void Mark_RunsForTheTimeGiven()
    {
        var (marks, clock) = Marks();

        marks.Mark("Stone Giant", TimeSpan.FromMinutes(42), "mark line");

        Assert.True(marks.IsMarked("stone giant"));
        Assert.Equal(TimeSpan.FromMinutes(42), marks.Left("stone giant"));
        clock.Advance(TimeSpan.FromMinutes(43));
        Assert.False(marks.IsMarked("stone giant"));
        Assert.Equal("none", marks.Describe());
    }

    [Fact]
    public void PetrifiedTag_Marks_AndAnUntaggedDisplayClears()
    {
        var (marks, _) = Marks();

        marks.NoteRoster(new[] { Monster("stone giant", petrified: true), Monster("giant rat") });
        Assert.True(marks.IsMarked("stone giant"));
        Assert.False(marks.IsMarked("giant rat"));
        Assert.Null(marks.Left("stone giant"));

        marks.NoteRoster(new[] { Monster("stone giant") });
        Assert.False(marks.IsMarked("stone giant"));
    }

    // Nothing is printed when a mark ends; the untagged display is the only word of it,
    // even for a mark whose time a line gave.
    [Fact]
    public void UntaggedDisplay_EndsATimedMarkEarly()
    {
        var (marks, _) = Marks();
        marks.Mark("stone giant", TimeSpan.FromDays(6), "refusal");

        marks.NoteRoster(new[] { Monster("stone giant") });

        Assert.False(marks.IsMarked("stone giant"));
    }

    // ----- `spawns` -----------------------------------------------------

    private static (BossSpawnsRead read, ServerFeed feed, List<string> sent, List<string> listed) SpawnsRead(
        Func<bool> personal, Func<bool>? held = null)
    {
        MessageRouter router = new();
        DefaultPatterns.Seed(router);
        List<string> sent = new(), listed = new();
        BossSpawnsRead read = new(router, personal, held ?? (() => false), sent.Add);
        read.Listed += rows => listed.Add(string.Join("; ", rows.Select(r => $"{r.Monster} {r.Left}")));
        return (read, new ServerFeed(router), sent, listed);
    }

    // The listing since 2026-12-31: the marks end at the empty line ahead of the charge
    // part, whose timer row is shaped like a mark and isn't one.
    [Fact]
    public void SpawnsListing_EndsAtTheEmptyLine_TheTimerIsNoMark()
    {
        var (read, feed, _, listed) = SpawnsRead(() => true);
        using (read)
        {
            feed.Line("");
            feed.Line("Active boss spawn flags:");
            feed.Line("ancient example dragon         2d 23h 59m");
            feed.Line("example warlord                5h");
            feed.Line("");
            feed.Line("Summon charge progress:");
            feed.Line("  Exp:                   146,763,984 to go");
            feed.Line("  Kills:                 0/5");
            feed.Line("  Unique monsters:       1/3");
            feed.Line("  Next timed charge in:  2d 22h 59m");
            feed.Line("");
            feed.Line("Banked summon charges: 0/1");
            feed.Line("Total available summon charges: 0/5");
            feed.Line("");
            feed.Prompt();
        }

        Assert.Equal(new[] { $"ancient example dragon {new TimeSpan(2, 23, 59, 0)}; example warlord {TimeSpan.FromHours(5)}" }, listed);
        foreach (string row in new[]
                 {
                     "Summon charge progress:", "  Exp:                   0 to go  (ready, spend a charge to bank it)",
                     "  Kills:                 2/5  (frozen)", "  Next timed charge in:  Now! (ready, charge bank is full)",
                     "Banked summon charges: 2/1", "Total available summon charges: 3/5", "You have no active boss spawn flags.",
                 })
            Assert.True(BossSpawnLines.IsKnown(row), row);
    }

    // No marks is a listing of none, so every mark the client held has ended; a realm
    // without summon charges ends the output after the marks.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SpawnsListing_OfNoMarks_EndsThemAll(bool charges)
    {
        var (read, feed, _, listed) = SpawnsRead(() => true);
        using (read)
        {
            feed.Line("");
            feed.Line("You have no active boss spawn flags.");
            if (charges)
            {
                feed.Line("");
                feed.Line("Summon charge progress:");
                feed.Line("  Exp:                   1,104,350 to go  (frozen)");
                feed.Line("  Next timed charge in:  2d 13h 59m  (frozen)");
                feed.Line("");
                feed.Line("Banked summon charges: 1/1");
                feed.Line("Total available summon charges: 1/1");
            }
            feed.Line("");
            feed.Prompt();
        }

        Assert.Equal(new[] { string.Empty }, listed);
    }

    // A full bank carries the earned line on with what to do, and the spend line
    // has two spaces before its count.
    [Theory]
    [InlineData("You have earned a summoning charge.")]
    [InlineData("You have earned a summoning charge. Spend one to start earning from exp again.")]
    [InlineData("You expend a summoning charge.  (2 remaining)")]
    public void SummonChargeLines_AreKnown(string line) => Assert.True(BossSpawnLines.IsSummonCharge(line));

    // The listing before 2026-12-31: a row per mark, then the charges and progress.
    [Fact]
    public void SpawnsListing_IsRead()
    {
        var (read, feed, _, listed) = SpawnsRead(() => true);
        using (read)
        {
            feed.Line("Active boss spawn flags:");
            feed.Line("ancient sand dragon            3h");
            feed.Line("minotaur champion              6d 23h 14m");
            feed.Line("Summon charges: 0/1");
            feed.Line("  Exp:                   8,120/13,330");
            feed.Line("  Next timed charge in:  4d 2h 14m");
            feed.Prompt();
        }

        Assert.Equal(new[] { $"ancient sand dragon {TimeSpan.FromHours(3)}; minotaur champion {new TimeSpan(6, 23, 14, 0)}" }, listed);
        Assert.True(BossSpawnLines.IsKnown("Active boss spawn flags:"));
        Assert.True(BossSpawnLines.IsKnown("minotaur champion              15h"));
        Assert.True(BossSpawnLines.IsKnown("Next timed charge in:  4d 2h 14m"));
        Assert.False(BossSpawnLines.IsKnown("The giant rat bites you for 5h"));
    }

    // Sent once on entering the game, only on a realm ticked Experimental (elsewhere
    // the word is said aloud), and held until sending is allowed.
    [Fact]
    public void Spawns_IsSentOnEnteringTheGame_OnlyOnAnExperimentalRealm()
    {
        bool personal = false, held = true;
        var (read, _, sent, _) = SpawnsRead(() => personal, () => held);
        using (read)
        {
            read.OnEnteredGame();
            held = false;
            read.Retry();
            Assert.Empty(sent);

            personal = true;
            held = true;
            read.OnEnteredGame();
            Assert.Empty(sent);
            Assert.True(read.Owed);
            held = false;
            read.Retry();
            read.Retry();
        }

        Assert.Equal(new[] { BossSpawnsRead.Command }, sent);
        Assert.False(read.Owed);
    }

    // The listing is every mark held: listed ones take its time, the rest end.
    [Fact]
    public void Marks_ReplacedByTheListing()
    {
        var (marks, _) = Marks();
        marks.NoteRoster(new[] { Monster("stone giant", petrified: true) });
        marks.Mark("cave bear", TimeSpan.FromHours(2), "test");

        marks.ReplaceAll(new[] { ("stone giant", TimeSpan.FromHours(5)) });

        Assert.Equal(TimeSpan.FromHours(5), marks.Left("stone giant"));
        Assert.False(marks.IsMarked("cave bear"));
    }

    // The Experiment's kill exp: +10%, and a boss 45% before that; whole numbers,
    // rounded up.
    [Theory]
    [InlineData(100, false, 110)]
    [InlineData(16250, false, 17875)]
    [InlineData(2000000, true, 990000)]
    [InlineData(1001, true, 496)]
    [InlineData(0, true, 0)]
    public void ExperimentExp_Kill(long exp, bool boss, long paid) =>
        Assert.Equal(paid, ExperimentExp.Kill(exp, boss));
}

