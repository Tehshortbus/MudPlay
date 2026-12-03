using MudPlay.Game;
using MudPlay.Game.Leaderboard;
using MudPlay.Models.GameData;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using Xunit;

namespace MudPlay.Tests;

// Anomaly's "<name> has rerolled and left the Realm." deletes the character, and the
// name may come back as another race and class (user, 2026-12-03): what was learned
// about the character goes, how we stand with the person and our settings for them
// stay, and the character leaves the toplist captures. The line goes in through the
// emulator.
public sealed class PlayerRerollWatcherTests : IDisposable
{
    private static readonly DateTime Then = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Now = new(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc);

    private readonly MessageRouter _router = new();
    private readonly ServerFeed _feed;
    private readonly PlayerDatabase _players = new(new ProfileService(), () => null);
    private readonly LeaderboardSnapshotStore _leaderboards = new();
    private readonly PlayerRerollWatcher _watcher;
    private readonly ChatRouter _chat;
    private readonly List<ChatLogEntry> _chatEntries = new();

    public PlayerRerollWatcherTests()
    {
        DefaultPatterns.Seed(_router);
        _feed = new ServerFeed(_router);
        _watcher = new PlayerRerollWatcher(_router, _players, _leaderboards, () => Now);
        _chat = new ChatRouter(_router, () => false);
        _chat.EntryClassified += _chatEntries.Add;

        _players.RecordObservation("Yar Stonefist", "Warrior", "Dwarf", "Good", "Brute", "Bug Busters", null, Then);
        _players.RecordLevel("Yar", 30, Then);
        _players.RecordVersion("Yar", "MudPlay 3.212.0", Then);
        _players.SetAccountName("Yar", "yaracct");
        _players.SetRelationship("Yar", PlayerRelationship.Friend, null);
        _players.EditCustomization("Yar", new PlayerCustomization(
            RemoteControls: PlayerRemoteControls.QueryHealthStatus, InviteToPartyIfSeen: true, Notes: "our tank"));
        _players.RecordObservation("Bob", "Mage", "Elf", "Neutral", "Apprentice", null, null, Then);

        _leaderboards.Add(new LeaderboardSnapshot(new DateTimeOffset(Then), 2, new[]
        {
            new LeaderboardEntry(1, "Yar Stonefist", "Warrior", "Bug Busters", 900_000),
            new LeaderboardEntry(2, "Bob", "Mage", "None", 500_000),
        }));
    }

    [Fact]
    public void TheCharactersRecord_IsCleared_ButTheRelationshipAndSettingsStay()
    {
        _feed.Line("Yar has rerolled and left the Realm.");

        PlayerRecord yar = _players.Find("Yar")!;
        Assert.Equal("Yar", yar.DisplayName);
        Assert.Null(yar.Class);
        Assert.Null(yar.Race);
        Assert.Null(yar.Alignment);
        Assert.Null(yar.Title);
        Assert.Null(yar.Gang);
        Assert.Null(yar.Level);
        Assert.Equal(Now, yar.FirstSeenUtc);
        Assert.Equal(PlayerRelationship.Friend, yar.Relationship);
        Assert.Equal("yaracct", yar.AccountName);
        Assert.Equal("MudPlay 3.212.0", yar.Version);
        Assert.Equal(PlayerRemoteControls.QueryHealthStatus, yar.RemoteControls);
        Assert.True(yar.InviteToPartyIfSeen);
        Assert.Equal("our tank", yar.Notes);

        Assert.Equal("Mage", _players.Find("Bob")!.Class);
    }

    [Fact]
    public void TheCharacter_LeavesTheToplist_AndAFullCaptureStillReadsAsCutOff()
    {
        _feed.Line("Yar has rerolled and left the Realm.");

        LeaderboardSnapshot snapshot = Assert.Single(_leaderboards.Snapshots);
        Assert.Equal("Bob", Assert.Single(snapshot.Entries).Name);
        Assert.False(snapshot.IsComplete);
    }

    [Fact]
    public void TheConversation_SaysRerolled_Once()
    {
        _feed.Line("Yar has rerolled and left the Realm.");
        _feed.Line("Bob just left the Realm.");

        Assert.Equal(new[] { ("Yar", "rerolled and left the Realm"), ("Bob", "left the Realm") },
            _chatEntries.Select(e => (e.Speaker!, e.Message)));
    }

    [Fact]
    public void APlainDeparture_ClearsNothing()
    {
        _feed.Line("Yar just left the Realm.");

        Assert.Equal("Warrior", _players.Find("Yar")!.Class);
        Assert.Equal(2, _leaderboards.Snapshots[0].Entries.Count);
    }

    [Fact]
    public void ARerollIsADeparture_ForEveryoneWatchingPlayersLeave()
    {
        List<string> left = new();
        using IDisposable sub = _router.Subscribe(KnownPatterns.PlayerExits, m => left.Add(m.Groups[0]));
        _feed.Line("Yar has rerolled and left the Realm.");

        Assert.Equal(new[] { "Yar" }, left);
    }

    public void Dispose()
    {
        _watcher.Dispose();
        _chat.Dispose();
    }
}
