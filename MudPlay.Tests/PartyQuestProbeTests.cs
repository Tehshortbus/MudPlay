using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using MudPlay.Game;
using MudPlay.Game.Quests.Tasks;
using MudPlay.Game.Remote;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using Xunit;

namespace MudPlay.Tests;

// The party quest run's `@quest <flag>` check: telepathed to each joined member, read back
// from their QuestQueryHandler's reply through the real ChatRouter.
public sealed class PartyQuestProbeTests
{
    private readonly MessageRouter _router = new();
    private readonly PartyState _party = new() { IsInParty = true };
    private readonly List<byte[]> _wire = new();
    private readonly List<Action> _windows = new();
    private readonly PartyQuestProbe _probe;
    private readonly PartyBroadcaster _broadcaster;

    public PartyQuestProbeTests()
    {
        DefaultPatterns.Seed(_router);
        ChatRouter chat = new(_router);
        PartyBroadcaster broadcaster = new(_party);
        _broadcaster = broadcaster;
        broadcaster.SetWireSender(_wire.Add);
        _probe = new PartyQuestProbe(broadcaster, chat, _party, armWindow: (_, elapsed) => _windows.Add(elapsed), log: null);
        _party.Members.Add(new PartyMember { Name = "Leader", IsSelf = true });
        _party.Members.Add(new PartyMember { Name = "Bo Smith" });
        _party.Members.Add(new PartyMember { Name = "Cy" });
        _party.Members.Add(new PartyMember { Name = "Di", IsInvited = true });
    }

    private void Reply(string sender, string message)
    {
        string line = $"{sender} telepaths: {message}";
        _router.Dispatch(new Terminal.LineExtractor.EmittedLine(
            line, new Terminal.CellAttributes[line.Length], DateTimeOffset.UnixEpoch, IsPromptLine: false));
    }

    [Fact]
    public async Task EachJoinedMember_IsAsked_AndTheirStepsAreRead()
    {
        Task<PartyQuestProbe.Result<int>> asked = _probe.QueryFlagAsync(134, TimeSpan.FromSeconds(16));

        Assert.Equal(new[] { "/Bo @quest 134\r", "/Cy @quest 134\r" }, _wire.Select(b => Encoding.Latin1.GetString(b)));
        Reply("Bo", "{Sunstone Wristband: none marked complete. Abil: 134 step 6}");
        Assert.False(asked.IsCompleted);
        Reply("Cy", "{Sunstone Wristband: none marked complete. Abil: 134 step 7}");

        Assert.True(asked.IsCompleted);
        PartyQuestProbe.Result<int> result = await asked;
        Assert.Equal(6, result.Answers["Bo"]);
        Assert.Equal(7, result.Answers["Cy"]);
        Assert.Empty(result.Unanswered);
    }

    // A member who can't read the flag, or never answers (no Query quests grant for the
    // asker), is unanswered once the window ends; another flag's step is no answer.
    [Fact]
    public async Task AMemberWithNoStep_IsUnanswered_WhenTheWindowEnds()
    {
        Task<PartyQuestProbe.Result<int>> asked = _probe.QueryFlagAsync(134, TimeSpan.FromSeconds(16));
        Reply("Bo", "{Sunstone Wristband: none marked complete. Abil: 134 unavailable}");
        Reply("Cy", "{Good align 1 marked complete. Abil: 126 step 6}");
        Assert.False(asked.IsCompleted);
        Assert.Single(_windows);
        _windows[0]();

        Assert.True(asked.IsCompleted);
        PartyQuestProbe.Result<int> result = await asked;
        Assert.Empty(result.Answers);
        Assert.Equal(new[] { "Bo", "Cy" }, result.Unanswered.Order());
    }

