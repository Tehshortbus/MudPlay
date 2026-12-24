using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MudPlay.Game.Map;
using MudPlay.Game.Quests;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// The roost marks a character holds, kept on their profile: read from the server's
// ability list, an `abil` read, or standing in the roost; only the marks a flight asks
// for are kept, and one known held is never asked about again.
public sealed class RoostMarksTests
{
    private static readonly RoomKey RoostB = new(1, 10);
    private readonly ProfileService _profile = TestProfiles.Loaded();
    private readonly Dictionary<int, int> _server = new();
    private bool _serverHeld;
    private readonly RoostMarks _marks;

    public RoostMarksTests()
    {
        _marks = new RoostMarks(_profile, () => new HashSet<int> { 248, 249 },
            room => room == RoostB ? 249 : null,
            ability => _serverHeld ? _server.GetValueOrDefault(ability) : null);
    }

    [Fact]
    public void OnlyRoostMarks_AreKept_OnTheProfile()
    {
        _marks.Record(new Dictionary<int, int> { [249] = 1, [126] = 16 }, "abil");

        Assert.Equal(1, _marks.ValueOf(249));
        Assert.Null(_marks.ValueOf(248));
        Assert.Null(_marks.ValueOf(126));
        Assert.Equal(new[] { 249 }, _profile.Current!.RoostMarks!.Keys);
        Assert.Equal("abil", _profile.Current.RoostMarks[249].Source);
    }

    [Fact]
    public void StandingInARoost_GrantsItsMark()
    {
        _marks.NoteStoodIn(new RoomKey(1, 2));
        Assert.Null(_marks.ValueOf(249));

        _marks.NoteStoodIn(RoostB);
        Assert.Equal(1, _marks.ValueOf(249));
    }

    // The server's list gives every mark, held or not (an ability it leaves out is 0).
    [Fact]
    public void TheServersList_GivesEveryMark()
    {
        _serverHeld = true;
        _server[248] = 1;

        _marks.TakeServerList();

        Assert.Equal(1, _marks.ValueOf(248));
        Assert.Equal(0, _marks.ValueOf(249));
        Assert.Equal(new[] { 249 }, _marks.NotKnownHeld());
    }

    // At login with no server list: each mark not known held is read with `abil`, and the
    // game's answer is kept.
    [Fact]
    public async Task AtLogin_TheMarksNotKnownHeld_AreReadWithAbil()
    {
        _marks.Record(new Dictionary<int, int> { [248] = 1 }, "GMCP");
        List<string> sent = new();
        ServerFeed feed = new();
        using QuestFlagProbe probe = new(command =>
        {
            sent.Add(command);
            if (command == "abil 249") feed.Line("granted: Wallfoot(249)          0001");
        })
        { PerFlagPace = TimeSpan.Zero, SettleWindow = TimeSpan.Zero };
        probe.AttachLineExtractor(feed.Lines);

        await _marks.ReadAtLoginAsync(probe, serverListHeld: false);

        Assert.Equal(new[] { "abil 249" }, sent);

        Assert.Equal(1, _marks.ValueOf(249));
        Assert.Equal("abil at login", _profile.Current!.RoostMarks![249].Source);
        Assert.Empty(_marks.NotKnownHeld());
    }
}
