using System.Text.Json;
using MudPlay.Game;
using MudPlay.Game.Gmcp;
using MudPlay.Game.Quests;
using MudPlay.Models.Profile;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// The server's ability package (Anomaly.Char.Abilities) as quest progress: from the
// wire, through the session's GMCP integration and the quest-flag authority, onto the
// character's quest log; and the authority's own fresh read over the text feed.
public sealed partial class GmcpIntegrationTests
{
    private const string AbilityPackage = "Anomaly.Char.Abilities";

    // The quest log's side as the client wires it: a game-data set with two quests
    // (flag 500 complete at 3, flag 501 at 2), a loaded profile, the completion sync,
    // and the authority bound to the session with an `abil` reader on its feed.
    private sealed class QuestFlagLayers : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "mudplay-questflags-" + Path.GetRandomFileName());
        public ProfileService Profile { get; } = TestProfiles.Loaded();
        public QuestFlagSyncManager Sync { get; }
        public QuestFlagAuthority Flags { get; }
        public List<string> Sent { get; } = new();
        public List<QuestFlagReading> Changes { get; } = new();
        public int Invalidations { get; private set; }
        // What the server does when a command reaches it.
        public Action<string>? Answer { get; set; }
        // False while the character isn't known yet (no stat screen read).
        public bool CharacterKnown { get; set; } = true;

        public QuestFlagLayers(Session session)
        {
            string set = Path.Combine(_root, "flags");
            Directory.CreateDirectory(set);
            File.WriteAllText(Path.Combine(set, "TBInfo.json"), JsonSerializer.Serialize(new[]
            {
                new Dictionary<string, object> { ["Action"] = "giveability 500 3" },
                new Dictionary<string, object> { ["Action"] = "giveability 501 2" },
            }));
            GameDataCache cache = new(_root);
            cache.SwitchSet("flags");
            Sync = new QuestFlagSyncManager(
                cache, Profile, new QuestStore(), new QuestFlagProbe(_ => { }),
                realm: () => RealmType.ParaMud, hasSysopPowers: () => false, characterName: () => "Tester",
                classId: () => null, enabled: () => false, isInRealm: () => true, reannounce: () => { },
                availableQuests: () => Array.Empty<QuestAvailabilityInfo>());
            QuestFlagProbe reader = new(command =>
            {
                Sent.Add(command);
                Answer?.Invoke(command);
            })
            { PerFlagPace = TimeSpan.Zero, SettleWindow = TimeSpan.Zero };
            reader.AttachLineExtractor(session.Feed.Lines);
            Flags = new QuestFlagAuthority(reader, onAnomaly: () => session.Gmcp.InAnomalySession, mark: values =>
            {
                if (!CharacterKnown) return false;
                Sync.MarkObserved(values);
                return true;
            });
            Flags.Changed += Changes.Add;
            Flags.Invalidated += () => Invalidations++;
            session.Gmcp.BindQuestFlags(Flags);
        }

        public QuestProgress? Quest(int flag) => Profile.Current!.QuestLog?.FirstOrDefault(p => p.Flag == flag);
        public QuestFlagRead? Read(int flag) =>
            Profile.Current!.QuestFlagReads is { } reads && reads.TryGetValue(flag, out QuestFlagRead? read) ? read : null;

        public void Dispose()
        {
            try { Directory.Delete(_root, recursive: true); }
            catch (IOException) { /* best-effort cleanup of a temp folder */ }
        }
    }

    // One row of the package: each source's own part (null: that source doesn't carry
    // it) and a total that also counts gear and spells.
    private static object Ability(int id, int? granted, int? worn = null, int? spells = null) => new
    {
        id,
        name = "Ability" + id,
        total = (granted ?? 0) + (worn ?? 0) + (spells ?? 0),
        aggregation = "sum",
        sources = new { granted, worn, spells },
    };

    private static void SendAbilities(Session session, params object[] abilities) =>
        session.Send(AbilityPackage, new { abilities });

    [Fact]
    public void AbilityPackage_Active_MarksTheQuestLogFromTheGrantedPartOnly()
    {
        using Session session = new();
        using QuestFlagLayers layers = new(session);
        EnterMilestone2(session);

        // 501's total (6) is past its complete value (2); its granted part (1) is not.
        SendAbilities(session, Ability(2, granted: 780), Ability(500, granted: 3), Ability(501, granted: 1, worn: 5));

        Assert.Equal(QuestFlagReadSource.ServerPackage, layers.Flags.Current(500).Source);
        Assert.True(layers.Quest(500)!.Complete);
        Assert.Equal(3, layers.Quest(500)!.FlagValue);
        Assert.False(layers.Quest(501)!.Complete);
        Assert.Equal(1, layers.Quest(501)!.FlagValue);
        Assert.Equal(3, layers.Read(500)!.Value);
        Assert.Equal(1, layers.Read(501)!.Value);
        Assert.Null(layers.Read(2));

        QuestFlagReading held = layers.Flags.Current(501);
        Assert.Equal(QuestFlagReadKind.Granted, held.Kind);
        Assert.Equal(1, held.Stage);
        Assert.Equal(QuestFlagReadSource.ServerPackage, held.Source);
        Assert.Contains(layers.Changes, c => c is { Flag: 500, Kind: QuestFlagReadKind.Granted, Value: 3 });
    }

    [Fact]
    public void AbilityPackage_KeepsAFlagNotCarried_OneOnlyGearCarries_AndOneGrantedAtZeroApart()
    {
        using Session session = new();
        using QuestFlagLayers layers = new(session);
        EnterMilestone2(session);

        // 500: only gear carries it. 501: granted at 0. 502: not in the package at all.
        SendAbilities(session, Ability(500, granted: null, worn: 4), Ability(501, granted: 0));

        Assert.Equal(QuestFlagReadKind.NotGranted, layers.Flags.Current(500).Kind);
        Assert.Equal(0, layers.Flags.Current(500).Stage);
        Assert.Null(layers.Read(500));
        Assert.Null(layers.Quest(500));

        QuestFlagReading zero = layers.Flags.Current(501);
        Assert.Equal(QuestFlagReadKind.Granted, zero.Kind);
        Assert.Equal(0, zero.Value);
        Assert.Equal(0, layers.Read(501)!.Value);

        Assert.Equal(QuestFlagReadKind.NotGranted, layers.Flags.Current(502).Kind);
        Assert.True(layers.Flags.Current(502).IsKnown);
        Assert.Null(layers.Read(502));
        Assert.DoesNotContain(layers.Profile.Current!.QuestLog ?? [], p => p.Complete);
    }

    [Fact]
    public void AbilityPackage_InShadowOrOff_SaysNothingOfTheFlags()
    {
        using Session session = new(active: false);
        using QuestFlagLayers layers = new(session);
        EnterMilestone2(session);

        SendAbilities(session, Ability(500, granted: 3));

        Assert.False(layers.Flags.Current(500).IsKnown);
        Assert.Null(layers.Quest(500));
        Assert.Null(layers.Read(500));

        // Made Active, the snapshot in hand is the client's to read.
        session.Gmcp.State.SetMode(AbilityPackage, GmcpMode.Active);
        Assert.Equal(3, layers.Flags.Current(500).Stage);
        Assert.True(layers.Quest(500)!.Complete);

        // Turned Off, it is set aside, and the mark it made stays.
        int epoch = layers.Flags.Epoch;
        session.Gmcp.State.SetMode(AbilityPackage, GmcpMode.Off);
        Assert.False(layers.Flags.Current(500).IsKnown);
        Assert.True(layers.Flags.Epoch > epoch);
        Assert.True(layers.Quest(500)!.Complete);
    }

    [Fact]
    public void AbilityPackage_NeverClearsAMark_TheServersOrTheUsers()
    {
        using Session session = new();
        using QuestFlagLayers layers = new(session);
        layers.Profile.Current!.QuestLog = [new QuestProgress(501, 0) { Complete = true }];
        EnterMilestone2(session);

        SendAbilities(session, Ability(500, granted: 3), Ability(501, granted: 0));
        Assert.True(layers.Quest(500)!.Complete);

        // The flag is gone from what the character carries (a reset realm, say).
        SendAbilities(session, Ability(501, granted: 0));

        Assert.Equal(QuestFlagReadKind.NotGranted, layers.Flags.Current(500).Kind);
        Assert.Contains(layers.Changes, c => c is { Flag: 500, Kind: QuestFlagReadKind.NotGranted });
        Assert.True(layers.Quest(500)!.Complete);
        Assert.True(layers.Quest(501)!.Complete);
    }

    [Fact]
    public void AbilityPackage_GoesWithItsSession()
    {
        using Session session = new();
        using QuestFlagLayers layers = new(session);
        EnterMilestone2(session);
        SendAbilities(session, Ability(500, granted: 1));
        Assert.Equal(1, layers.Flags.Current(500).Stage);
        int epoch = layers.Flags.Epoch;

        // Another character on the same connection: nothing held is about it.
        session.Send("Anomaly.Session.Reset", new { scope = "all", reason = "character" });

        Assert.False(layers.Flags.Current(500).IsKnown);
        Assert.True(layers.Flags.Epoch > epoch);
        Assert.Equal(1, layers.Invalidations);

        SendAbilities(session, Ability(500, granted: 2));
        Assert.Equal(2, layers.Flags.Current(500).Stage);

        session.Gmcp.Disconnected();
        Assert.False(layers.Flags.Current(500).IsKnown);
        Assert.False(layers.Flags.OnAnomaly);
        Assert.Equal(2, layers.Invalidations);
    }

    [Fact]
    public void AbilityPackage_WaitsForTheCharacterBeforeItMarks()
    {
        using Session session = new();
        using QuestFlagLayers layers = new(session) { CharacterKnown = false };
        EnterMilestone2(session);

        SendAbilities(session, Ability(500, granted: 3));
        Assert.Equal(3, layers.Flags.Current(500).Stage);
        Assert.Null(layers.Quest(500));

        // The stat screen is in: what was held is offered again.
        layers.CharacterKnown = true;
        layers.Flags.OfferHeld();

        Assert.True(layers.Quest(500)!.Complete);
    }

    // The server's own bytes: the ability package of a captured session, as its telnet
    // frames carried it, read row by row against what the authority then answers.
    [Fact]
    public void CapturedAbilityPackage_ReadsEachRowsGrantedPart()
    {
        using Session session = new();
        using QuestFlagLayers layers = new(session);

        session.ReplayCapture("14-milestone2-client-active");

        JsonElement package = session.Read(() => session.Gmcp.State.Snapshot(AbilityPackage)!.Value);
        Assert.Equal(QuestFlagReadSource.ServerPackage, layers.Flags.Current(1).Source);
        int granted = 0, carriedOnly = 0;
        foreach (JsonElement row in package.GetProperty("abilities").EnumerateArray())
        {
            int id = row.GetProperty("id").GetInt32();
            JsonElement own = row.GetProperty("sources").GetProperty("granted");
            QuestFlagReading reading = layers.Flags.Current(id);
            if (own.ValueKind == JsonValueKind.Null)
            {
                Assert.Equal(QuestFlagReadKind.NotGranted, reading.Kind);
                carriedOnly++;
            }
            else
            {
                Assert.Equal(QuestFlagReadKind.Granted, reading.Kind);
                Assert.Equal(own.GetInt32(), reading.Value);
                granted++;
            }
            Assert.Equal(QuestFlagReadSource.ServerPackage, reading.Source);
        }
        // The capture has both kinds, and no quest flag: one it leaves out is not granted.
        Assert.True(granted > 0 && carriedOnly > 0);
        Assert.Equal(QuestFlagReadKind.NotGranted, layers.Flags.Current(126).Kind);
        Assert.Null(layers.Profile.Current!.QuestLog);
    }

    [Fact]
    public async Task FreshRead_WithThePackageInShadow_TakesTheGrantedRowOffTheFeed()
    {
        using Session session = new(active: false);
        using QuestFlagLayers layers = new(session);
        EnterMilestone2(session);
        SendAbilities(session, Ability(500, granted: 3));
        layers.Answer = _ => session.Feed.Rows([
            "granted: Ability500(500)       0002",
            "worn:    Ability500(500)       0007",
            "spells:  Ability500(500)       0009",
        ]);

        QuestFlagReading read = await layers.Flags.ReadFreshAsync(500);

        Assert.Equal(["abil 500"], layers.Sent);
        Assert.Equal(QuestFlagReadKind.Granted, read.Kind);
        Assert.Equal(2, read.Value);
        Assert.Equal(QuestFlagReadSource.TextRead, read.Source);
        Assert.Equal(2, layers.Read(500)!.Value);
        Assert.False(layers.Quest(500)!.Complete);

        // A reply with no granted row is no reading, and writes nothing.
        layers.Answer = _ => session.Feed.Rows(["worn:    Ability501(501)       0007"]);
        QuestFlagReading none = await layers.Flags.ReadFreshAsync(501);
        Assert.False(none.IsKnown);
        Assert.Null(layers.Read(501));
    }

    [Fact]
    public async Task FreshRead_WithThePackageActive_ReadsThePackageOnceTheAbilIsAnswered()
    {
        using Session session = new();
        using QuestFlagLayers layers = new(session);
        EnterMilestone2(session);
        SendAbilities(session, Ability(500, granted: 2));
        // The server works through what was sent before the `abil` first, and its
        // package for that comes ahead of the `abil`'s own answer.
        layers.Answer = _ =>
        {
            SendAbilities(session, Ability(500, granted: 3));
            session.Feed.Line("granted: Ability500(500)       0003");
        };

        QuestFlagReading read = await layers.Flags.ReadFreshAsync(500);

        Assert.Equal(3, read.Stage);
        Assert.Equal(QuestFlagReadSource.ServerPackage, read.Source);
        Assert.True(layers.Quest(500)!.Complete);

        // With `abil` unanswered the package still stands; a flag it leaves out reads 0.
        layers.Answer = null;
        QuestFlagReading absent = await layers.Flags.ReadFreshAsync(501);
        Assert.Equal(QuestFlagReadKind.NotGranted, absent.Kind);
        Assert.Equal(QuestFlagReadSource.ServerPackage, absent.Source);
    }

    [Fact]
    public async Task FreshRead_OffAnomaly_AsksNothing()
    {
        using Session session = new();
        using QuestFlagLayers layers = new(session);

        QuestFlagReading read = await layers.Flags.ReadFreshAsync(500);

        Assert.False(read.IsKnown);
        Assert.Empty(layers.Sent);
    }
}
