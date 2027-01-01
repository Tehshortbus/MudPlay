using System.Text;
using MudPlay.Game;
using MudPlay.Game.Combat;
using MudPlay.Game.Remote;
using MudPlay.Models.GameData;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using Xunit;

namespace MudPlay.Tests;

// @spawns on a realm with personal boss spawns: it sends `spawns`, reads the listing
// off the wire, and answers with the spawn flags held and the summon charges (banked,
// available, the next timed charge). With no listing in time, or none that can be sent,
// it answers from the last one.
public sealed class SpawnsQueryTests
{
    private readonly MessageRouter _router = new();
    private readonly ServerFeed _feed;
    private readonly ManualClock _clock = new();
    private readonly List<string> _sent = new();
    private readonly List<byte[]> _wire = new();
    private readonly BossSpawnsRead _read;
    private bool _personal = true;
    private bool _held;

    public SpawnsQueryTests()
    {
        DefaultPatterns.Seed(_router);
        _feed = new ServerFeed(_router);
        ChatRouter chat = new(_router);
        PlayerDatabase players = new(new ProfileService(), () => null);
        RemoteCommandManager engine = new(chat, new PartyState(), players, now: () => _clock.Now);
        engine.SetWireSender(_wire.Add);
        players.RecordObservation("Bob", null, null, null, null, null, null, _clock.Now.UtcDateTime);
        players.EditCustomization("Bob", new PlayerCustomization(RemoteControls: PlayerRemoteControls.QueryBossTimers));

        _read = new BossSpawnsRead(_router, () => _personal, () => _held, _sent.Add, now: () => _clock.Now);
        BossMarks marks = new(TestProfiles.Loaded(), species: n => n, now: () => _clock.Now);
        _read.Listed += marks.ReplaceAll;
        _ = new SpawnsQueryHandler(engine, _read, () => _personal, marks.Running,
            now: () => _clock.Now, arm: _clock.Arm);
    }

    private void BobAsks() =>
        ChatLines.Hear(_router, new ChatLine(ChatChannel.TelepathIncoming, "Bob", "@spawns"));

    private List<string> Replies() => _wire
        .Select(b => Encoding.Latin1.GetString(b).TrimEnd('\r'))
        .Select(s => s[(s.IndexOf('{') + 1)..s.LastIndexOf('}')])
        .ToList();

    private void Listing(IEnumerable<string> marks, IEnumerable<string>? charges)
    {
        _feed.Line("");
        _feed.Line("Active boss spawn flags:");
        foreach (string row in marks) _feed.Line(row);
        if (charges is not null)
        {
            _feed.Line("");
            foreach (string row in charges) _feed.Line(row);
        }
        _feed.Line("");
        _feed.Prompt();
    }

    private static readonly string[] BankFull =
    [
        "Summon charge progress:",
        "  Exp:                   0 to go  (ready, spend a charge to bank it)",
        "  Unique monsters:       100/100  (ready, charge bank is full)",
        "  Next timed charge in:  Now! (ready, charge bank is full)",
        "",
        "Banked summon charges: 1/1",
        "Total available summon charges: 1/1",
    ];

    // The answer waits on the listing it asked for, and is what that listing showed:
    // the flags soonest first, then the charges.
    [Fact]
    public void Request_SendsSpawns_AndAnswersWithTheListing()
    {
        BobAsks();

        Assert.Equal(["spawns"], _sent);
        Assert.Empty(_wire);

        Listing(["ancient willow                13h", "crimson mist                  29m", "huge basilisk                 32m"], BankFull);

        Assert.Equal(
        [
            "flags: crimson mist 29m, huge basilisk 32m, ancient willow 13h00m",
            "charges: 1/1 banked, 1/1 available, next timed charge now (ready, charge bank is full)",
        ], Replies());
    }

    // No listing in time: the answer is the last one, the timed charge counted on.
    [Fact]
    public void NoListingInTime_AnswersFromTheLastOne()
    {
        Listing([],
        [
            "Summon charge progress:",
            "  Next timed charge in:  2d 22h 59m",
            "",
            "Banked summon charges: 0/1",
            "Total available summon charges: 0/5",
        ]);
        _clock.Advance(TimeSpan.FromHours(1));

        BobAsks();
        Assert.Empty(_wire);
        _clock.Advance(TimeSpan.FromSeconds(8));

        // Rounded down, as the game rounds its own.
        Assert.Equal(["no spawn flags", "charges: 0/1 banked, 0/5 available, next timed charge in 2d 21h 58m"], Replies());
    }

    // `spawns` can't go out (out of the game, the send gate held): answered at once.
    [Fact]
    public void CannotSend_AnswersAtOnce()
    {
        _held = true;

        BobAsks();

        Assert.Empty(_sent);
        Assert.Equal(["no spawn flags", "charges: not read yet"], Replies());
    }

    // A realm without summon charges ends the listing after the marks.
    [Fact]
    public void RealmWithoutCharges_SaysSo()
    {
        BobAsks();
        Listing(["crimson mist                  29m"], charges: null);

        Assert.Equal(["flags: crimson mist 29m", "charges: none on this realm"], Replies());
    }

    [Fact]
    public void OtherRealms_HaveNone()
    {
        _personal = false;

        BobAsks();

        Assert.Empty(_sent);
        Assert.Equal(["no personal boss spawns on this realm"], Replies());
    }
}
