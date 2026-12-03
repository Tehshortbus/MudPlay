using MudPlay.Game;
using MudPlay.Models.Settings;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using Xunit;

namespace MudPlay.Tests;

// The BBS host's own messages reach the conversation window as SERVER entries, each
// gathered over the rows it spans. Fed as the host writes them (its markers, beeps
// and colours) through the emulator, one server read per Raw call.
public sealed class ChatRouterBbsMessageTests : IDisposable
{
    private readonly MessageRouter _router = new();
    private readonly ServerFeed _feed;
    private readonly ChatRouter _chat;
    private readonly List<ChatLogEntry> _entries = new();
    private BbsProfile? _bbs;

    public ChatRouterBbsMessageTests()
    {
        DefaultPatterns.Seed(_router);
        _feed = new ServerFeed(_router);
        _chat = new ChatRouter(_router, () => false);
        _chat.BbsMessageRules = () => BbsMessageRule.For(_bbs);
        _chat.EntryClassified += _entries.Add;
    }

    private IEnumerable<string> ServerMessages() =>
        _entries.Where(e => e.Channel == ChatChannel.Server).Select(e => e.Message);

    [Fact]
    public void ASysopBroadcast_IsOneServerEntry_HeaderAndMessage()
    {
        _feed.Raw("\u001b[1;33m\a!!!\u001b[0m\r\n\r\nFrom Sysop:\r\nThe realm restarts for a patch at 10pm.\r\n\r\n");

        ChatLogEntry e = Assert.Single(_entries);
        Assert.Equal(ChatChannel.Server, e.Channel);
        Assert.Null(e.Speaker);
        Assert.Equal("From Sysop: The realm restarts for a patch at 10pm.", e.Message);
    }

    [Fact]
    public void TheNightlyShutdownWarning_IsJoinedAcrossItsRows()
    {
        _feed.Raw("\u001b[1;35m***\a\u001b[0m\r\n\r\n"
            + "Sorry to interrupt here, but the BBS will be shutting\r\n"
            + "down in 5 minutes for the nightly \"auto-cleanup\"\r\n"
            + "process.  Please finish up and log off... thank you!\r\n");

        Assert.Equal(new[]
        {
            "Sorry to interrupt here, but the BBS will be shutting down in 5 minutes for the nightly "
            + "\"auto-cleanup\" process. Please finish up and log off... thank you!",
        }, ServerMessages());
    }

    // The sysop's own shutdown puts a blank row before its "Thank you!", which ends the
    // message there.
    [Fact]
    public void AShutdownWarning_EndsAtABlankRow()
    {
        _feed.Raw("***\a\r\n\r\nSorry to interrupt here, but the BBS will be shutting\r\n"
            + "down in 3 minutes.  Please finish up and log off...\r\n\r\nThank you!\r\n");

        Assert.Equal(new[]
        {
            "Sorry to interrupt here, but the BBS will be shutting down in 3 minutes. Please finish up and log off...",
        }, ServerMessages());
    }

    [Fact]
    public void ABlankRow_EndsAMessage_ShortOfItsRows()
    {
        _bbs = new BbsProfile { SysopBroadcastLines = 4 };
        _feed.Raw("From Sysop:\r\nback in five\r\n\r\nObvious exits: north\r\n");

        Assert.Equal(new[] { "From Sysop: back in five" }, ServerMessages());
    }

    [Fact]
    public void ATimeLimitWarning_IsCaught()
    {
        _feed.Raw("***\a\r\n\r\nYou're just about all out of time for today!  Please finish up and\r\n"
            + "log off...  (This is your one minute warning.)\r\n");

        Assert.Equal(new[]
        {
            "You're just about all out of time for today! Please finish up and log off... (This is your one minute warning.)",
        }, ServerMessages());
    }

    [Fact]
    public void APage_WithText_TakesTheNextRow_AndWithout_EndsOnItsOwn()
    {
        _feed.Raw("***\r\n\aBob is paging you from MajorMUD:\r\nmeet at the bank\r\n");
        _feed.Raw("***\r\n\aBob is paging you from MajorMUD!\r\nA thin carrion beast creeps in the room from nowhere.\r\n");

        Assert.Equal(new[] { "Bob is paging you from MajorMUD: meet at the bank", "Bob is paging you from MajorMUD!" },
            ServerMessages());
    }

    [Fact]
    public void AMessage_EndsWithItsRead_SoTheGamesNextLineIsntTaken()
    {
        _feed.Raw("Sorry to interrupt here, but the BBS will be shutting\r\n");
        _feed.Raw("Obvious exits: north, south\r\n");

        Assert.Equal(new[] { "Sorry to interrupt here, but the BBS will be shutting" }, ServerMessages());
    }

    [Fact]
    public void ABoardsOwnText_ReplacesTheBuiltInOne()
    {
        _bbs = new BbsProfile { SysopBroadcastText = "SYSOP BROADCAST", SysopBroadcastLines = 1 };
        _feed.Raw("From Sysop:\r\nnot this board's wording\r\n");
        _feed.Raw("*** SYSOP BROADCAST: double exp this weekend ***\r\nObvious exits: north\r\n");

        Assert.Equal(new[] { "*** SYSOP BROADCAST: double exp this weekend ***" }, ServerMessages());
    }

    [Fact]
    public void EachRowOfAMessage_IsMarkedForTheUnrecognizedLineWatcher_AndTheGamesNextRowIsNot()
    {
        List<bool> marks = new();
        _router.LineDispatched += _ => marks.Add(_chat.LastLineWasBbsMessage);
        _feed.Raw("From Sysop:\r\nback in five\r\nObvious exits: north\r\n");

        Assert.Equal(new[] { true, true, false }, marks);
    }

    [Fact]
    public void TheGodsTellYou_IsAServerEntry()
    {
        _feed.Line("The gods tell you: please stop camping the dragon.");

        Assert.Equal(new[] { "The gods tell you: please stop camping the dragon." }, ServerMessages());
    }

    public void Dispose() => _chat.Dispose();
}