    // `@quest task`: the member's reply is their ledger as QuestTaskReport writes it, read
    // back for the kind asked about; a member with none of that kind under way answers too.
    [Fact]
    public async Task ATaskQuery_ReadsEachMembersTaskAndCounts_FromTheirLedgerReply()
    {
        QuestTaskLedger bo = new()
        {
            Daily = new QuestTaskProgress
            {
                Name = "Vermin Control",
                Goals =
                {
                    new QuestTaskGoal { Label = "giant rats killed", Done = 21, Wanted = 25 },
                    new QuestTaskGoal { Label = "Greater Rat defeated", Done = 0, Wanted = 1 },
                },
            },
            DailiesLeft = 4,
        };
        Task<PartyQuestProbe.Result<PartyQuestProbe.TaskAnswer>> asked = _probe.QueryTasksAsync(QuestTaskKind.Daily, TimeSpan.FromSeconds(6));

        Assert.Equal(new[] { "/Bo @quest task\r", "/Cy @quest task\r" }, _wire.Select(b => Encoding.Latin1.GetString(b)));
        Assert.Equal("Tasks: daily Vermin Control [giant rats killed 21/25 | Greater Rat defeated 0/1]; weekly none; dailies left 4",
            QuestTaskReport.Format(bo));
        Reply("Bo", "{" + QuestTaskReport.Format(bo) + "}");
        Reply("Cy", "{" + QuestTaskReport.Format(new QuestTaskLedger { DailiesLeft = 5 }) + "}");

        Assert.True(asked.IsCompleted);
        PartyQuestProbe.Result<PartyQuestProbe.TaskAnswer> result = await asked;
        QuestTaskProgress under = Assert.IsType<QuestTaskProgress>(result.Answers["Bo"].Under);
        Assert.Equal("Vermin Control", under.Name);
        Assert.Equal(new[] { ("giant rats killed", 21, 25), ("Greater Rat defeated", 0, 1) },
            under.Goals.Select(g => (g.Label, g.Done, g.Wanted)));
        Assert.Null(result.Answers["Cy"].Under);
        Assert.Empty(result.Unanswered);
    }

    private void Say(string line) => _router.Dispatch(new Terminal.LineExtractor.EmittedLine(
        line, new Terminal.CellAttributes[line.Length], DateTimeOffset.UnixEpoch, IsPromptLine: false));

    private List<string> Sent() => _wire.Select(b => Encoding.Latin1.GetString(b)).ToList();

    // A check is said once to the members in the room and telepathed to the rest; a
    // directed-say answer and a telepathed one are both read.
    [Fact]
    public async Task ACheck_IsSaidToTheRoom_TelepathedToTheRest_AndBothAnswersRead()
    {
        _broadcaster.PlayersHere = () => new[] { "Bo", "Stranger" };

        Task<PartyQuestProbe.Result<string>> asked = _probe.QueryRoostAsync(3, 200000, TimeSpan.FromSeconds(6));

        Assert.Equal(new[] { ".@roostcheck 3 200000\r", "/Cy @roostcheck 3 200000\r" }, Sent());
        Say("Bo says (to you) \"{Roost 3: ok}\"");
        Reply("Cy", "{Roost 3: no mark}");

        Assert.True(asked.IsCompleted);
        PartyQuestProbe.Result<string> result = await asked;
        Assert.Equal("ok", result.Answers["Bo"]);
        Assert.Equal("no mark", result.Answers["Cy"]);
    }

    // A check ticked on Settings → Talk, or any check while sneaking, telepaths every
    // member; another check's box leaves this one said.
    [Theory]
    [InlineData(PartyCheck.Roost, false, true)]
    [InlineData(PartyCheck.Quest, true, true)]
    [InlineData(PartyCheck.Quest, false, false)]
    public void ByTelepathOrStealthed_EveryMemberIsTelepathed(PartyCheck ticked, bool stealthed, bool telepathed)
    {
        _broadcaster.PlayersHere = () => new[] { "Bo", "Cy" };
        _broadcaster.ChecksByTelepath = new HashSet<PartyCheck> { ticked };
        _broadcaster.Stealthed = () => stealthed;

        _ = _probe.QueryRoostAsync(3, 200000, TimeSpan.FromSeconds(6));

        Assert.Equal(telepathed
            ? new[] { "/Bo @roostcheck 3 200000\r", "/Cy @roostcheck 3 200000\r" }
            : new[] { ".@roostcheck 3 200000\r" }, Sent());
    }
}
