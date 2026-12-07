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
}
