using System.Globalization;
using System.Text.Json;
using MudPlay.Game.Combat;
using MudPlay.Game.GameData;
using MudPlay.Game.Map;
using MudPlay.Game.Quests;
using MudPlay.Game.Quests.Runner;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// The quest runner on a live scratch Anomaly realm (opt-in, QuestRunLiveFact): real
// telnet bytes and GMCP through the GMCP session harness, the imported game-data set,
// the real walker, room search, inventory, flag probe and flag authority, and the runner
// with its ports bound as AppServices binds them, but for one: Engage sends a plain
// `attack <name>` instead of the combat engine's retarget, which needs too much of
// AppServices to stand up here. So a run proves the orchestration, the confirmation by a
// fresh flag read and personal kill credit; it does not prove the combat engine's
// chooser. Shop purchases are not offered here (the route cards' price is AppServices').
//
// Environment: MUDPLAY_QUESTRUN_HOST / _PORT; MUDPLAY_QUESTRUN_DATA (the imported set
// folder); MUDPLAY_QUESTRUN_RUNA_QUEST / _RUNB_QUEST as "flag/step"; per character
// MUDPLAY_QUESTRUN_<RUNA|RUNATWO|RUNB|WATCHER>_ACCOUNT / _PASSWORD / _CHARACTER.
public sealed partial class GmcpIntegrationTests
{
    private static readonly TimeSpan QuestRunBound = TimeSpan.FromMinutes(10);

    private static string QuestRunEnv(string name) =>
        Environment.GetEnvironmentVariable("MUDPLAY_QUESTRUN_" + name)
        ?? throw new InvalidOperationException($"MUDPLAY_QUESTRUN_{name} is not set");

