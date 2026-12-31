using System.Text;
using MudPlay.Game.Cash;
using MudPlay.Game.Inventory;
using MudPlay.Game.Recovery;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using Xunit;

namespace MudPlay.Tests;

// Lootboxes on a Paradigm realm with personal boss spawns: a boss's drops go into a
// box for each player who fought it. The floor list keeps boxes (and the Adventurer's
// Board) out of the items a pickup tries; our own box is collected once the room's
// fight is over and not asked again after it remains or refuses; a lootbox password
// is masked wherever a sent command is kept, and left off a recalled command.
public sealed class LootboxTests
{
    private const string Password = "hunter2";

    // ----- the floor list ---------------------------------------------

    private sealed class Harness : IDisposable
    {
        public MessageRouter Router { get; } = new();
        public GroundItemTracker Ground { get; }
        public LootboxCollector Collector { get; }
        public ServerFeed Feed { get; }
        public List<string> Sent { get; } = new();
        public bool Enabled { get; set; } = true;
        public bool Fighting { get; set; }

        public Harness(string? ourName = "Raijin")
        {
            DefaultPatterns.Seed(Router);
            Ground = new GroundItemTracker(Router, new CurrencyNaming());
            Feed = new ServerFeed(Router);
            Ground.AttachLineExtractor(Feed.Lines);
            Collector = new LootboxCollector(Router, Ground, () => ourName, () => Enabled, () => Fighting);
            Collector.SetWireSender(b => Sent.Add(Encoding.Latin1.GetString(b).TrimEnd('\r')));
        }

        public void Dispose()
        {
            Collector.Dispose();
            Ground.Dispose();
        }
    }

    [Fact]
    public void FloorList_BoxesAndTheBoardAreNotItems_ACorpseIs()
    {
        using Harness h = new(ourName: null);

        h.Feed.Line("You notice a rusty dagger, lootbox for Raijin, lootbox for Bob, corpse of Raijin and Adventurer's Board here.");

        Assert.Equal(new[] { "a rusty dagger", "corpse of Raijin" }, h.Ground.Items);
        Assert.Equal(new[] { "Raijin", "Bob" }, h.Ground.Lootboxes);
    }

    // ----- collecting our own box ----------------------------------------

    [Fact]
    public void OurBox_IsCollected_OthersAreLeft()
    {
        using Harness h = new();

        h.Feed.Line("You notice lootbox for Bob and lootbox for Raijin here.");

        Assert.Equal(new[] { "collect lootbox for Raijin" }, h.Sent);
        h.Feed.Line("You begin to unpack the lootbox for Raijin...");
        h.Feed.Line("You took a ruby from the lootbox for Raijin.");
        h.Feed.Line("You have collected the lootbox for Raijin.");
        Assert.Null(h.Collector.DescribePending());
        Assert.Single(h.Sent);
    }

    // Several boxes of ours are each collected in turn.
    [Fact]
    public void TwoOfOurBoxes_AreCollectedOneAfterTheOther()
    {
        using Harness h = new();

        h.Feed.Line("You notice lootbox for Raijin and lootbox for Raijin here.");
        h.Feed.Line("You have collected the lootbox for Raijin.");
        h.Feed.Line("You have collected the lootbox for Raijin.");

        Assert.Equal(2, h.Sent.Count);
        Assert.Null(h.Collector.DescribePending());
    }

    [Fact]
    public void FightGoingOn_WaitsForItToEnd()
    {
        using Harness h = new() { Fighting = true };

        h.Feed.Line("You notice lootbox for Raijin here.");
        Assert.Empty(h.Sent);

        h.Fighting = false;
        h.Collector.OnRoomObserved();
        Assert.Equal(new[] { "collect lootbox for Raijin" }, h.Sent);
    }

    [Fact]
    public void SettingOff_NothingIsSent()
    {
        using Harness h = new() { Enabled = false };

        h.Feed.Line("You notice lootbox for Raijin here.");

        Assert.Empty(h.Sent);
    }

