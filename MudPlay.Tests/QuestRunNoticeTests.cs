using MudPlay.Game.Quests.Runner;
using MudPlay.ViewModels.CharacterWorkshop;
using Xunit;

namespace MudPlay.Tests;

// Which moves of a quest run the terminal announces, and how it words them.
public sealed class QuestRunNoticeTests
{
    private static QuestRunStatus Status(QuestRunState state, string progress = "", string? reason = null, string action = "") =>
        new(state, 226, 0, "The Price of Iron", "kill the fire giant king (226: 1 → 2)", action, progress,
            progress.Length == 0 ? "none" : "server ability package", reason);

    [Fact]
    public void AStart_AStepConfirmed_APause_AResume_AndTheEnd_AreEachAnnouncedOnce()
    {
        QuestRunStatus starting = Status(QuestRunState.Starting, action: "reading flag 226");
        QuestRunStatus running = Status(QuestRunState.Running, "226 = 1", action: "walking to 12/345");
        QuestRunStatus fighting = running with { Action = "fighting fire giant king" };
        QuestRunStatus confirmed = Status(QuestRunState.Running, "226 = 2", action: "reading flag 226");
        QuestRunStatus paused = Status(QuestRunState.Paused, "226 = 2", "fire giant queen isn't here");
        QuestRunStatus complete = Status(QuestRunState.Completed, "226 = 7");

        Assert.Equal("[Quest run started: The Price of Iron]", QuestRunNotice.For(QuestRunStatus.Idle, starting)!.Value.Text);
        // Each value the server confirms is said, the first reading included; a new action isn't.
        Assert.Equal("[Quest run: The Price of Iron confirmed at 226 = 1 (server ability package)]",
            QuestRunNotice.For(starting, running)!.Value.Text);
        Assert.Null(QuestRunNotice.For(running, fighting));
        Assert.Equal("[Quest run: The Price of Iron confirmed at 226 = 2 (server ability package)]",
            QuestRunNotice.For(fighting, confirmed)!.Value.Text);
        Assert.Equal("[Quest run paused: fire giant queen isn't here]", QuestRunNotice.For(confirmed, paused)!.Value.Text);
        Assert.Null(QuestRunNotice.For(paused, paused));
        Assert.Equal("[Quest run resumed: The Price of Iron]", QuestRunNotice.For(paused, confirmed)!.Value.Text);
        Assert.Equal("[Quest run complete: The Price of Iron, 226 = 7 (server ability package)]",
            QuestRunNotice.For(confirmed, complete)!.Value.Text);
        Assert.Null(QuestRunNotice.For(complete, complete));
    }

    [Fact]
    public void ARefusedStart_AStop_AndAFailure_SayWhy_AndOnlyTheFailureIsAnError()
    {
        QuestRunStatus running = Status(QuestRunState.Running, "226 = 1");
        QuestRunStatus refused = QuestRunStatus.Idle with { Reason = "can't start: movement belongs to Auto-Lair" };

        (string Text, bool Error) notStarted = QuestRunNotice.For(QuestRunStatus.Idle, refused)!.Value;
        Assert.Equal("[Quest run not started: can't start: movement belongs to Auto-Lair]", notStarted.Text);
        Assert.False(notStarted.Error);
        Assert.Null(QuestRunNotice.For(refused, refused));

        (string Text, bool Error) stopped = QuestRunNotice.For(running, Status(QuestRunState.Stopped, "226 = 1", "the character died"))!.Value;
        Assert.Equal("[Quest run stopped: the character died]", stopped.Text);
        Assert.False(stopped.Error);

        (string Text, bool Error) failed = QuestRunNotice.For(running, Status(QuestRunState.Failed, "226 = 1", "flag 226 went down"))!.Value;
        Assert.Equal("[Quest run failed: flag 226 went down]", failed.Text);
        Assert.True(failed.Error);
    }
}