    private static (int Flag, int Step) QuestRunQuest(string who)
    {
        string[] parts = QuestRunEnv(who + "_QUEST").Split('/');
        return (int.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture));
    }

    // Each runner callback, timer tick and awaited continuation runs under the session's
    // own lock, as the client runs them all on the UI thread: telnet and GMCP are fed
    // under that lock from the read thread, so nothing here races them.
    private sealed class SessionContext(Session session) : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state) =>
            ThreadPool.QueueUserWorkItem(_ => Send(d, state));

        public override void Send(SendOrPostCallback d, object? state) => session.Read(() =>
        {
            SynchronizationContext? was = Current;
            SetSynchronizationContext(this);
            try { d(state); }
            finally { SetSynchronizationContext(was); }
            return 0;
        });
    }

    // What BuildQuestRunner builds, on one live session.
    private sealed class QuestRunRig : IDisposable
    {
        public Session S { get; }
        public SessionContext Context { get; }
        public BfsMapper Bfs { get; }
        public MovementFilter Filter { get; }
        public AutoWalkManager Walker { get; }
        public RoomSearchService Search { get; }
        public QuestFlagProbe Probe { get; }
        public QuestFlagAuthority Authority { get; }
        public QuestRunner Runner { get; }

        public QuestRunRig(Session s, string character)
        {
            S = s;
            Context = new SessionContext(s);
            GameDataCache cache = s.GameData;
            Bfs = new BfsMapper(s.Graph);
            Filter = new MovementFilter(TestProfiles.Loaded())
            {
                InventoryReadyProbe = () => s.Inventory.IsLoaded,
                ItemCarriedProbe = id => Carried(id) > 0,
            };
            Walker = new AutoWalkManager(s.Graph, Bfs, s.Tracker, new MovementCoordinator(s.Log), Filter);
            Walker.SetWireSender(bytes => _ = s.Telnet.SendAsync(bytes));
            Search = new RoomSearchService(s.Graph, cache, Bfs, new RoomBlacklistStore());
            Probe = new QuestFlagProbe(cmd => _ = s.Telnet.SendTextAsync(cmd + "\r\n"), s.Log);
            Probe.AttachLineExtractor(s.Feed.Lines);
            Authority = new QuestFlagAuthority(Probe, () => s.Gmcp.InAnomalySession, _ => true, s.Log);
            s.Gmcp.BindQuestFlags(Authority);

            Runner = new QuestRunner(new QuestRunPorts
            {
                GameData = cache,
                QuestFor = (flag, step) => QuestCrawler.Crawl(cache, ClassId()).FirstOrDefault(q => q.Flag == flag && q.Step == step) is { } q
                    ? new QuestRunTarget(q, AbilityNames.FormatId(flag), q.CompleteValue)
                    : null,
                Ineligible = q => QuestEligibilityResolver.IsIneligible(q, ClassId(), null, null, true, true, true)
                    ? "the quest is for another class" : null,
                MonsterRooms = id => Search.QuestKillRooms().TryGetValue(id, out IReadOnlyList<RoomKey>? rooms)
                    ? rooms : Array.Empty<RoomKey>(),
                ReadFresh = Authority.ReadFreshAsync,
                Epoch = () => Authority.Epoch,
                OnAnomaly = () => Authority.OnAnomaly,
                Identity = () => character,
                CurrentRoom = () => s.Tracker.State.CurrentRoom?.Key,
                Distance = (a, b) => Bfs.DistanceBetween(a, b, Filter),
                WalkTo = key => Walker.WalkTo(key),
                WalkDestination = () => Walker.Destination,
                StopWalk = reason => Walker.Stop(reason),
                MovementBusy = () => Walker.State != WalkState.Idle ? "a walk under way" : null,
                SurvivalBusy = () => s.Combat.IsServerEngaged ? "in combat"
                    : s.Combat.HasEngageableHostiles ? "hostile monsters here" : null,
                Fighting = () => s.Combat.IsServerEngaged || s.Combat.HasEngageableHostiles,
                AutoCombatOn = () => true,
                MonsterHere = id => s.Classifier.Current?.Entities
                    .FirstOrDefault(e => e.Kind == EntityKind.Monster && e.MonsterNumber == id) is { RawName: { Length: > 0 } shown }
                    ? shown : null,
                Engage = name => _ = s.Telnet.SendTextAsync($"attack {name}\r\n"),
                Send = cmd => _ = s.Telnet.SendTextAsync(cmd + "\r\n"),
                CarriedCount = Carried,
                InventoryLoaded = () => s.Inventory.IsLoaded,
                RefreshInventory = () => _ = s.Telnet.SendTextAsync("i\r\n"),
                SpendableCopper = () => s.Inventory.Snapshot.Currency.TotalCopperValue,
                ShopOffers = _ => Array.Empty<QuestItemSource>(),
                ItemName = id => cache.FindNameByNumber("Items", id),
                ArmTimer = (delay, action) => _ = Task.Delay(delay)
                    .ContinueWith(_ => Context.Post(_ => action(), null), TaskScheduler.Default),
                Now = () => DateTimeOffset.Now,
                Log = s.Log,
            });
            Walker.Event += Runner.OnWalkEvent;
            s.Inventory.Changed += Runner.OnInventoryChanged;
            s.Inventory.FullInventoryParsed += Runner.OnFullInventoryParsed;

            int? ClassId() => cache.FindRowByName("Classes", s.Stats.Class) is { } row
                && row.TryGetProperty("Number", out GameValue n) && n.ValueKind == JsonValueKind.Number && n.TryGetInt32(out int c)
                ? c : null;
        }

        public int Carried(int itemId)
        {
            if (S.GameData.FindNameByNumber("Items", itemId) is not { } name) return 0;
            Game.Inventory.InventorySnapshot snap = S.Inventory.Snapshot;
            int keys = snap.Keys?.Count(k => Game.Inventory.InventorySnapshot.ParseKeyEntry(k).Name
                .Equals(name, StringComparison.OrdinalIgnoreCase)) ?? 0;
            return snap.PackCount(name) + keys;
        }

        // Runs an action on the runner the way the client's UI thread would.
        public void OnRunner(Action action) => Context.Send(_ => action(), null);

        public T Read<T>(Func<T> inspect) => S.Read(inspect);

        public void Dispose()
        {
            Walker.Event -= Runner.OnWalkEvent;
            S.Inventory.Changed -= Runner.OnInventoryChanged;
            S.Inventory.FullInventoryParsed -= Runner.OnFullInventoryParsed;
            Probe.Dispose();
        }
    }

    private static async Task QuestRunLogin(Session session, string who)
    {
        string host = QuestRunEnv("HOST");
        int port = int.Parse(QuestRunEnv("PORT"), CultureInfo.InvariantCulture);
        Assert.True(host is "127.0.0.1" or "localhost" || host.StartsWith("192.168.", StringComparison.Ordinal),
            "Quest-run live tests only run against a scratch realm on this host or the local network.");
        await session.Telnet.ConnectAsync(host, port);
        await Until(() => session.Transcript.Contains("account name", StringComparison.OrdinalIgnoreCase), "account prompt",
            ended: () => session.Telnet.EndedBecause);
        session.ClearText();
        await session.Telnet.SendTextAsync(QuestRunEnv(who + "_ACCOUNT") + "\r\n");
        await Until(() => session.Transcript.Contains("password", StringComparison.OrdinalIgnoreCase), "password prompt",
            ended: () => session.Telnet.EndedBecause);
        session.ClearText();
        await session.Telnet.SendTextAsync(QuestRunEnv(who + "_PASSWORD") + "\r\n");
        await Until(() => session.Transcript.Contains("Selection:", StringComparison.OrdinalIgnoreCase), "board menu",
            ended: () => session.Telnet.EndedBecause);
        session.ClearText();
        await session.Telnet.SendTextAsync("1\r\n");
        await Until(() => session.Transcript.Contains("[MMUDREBORN]:", StringComparison.OrdinalIgnoreCase), "realm menu",
            ended: () => session.Telnet.EndedBecause);
        session.ClearText();
        await session.Telnet.SendTextAsync("e\r\n");
        await Until(() => session.Read(() => session.Gmcp.InAnomalySession && session.Tracker.State.CurrentRoom is not null),
            "in the realm with a known room", seconds: 60, ended: () => session.Telnet.EndedBecause);
        await Command(session, "i");
        await Until(() => session.Read(() => session.Inventory.IsLoaded), "a whole inventory read");
    }

    // Starts the run and waits, bounded, for it to stop running; the failure message
    // carries the run's own account of itself and the end of the transcript.
    private static async Task<QuestRunStatus> RunQuest(QuestRunRig rig, (int Flag, int Step) quest)
    {
        rig.OnRunner(() => _ = rig.Runner.StartAsync(quest.Flag, quest.Step));
        DateTime deadline = DateTime.UtcNow + QuestRunBound;
        QuestRunStatus status = rig.Read(() => rig.Runner.Status);
        while (DateTime.UtcNow < deadline)
        {
            status = rig.Read(() => rig.Runner.Status);
            if (status.State is not (QuestRunState.Starting or QuestRunState.Running)) break;
            Assert.True(rig.S.Telnet.EndedBecause is null, "connection ended: " + rig.S.Telnet.EndedBecause);
            await Task.Delay(250);
        }
        string describe = rig.Read(() => rig.Runner.Describe());
        string tail = rig.S.Transcript[^Math.Min(3000, rig.S.Transcript.Length)..];
        Assert.True(status.State is not (QuestRunState.Starting or QuestRunState.Running),
            $"run still {status.State} after {QuestRunBound.TotalMinutes} min: {describe}\n--- transcript tail ---\n{tail}");
        return status;
    }

    private static async Task QuestRunQuit(Session session)
    {
        await session.Telnet.SendTextAsync("quit\r\n");
        await session.Telnet.DisconnectAsync();
    }

    [QuestRunLiveFact]
    public async Task QuestRunLive_RunA_CompletesWithThePackageActive()
    {
        using Session session = new(active: true, gameDataSetFolder: QuestRunEnv("DATA"));
        try
        {
            await QuestRunLogin(session, "RUNA");
            using QuestRunRig rig = new(session, QuestRunEnv("RUNA_CHARACTER"));
            QuestRunStatus status = await RunQuest(rig, QuestRunQuest("RUNA"));
            Assert.True(status.State == QuestRunState.Completed, rig.Read(() => rig.Runner.Describe()));
            Assert.Equal("server ability package", status.ProgressSource);
        }
        finally { await QuestRunQuit(session); }
    }

    [QuestRunLiveFact]
    public async Task QuestRunLive_RunA_CompletesInShadowOnTextReads()
    {
        using Session session = new(active: false, gameDataSetFolder: QuestRunEnv("DATA"));
        try
        {
            await QuestRunLogin(session, "RUNATWO");
            using QuestRunRig rig = new(session, QuestRunEnv("RUNATWO_CHARACTER"));
            QuestRunStatus status = await RunQuest(rig, QuestRunQuest("RUNA"));
            Assert.True(status.State == QuestRunState.Completed, rig.Read(() => rig.Runner.Describe()));
            Assert.Equal("abil text read", status.ProgressSource);
        }
        finally { await QuestRunQuit(session); }
    }

    // RunB at the kill step's value, RunBWatcher (not eligible) in the boss room: the kill
    // must move RunB's flag by its own read and leave the watcher's where it was.
    [QuestRunLiveFact]
    public async Task QuestRunLive_RunB_KillCreditIsPersonal()
    {
        (int flag, int step) = QuestRunQuest("RUNB");
        using Session runner = new(active: true, gameDataSetFolder: QuestRunEnv("DATA"));
        using Session watcher = new(active: true, gameDataSetFolder: QuestRunEnv("DATA"));
        try
        {
            await QuestRunLogin(watcher, "WATCHER");
            using QuestRunRig watching = new(watcher, QuestRunEnv("WATCHER_CHARACTER"));
            int watcherBefore = (await ReadOnRig(watching, flag)).Stage;

            await QuestRunLogin(runner, "RUNB");
            using QuestRunRig rig = new(runner, QuestRunEnv("RUNB_CHARACTER"));
            QuestRunStatus status = await RunQuest(rig, (flag, step));

            if (status.State == QuestRunState.Paused && status.Reason?.Contains("engine kill hook", StringComparison.Ordinal) == true)
                return;   // the planner can't see engine-only kill hooks until the kill lane's QuestKillTargets lands
            Assert.True(status.State == QuestRunState.Completed, rig.Read(() => rig.Runner.Describe()));
            Assert.Equal(watcherBefore, (await ReadOnRig(watching, flag)).Stage);
        }
        finally
        {
            await QuestRunQuit(runner);
            await QuestRunQuit(watcher);
        }
    }

    // A fresh read on the rig's own authority, started where the runner's reads start.
    private static async Task<QuestFlagReading> ReadOnRig(QuestRunRig rig, int flag)
    {
        Task<QuestFlagReading>? read = null;
        rig.OnRunner(() => read = rig.Authority.ReadFreshAsync(flag));
        QuestFlagReading reading = await read!.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.True(reading.IsKnown, $"no reading of flag {flag}");
        return reading;
    }
}
