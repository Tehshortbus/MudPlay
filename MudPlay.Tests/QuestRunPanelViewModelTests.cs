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
// warnings off for it (QuestRunnerLifecycleTests).
public sealed class QuestRunPanelViewModelTests : IDisposable
{
    private readonly QuestRunWorld _w = new();
    private readonly List<string> _asked = new();
    private bool _answer;

    public void Dispose() => _w.Dispose();

    private QuestRunPanelViewModel Panel() => new(_w.Runner, (title, body) =>
    {
        _asked.Add(body);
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
}
