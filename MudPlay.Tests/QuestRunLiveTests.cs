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
// AppServices to stand up here. With no combat engine and no health manager in the rig,
// nothing fights on the character's behalf and nothing rests it: survival never holds
// the run, and a kill step always engages once. So a run proves the orchestration, the
// confirmation by a fresh flag read and personal kill credit; it does not prove the
// combat engine's chooser or survival's priority (the unit worlds do). Shop offers are priced by ShopBuyCost, the helper AppServices prices them with.
//
// Environment: MUDPLAY_QUESTRUN_HOST (loopback only) / _PORT; MUDPLAY_QUESTRUN_DATA (the
// imported set folder); MUDPLAY_QUESTRUN_RUNA_QUEST / _RUNB_QUEST as "flag/step", and
// _RUNA_COMPLETE / _RUNB_COMPLETE, the value a run is bounded at (the Quest editor's
// complete-value override); per character MUDPLAY_QUESTRUN_<RUNA|RUNATWO|RUNB|WATCHER>_
// ACCOUNT / _PASSWORD / _CHARACTER. With MUDPLAY_QUESTRUN_LOG_DIR set, each run writes
// <run>.log there: the run's readings and decisions, every command it sent, the walk,
// and the transcript since the login (account names and passwords masked).
public sealed partial class GmcpIntegrationTests
{
    // Run A walks a few hundred rooms there and back; Run B is one fight.
    private static readonly TimeSpan RunABound = TimeSpan.FromMinutes(25);
    private static readonly TimeSpan RunBBound = TimeSpan.FromMinutes(10);

    private static string QuestRunEnv(string name) =>
        Environment.GetEnvironmentVariable("MUDPLAY_QUESTRUN_" + name)
        ?? throw new InvalidOperationException($"MUDPLAY_QUESTRUN_{name} is not set");

