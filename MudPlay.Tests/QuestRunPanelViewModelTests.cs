using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MudPlay.Game.Quests.Runner;
using MudPlay.ViewModels.CharacterWorkshop;
using Xunit;
using static MudPlay.Tests.QuestRunWorld;

namespace MudPlay.Tests;

// The Start button of Quest Status's run strip. A run that would attack a good monster
// commits an evil act, which clouds the character, so Start asks the player to agree
// first (user, 2026-12-03): declined, nothing starts; agreed, the run may switch evil
// warnings off for it (QuestRunnerLifecycleTests). A run with a step in a boss room
// marked "stop before entering" asks whether it walks in: either answer starts the run,
// and only "Walk in" lets its walk end inside such a room.
public sealed class QuestRunPanelViewModelTests : IDisposable
{
    private readonly QuestRunWorld _w = new();
    private readonly List<string> _asked = new();
    private readonly List<string> _yesLabels = new();
    private bool _answer;

    public void Dispose() => _w.Dispose();

    private QuestRunPanelViewModel Panel() => new(_w.Runner, (title, body, yes) =>
    {
        _asked.Add(body);
        _yesLabels.Add(yes);
        return Task.FromResult(_answer);
    });

    [Fact]
    public async Task AnEvilActRun_AsksFirst_AndDeclinedStartsNothing()
    {
        _w.ServerFlags[MarkusFlag] = 1;
        using QuestRunPanelViewModel panel = Panel();
        await panel.PreviewAsync(MarkusFlag, 0, "Markus");

        await panel.StartCommand.ExecuteAsync(null);

        Assert.Contains("Commander Markus", Assert.Single(_asked));
        Assert.Equal(QuestRunState.Idle, _w.Status.State);
        Assert.Null(_w.Walker.Destination);
    }

    [Fact]
    public async Task AnEvilActRun_AgreedTo_Starts()
    {
        _w.ServerFlags[MarkusFlag] = 1;
        _answer = true;
        using QuestRunPanelViewModel panel = Panel();
        await panel.PreviewAsync(MarkusFlag, 0, "Markus");

        await panel.StartCommand.ExecuteAsync(null);

        Assert.Single(_asked);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(Quarters, _w.Walker.Destination);
    }

    [Fact]
    public async Task ARunWithNoEvilAct_StartsWithoutAsking()
    {
        using QuestRunPanelViewModel panel = Panel();
        await panel.PreviewAsync(RingFlag, 0, "Ring");

        await panel.StartCommand.ExecuteAsync(null);

        Assert.Empty(_asked);
        Assert.Equal(QuestRunState.Running, _w.Status.State);
    }

    [Fact]
    public async Task ARunWithAStepInAStopBeforeBossRoom_AsksWhetherToWalkIn_AndWalksInWhenToldTo()
    {
        _w.StopBeforeRooms.Add(Lair);
        _w.Present.Add(RatKing);
        _answer = true;
        using QuestRunPanelViewModel panel = Panel();
        await panel.PreviewAsync(RatFlag, 0, "Rat King");

        await panel.StartCommand.ExecuteAsync(null);

        Assert.Contains("rat king (1/5)", Assert.Single(_asked));
        Assert.Equal("Walk in", Assert.Single(_yesLabels));
        Assert.Equal(QuestRunState.Running, _w.Status.State);
        Assert.Equal(Lair, _w.Walker.Destination);
    }

    // No keeps the player's rule and still starts the run, as it started before there was
    // a question: the walk ends a room short and the run pauses for the player to go in.
    [Fact]
    public async Task ARunWithAStepInAStopBeforeBossRoom_AnsweredNo_StartsWithTheRuleKept()
    {
        _w.StopBeforeRooms.Add(Lair);
        _w.Present.Add(RatKing);
        using QuestRunPanelViewModel panel = Panel();
        await panel.PreviewAsync(RatFlag, 0, "Rat King");

        await panel.StartCommand.ExecuteAsync(null);

        Assert.Single(_asked);
        Assert.Equal(QuestRunState.Paused, _w.Status.State);
        Assert.EndsWith("go in yourself, then Resume", _w.Status.Reason);
        Assert.Null(_w.Walker.Destination);
    }
}
