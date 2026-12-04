using System;
using System.Linq;
using MudPlay.Models.Profile;
using Xunit;
using static MudPlay.Tests.QuestTaskWorld;

namespace MudPlay.Tests;

// The character's task ledger is the server's own `quest` reply (GAME_MECHANICS "Anomaly
// daily and weekly tasks"): read when asked, kept current by the counts each step prints,
// and read again after an accept, a turn-in or an abandon, which shows what was done.
public sealed class QuestTaskTrackerTests : IDisposable
{
    private readonly QuestTaskWorld _w = new();

    public void Dispose() => _w.Dispose();

    private QuestTaskLedger Ledger => _w.Tracker.Ledger()!;

    [Fact]
    public void TheQuestReply_IsTheLedger_TheTaskItsCountsTheDailiesLeftAndTheResets()
    {
        _w.Tracker.Refresh("a test");
        Assert.Equal(new[] { "quest" }, _w.Sent);
        _w.Reply(VerminReply);

        Assert.Equal(("Vermin Control", "Noble Paladin Winterhawk"), (Ledger.Daily!.Name, Ledger.Daily.Giver));
        Assert.Equal(new[] { ("giant rats killed", 18, 25), ("Greater Rat defeated", 0, 1) },
            Ledger.Daily.Goals.Select(g => (g.Label, g.Done, g.Wanted)));
        Assert.Null(Ledger.Weekly);
        Assert.Equal(1, Ledger.DailiesLeft);
        Assert.Equal(_w.Now + TimeSpan.FromHours(5) + TimeSpan.FromMinutes(17), Ledger.DailyResetAt);
        Assert.Equal(_w.Now + TimeSpan.FromDays(5) + TimeSpan.FromHours(5), Ledger.WeeklyResetAt);
    }

    // The same lines unasked for (a chat line, a guide) are no reply.
    [Fact]
    public void LinesNobodyAskedFor_AreNoReply()
    {
        _w.Reply(VerminReply);
        Assert.Null(_w.Tracker.Ledger());

        _w.Type("quest");                                // the user's own `quest` is read
        _w.Reply(VerminReply);
        Assert.Equal("Vermin Control", Ledger.Daily!.Name);
    }

    [Fact]
    public void AStepsCountLine_MovesItsGoal()
    {
        _w.Type("quest");
        _w.Reply(VerminReply);

        _w.Feed.Line("giant rats killed: 19 of 25.");

        Assert.Equal(19, Ledger.Daily!.Goals[0].Done);
    }

    [Fact]
    public void ATurnIn_IsReadAfter_AndTheDailyItEndedIsDoneToday()
    {
        _w.Type("quest");
        _w.Reply(VerminReply);
        _w.Sent.Clear();

        _w.Type("turn in");
        Assert.Empty(_w.Sent);
        _w.Wait(_w.Tracker.ReadDelay);
        Assert.Equal(new[] { "quest" }, _w.Sent);
        _w.Reply(new[]
        {
            "Daily: No daily quest accepted. Type QUEST GUIDE to find a giver.",
            "Weekly: No weekly quest accepted. Type QUEST GUIDE to find a giver.",
            "Daily tasks reset in 5 hours, 15 minutes; weekly tasks in 5 days, 5 hours.",
            "You may finish 0 more daily tasks today.",
        });

        Assert.Null(Ledger.Daily);
        Assert.Equal(new[] { "Vermin Control" }, Ledger.DoneToday);
        Assert.Equal(0, Ledger.DailiesLeft);
    }

    // With the five done the reply ends on its own line, which is none left, and ends the
    // reply at once (user's screenshot, 2026-12-04: the client read "not known").
    [Fact]
    public void AllFiveDone_ReadsAsNoneLeft()
    {
        _w.Type("quest");
        _w.Reply(AllDoneReply);

        Assert.Equal(0, Ledger.DailiesLeft);
        Assert.Null(Ledger.Daily);
        Assert.Equal(_w.Now.AddHours(1).AddMinutes(24), Ledger.DailyResetAt);
    }

    // A daily gone from a read with no turn-in seen and no fewer left wasn't done here.
    [Fact]
    public void ADailyGoneWithNoTurnInAndNoFewerLeft_IsNotDone()
    {
        _w.Type("quest");
        _w.Reply(VerminReply);

        _w.Type("quest");
        _w.Reply(new[]
        {
            "Daily: No daily quest accepted. Type QUEST GUIDE to find a giver.",
            "Weekly: No weekly quest accepted. Type QUEST GUIDE to find a giver.",
            "Daily tasks reset in 5 hours, 15 minutes; weekly tasks in 5 days, 5 hours.",
            "You may finish 1 more daily task today.",
        });

        Assert.Empty(Ledger.DoneToday);
    }

    // `abandon daily` spends the slot and pays nothing: given up, not done.
    [Fact]
    public void AnAbandonedDaily_IsGivenUp_NotDone()
    {
        _w.Type("quest");
        _w.Reply(VerminReply);

        _w.Type("abandon daily");
        _w.Wait(_w.Tracker.ReadDelay);
        _w.Reply(new[]
        {
            "Daily: No daily quest accepted. Type QUEST GUIDE to find a giver.",
            "Weekly: No weekly quest accepted. Type QUEST GUIDE to find a giver.",
            "Daily tasks reset in 5 hours, 15 minutes; weekly tasks in 5 days, 5 hours.",
            "You may finish 0 more daily tasks today.",
        });

        Assert.Empty(Ledger.DoneToday);
        Assert.Equal(new[] { "Vermin Control" }, Ledger.AbandonedToday);
    }

    // The reset passes with the client off: the day's record is cleared, five are left
    // again, and the next reset is a day on.
    [Fact]
    public void TheDailyReset_ClearsTheDay_AndRollsOn()
    {
        _w.Type("quest");
        _w.Reply(VerminReply);
        Ledger.DoneToday.Add("Road Patrol");
        DateTimeOffset reset = Ledger.DailyResetAt!.Value;

        _w.Now = reset + TimeSpan.FromMinutes(1);

        Assert.Empty(Ledger.DoneToday);
        Assert.Null(Ledger.Daily);
        Assert.Equal(5, Ledger.DailiesLeft);
        Assert.Equal(reset.AddDays(1), Ledger.DailyResetAt);
    }

    // A reply whose last line is one not yet seen is read once it goes quiet.
    [Fact]
    public void AReplyWithoutItsLastLine_IsReadWhenItGoesQuiet()
    {
        _w.Type("quest");
        _w.Reply(VerminReply.Take(VerminReply.Length - 1));
        Assert.Null(_w.Tracker.Ledger());

        _w.Wait(_w.Tracker.ReplyIdle);

        Assert.Equal("Vermin Control", Ledger.Daily!.Name);
    }

    // Entering the game reads the ledger, a moment later; out of the game nothing is sent.
    [Fact]
    public void EnteringTheGame_ReadsTheLedger_AndNothingIsSentOutOfIt()
    {
        _w.Tracker.OnEnteredGame();
        _w.Wait(_w.Tracker.ReadDelay);
        Assert.Equal(new[] { "quest" }, _w.Sent);

        _w.InGame = false;
        _w.Tracker.Refresh("a test");
        Assert.Single(_w.Sent);
    }
}