    private static (int Flag, int Step) QuestRunQuest(string who)
    {
        string[] parts = QuestRunEnv(who + "_QUEST").Split('/');
        return (int.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture));
    }

    private static int QuestRunComplete(string who) =>
        int.Parse(QuestRunEnv(who + "_COMPLETE"), CultureInfo.InvariantCulture);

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

        // What the run did, for the run's log: each command it put on the wire (moves
        // counted, not listed), the runner's and the flag authority's log lines, the walk.
        public List<string> Journal { get; } = new();
        public int WalkSteps { get; private set; }
        public DateTimeOffset? WalkStarted { get; private set; }
        public TimeSpan Walking { get; private set; }

        // Numbered, so a line that shows twice can be told from one written twice.
        private int _noted;
        public int WireCommands { get; private set; }

        private void Note(string what) => Journal.Add($"#{++_noted} {DateTimeOffset.Now:HH:mm:ss.fff} {what}");

        private void Wire(string command)
        {
            WireCommands++;
            Note("sent: " + command);
            _ = S.Telnet.SendTextAsync(command + "\r\n");
        }

        // completeAt: the value the run is bounded at, as the Quest editor's override sets it.
        public QuestRunRig(Session s, string character, int? completeAt = null)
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
            ShopStockIndex shops = new(cache);
            shops.OnActiveSetChanged(cache.ActiveSet);
            Probe = new QuestFlagProbe(Wire, s.Log);
            Probe.AttachLineExtractor(s.Feed.Lines);
            Authority = new QuestFlagAuthority(Probe, () => s.Gmcp.InAnomalySession, _ => true, s.Log);
            s.Gmcp.BindQuestFlags(Authority);

            Runner = new QuestRunner(new QuestRunPorts
            {
                GameData = cache,
                QuestFor = (flag, step) => QuestCrawler.Crawl(cache, ClassId()).FirstOrDefault(q => q.Flag == flag && q.Step == step) is { } q
                    ? new QuestRunTarget(q, AbilityNames.FormatId(flag), completeAt ?? q.CompleteValue, ClassId())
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
                Distance = (a, b, terms) => QuestRunRoutes.Steps(Bfs, Walker, Filter, terms, a, b),
                StepsToEach = (from, rooms, terms) => QuestRunRoutes.StepsToEach(Bfs, Walker, Filter, terms, from, rooms),
                WalkTo = (key, teleports) => QuestRunWalkStart.Start(Walker, key, () => Walker.WalkTo(key, alsoAllowTeleports: teleports)),
                WalkDestination = () => Walker.Destination,
                StopWalk = reason => Walker.Stop(reason),
                MovementBusy = () => Walker.State != WalkState.Idle ? "a walk under way" : null,
                SurvivalBusy = () => null,
                Fighting = () => false,
                AutoCombatOn = () => true,
                MonsterHere = id => s.Classifier.Current?.Entities
                    .FirstOrDefault(e => e.Kind == EntityKind.Monster && e.MonsterNumber == id) is { RawName: { Length: > 0 } shown }
                    ? shown : null,
                Engage = name => Wire($"attack {name}"),
                Send = Wire,
                CarriedCount = Carried,
                InventoryLoaded = () => s.Inventory.IsLoaded,
                RefreshInventory = () => Wire("i"),
                SpendableCopper = () => s.Inventory.Snapshot.Currency.TotalCopperValue,
                // Which shops sell it joined on the rooms they stand in, as AppServices.ShopRoomsSellingItem does.
                ShopOffers = id =>
                {
                    IReadOnlyCollection<int> selling = shops.ShopsSelling(id);
                    string? item = cache.FindNameByNumber("Items", id);
                    if (selling.Count == 0 || item is null) return Array.Empty<QuestItemSource>();
                    return s.Graph.Rooms.Where(r => r.Shop != 0 && selling.Contains(r.Shop))
                        .Select(r => new QuestItemSource(QuestItemSourceKind.Buy, id, r.Key, $"buy {item}", r.Name,
                            ShopBuyCost.Of(cache, r.Shop, id, s.Stats.Charm)))
                        .ToList();
                },
                ItemName = id => cache.FindNameByNumber("Items", id),
                ArmTimer = (delay, action) => _ = Task.Delay(delay)
                    .ContinueWith(_ => Context.Post(_ => action(), null), TaskScheduler.Default),
                Now = () => DateTimeOffset.Now,
                Log = s.Log,
            });
            Walker.Event += Runner.OnWalkEvent;
            Walker.Event += OnWalk;
            s.Inventory.Changed += Runner.OnInventoryChanged;
            s.Inventory.FullInventoryParsed += Runner.OnFullInventoryParsed;
            s.Log.EntryAdded += OnLog;

            int? ClassId() => cache.FindRowByName("Classes", s.Stats.Class) is { } row
                && row.TryGetProperty("Number", out GameValue n) && n.ValueKind == JsonValueKind.Number && n.TryGetInt32(out int c)
                ? c : null;
        }

        private void OnWalk(WalkEvent e)
        {
            switch (e.Kind)
            {
                case WalkEventKind.Started:
                    WalkStarted = DateTimeOffset.Now;
                    Note($"walk started to {e.Destination}");
                    break;
                case WalkEventKind.StepCompleted:
                    WalkSteps++;
                    break;
                case WalkEventKind.Finished or WalkEventKind.Failed or WalkEventKind.Stopped:
                    if (WalkStarted is { } at) Walking += DateTimeOffset.Now - at;
                    WalkStarted = null;
                    Note($"walk {e.Kind} ({e.Detail}) at {S.Tracker.State.CurrentRoom?.Key}");
                    break;
            }
        }

        private void OnLog(LogEntry e)
        {
            if (e.Source is QuestRunner.LogCategory or "QuestFlags")
                Note($"[{e.Source}] {e.Message}");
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
            S.Log.EntryAdded -= OnLog;
            Walker.Event -= OnWalk;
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
        Assert.True(host is "127.0.0.1" or "localhost",
            "Quest-run live tests only run against a scratch realm on this machine, never a public realm.");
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
    private static async Task<QuestRunStatus> RunQuest(QuestRunRig rig, (int Flag, int Step) quest, TimeSpan bound)
    {
        rig.OnRunner(() => _ = rig.Runner.StartAsync(quest.Flag, quest.Step));
        DateTime deadline = DateTime.UtcNow + bound;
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
            $"run still {status.State} after {bound.TotalMinutes} min: {describe}\n--- transcript tail ---\n{tail}");
        return status;
    }

    // The run's log, when MUDPLAY_QUESTRUN_LOG_DIR is set. Account names and passwords
    // never reach it.
    private static void WriteRunLog(string run, QuestRunRig rig, string transcript, DateTimeOffset started)
    {
        if (Environment.GetEnvironmentVariable("MUDPLAY_QUESTRUN_LOG_DIR") is not { Length: > 0 } dir) return;
        Directory.CreateDirectory(dir);
        System.Text.StringBuilder log = new();
        log.AppendLine($"# {run} — {started:yyyy-MM-dd HH:mm:ss} to {DateTimeOffset.Now:HH:mm:ss}");
        log.AppendLine($"status: {rig.Read(() => rig.Runner.Status)}");
        log.AppendLine($"describe: {rig.Read(() => rig.Runner.Describe())}");
        log.AppendLine($"walk: {rig.WalkSteps} room(s) stepped, {rig.Walking.TotalSeconds:0} s walking");
        log.AppendLine($"commands the run and its reads put on the wire (moves not counted): {rig.Read(() => rig.WireCommands)}");
        log.AppendLine("note: the rig's MovementFilter has no hazard index, so the hazard filter was not in force: "
            + "hazard rooms (the desert's thirst) were walked without the counter the client would require.");
        log.AppendLine();
        log.AppendLine("## journal");
        foreach (string line in rig.Read(() => rig.Journal.ToArray())) log.AppendLine(line);
        log.AppendLine();
        log.AppendLine("## transcript since login");
        log.AppendLine(transcript);
        string text = log.ToString();
        foreach (string who in new[] { "RUNA", "RUNATWO", "RUNB", "WATCHER" })
            foreach (string secret in new[] { "_ACCOUNT", "_PASSWORD" })
                if (Environment.GetEnvironmentVariable("MUDPLAY_QUESTRUN_" + who + secret) is { Length: > 0 } value)
                    text = text.Replace(value, "***", StringComparison.OrdinalIgnoreCase);
        File.WriteAllText(Path.Combine(dir, run + ".log"), text);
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
        DateTimeOffset started = DateTimeOffset.Now;
        QuestRunRig? logged = null;
        try
        {
            await QuestRunLogin(session, "RUNA");
            using QuestRunRig rig = logged = new(session, QuestRunEnv("RUNA_CHARACTER"), QuestRunComplete("RUNA"));
            QuestRunStatus status = await RunQuest(rig, QuestRunQuest("RUNA"), RunABound);
            Assert.True(status.State == QuestRunState.Completed, rig.Read(() => rig.Runner.Describe()));
            Assert.Equal("server ability package", status.ProgressSource);
        }
        finally
        {
            if (logged is not null) WriteRunLog("run-a-active", logged, session.Transcript, started);
            await QuestRunQuit(session);
        }
    }

    [QuestRunLiveFact]
    public async Task QuestRunLive_RunA_CompletesInShadowOnTextReads()
    {
        using Session session = new(active: false, gameDataSetFolder: QuestRunEnv("DATA"));
        DateTimeOffset started = DateTimeOffset.Now;
        QuestRunRig? logged = null;
        try
        {
            await QuestRunLogin(session, "RUNATWO");
            using QuestRunRig rig = logged = new(session, QuestRunEnv("RUNATWO_CHARACTER"), QuestRunComplete("RUNA"));
            QuestRunStatus status = await RunQuest(rig, QuestRunQuest("RUNA"), RunABound);
            Assert.True(status.State == QuestRunState.Completed, rig.Read(() => rig.Runner.Describe()));
            Assert.Equal("abil text read", status.ProgressSource);
        }
        finally
        {
            if (logged is not null) WriteRunLog("run-a-shadow", logged, session.Transcript, started);
            await QuestRunQuit(session);
        }
    }

    // RunB at the kill step's value, RunBWatcher (not eligible) in the boss room: the kill
    // must move RunB's flag by its own read and leave the watcher's where it was.
    [QuestRunLiveFact]
    public async Task QuestRunLive_RunB_KillCreditIsPersonal()
    {
        (int flag, int step) = QuestRunQuest("RUNB");
        using Session runner = new(active: true, gameDataSetFolder: QuestRunEnv("DATA"));
        using Session watcher = new(active: true, gameDataSetFolder: QuestRunEnv("DATA"));
        DateTimeOffset started = DateTimeOffset.Now;
        QuestRunRig? logged = null;
        try
        {
            await QuestRunLogin(watcher, "WATCHER");
            using QuestRunRig watching = new(watcher, QuestRunEnv("WATCHER_CHARACTER"));
            int watcherBefore = (await ReadOnRig(watching, flag)).Stage;

            await QuestRunLogin(runner, "RUNB");
            using QuestRunRig rig = logged = new(runner, QuestRunEnv("RUNB_CHARACTER"), QuestRunComplete("RUNB"));
            QuestRunStatus status = await RunQuest(rig, (flag, step), RunBBound);

            Assert.True(status.State == QuestRunState.Completed, rig.Read(() => rig.Runner.Describe()));
            Assert.Equal(watcherBefore, (await ReadOnRig(watching, flag)).Stage);
        }
        finally
        {
            if (logged is not null) WriteRunLog("run-b-kill", logged, runner.Transcript, started);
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