    // The kill's materialize line comes before any floor list.
    [Fact]
    public void MaterializeLine_OwesTheBox()
    {
        using Harness h = new();

        h.Collector.NoteAppeared("Raijin");
        h.Collector.OnRoomObserved();

        Assert.Equal(new[] { "collect lootbox for Raijin" }, h.Sent);
    }

    // What's left is more than we can carry: asking again only gets the same answer.
    [Fact]
    public void Remains_IsNotAskedAgainInThisRoom_ButIsInTheNext()
    {
        using Harness h = new();

        h.Feed.Line("You notice lootbox for Raijin here.");
        h.Feed.Line("You cannot carry that much weight!");
        h.Feed.Line("The lootbox for Raijin remains.");
        h.Feed.Line("You notice lootbox for Raijin here.");
        Assert.Single(h.Sent);

        h.Collector.OnRoomChanged();
        h.Feed.Line("You notice lootbox for Raijin here.");
        Assert.Equal(2, h.Sent.Count);
    }

    [Fact]
    public void Refused_IsNotAskedAgain()
    {
        using Harness h = new();

        h.Feed.Line("You notice lootbox for Raijin here.");
        h.Feed.Line("You may not collect the lootbox for Raijin.");
        h.Feed.Line("You notice lootbox for Raijin here.");

        Assert.Single(h.Sent);
        Assert.NotNull(h.Collector.DescribePending());
    }

    // With no box of ours left, the game tries our name as a password: on another
    // player's box it refuses, with none it names the text less that word. Either is
    // the answer to our collect, so nothing is left waiting on it.
    [Theory]
    [InlineData("You may not collect the lootbox for Bob.")]
    [InlineData("You do not see lootbox for here.")]
    public void NoBoxOfOurs_TheAnswerStillEndsTheCollect(string reply)
    {
        using Harness h = new();

        h.Collector.NoteAppeared("Raijin");
        h.Collector.OnRoomObserved();
        h.Feed.Line(reply);
        h.Collector.OnRoomObserved();

        Assert.Single(h.Sent);
        Assert.Contains("none in flight, given up on in this room", h.Collector.DescribePending());
    }

    // ----- the password ----------------------------------------------------

    [Fact]
    public void Password_IsMaskedWhereverASentCommandIsKept()
    {
        Assert.Equal("collect lootbox for Raijin [redacted]", CorpseRecoveryLines.Redact($"collect lootbox for Raijin {Password}"));
        Assert.Equal("coll ruby from lootbox for Raijin [redacted]", CorpseRecoveryLines.Redact($"coll ruby from lootbox for Raijin {Password}"));
        Assert.Equal("set lootboxpw [redacted]", CorpseRecoveryLines.Redact($"set lootboxpw {Password}"));
        Assert.Equal("set lootboxpw off", CorpseRecoveryLines.Redact("set lootboxpw off"));
        Assert.Equal("collect lootbox for Raijin", CorpseRecoveryLines.Redact("collect lootbox for Raijin"));
    }

    [Fact]
    public void Password_IsLeftOffARecalledCommand()
    {
        CommandHistory history = new();

        history.Record($"collect lootbox for Raijin {Password}");
        history.Record($"set lootboxpw {Password};look");

        Assert.Equal(new[] { "collect lootbox for Raijin", "set lootboxpw;look" }, history.Entries);
    }

    // ----- the lines --------------------------------------------------------

    [Theory]
    [InlineData("You begin to unpack the lootbox for Raijin...", LootboxLines.Outcome.Begun)]
    [InlineData("You have collected the lootbox for Raijin.", LootboxLines.Outcome.Collected)]
    [InlineData("The lootbox for Raijin remains.", LootboxLines.Outcome.Remains)]
    [InlineData("You may not collect the lootbox for Raijin.", LootboxLines.Outcome.Refused)]
    [InlineData("You do not see lootbox for Raijin here.", LootboxLines.Outcome.Failed)]
    [InlineData("You took a ruby from the lootbox for Raijin.", LootboxLines.Outcome.None)]
    public void Lines_AreRead(string line, LootboxLines.Outcome outcome) =>
        Assert.Equal(outcome, LootboxLines.Read(line, out _));
}
