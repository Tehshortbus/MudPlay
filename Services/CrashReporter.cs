using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;

namespace MudPlay.Services;

// Last-ditch crash capture. A fatal error during play (the combat-time crash
// that prompted this) otherwise vanishes without a trace: the process dies
// before anything reaches the program log, leaving the user no way to
// reconstruct what they were doing. Install() wires the CLR failure channels;
// on any of them we write a self-contained "Crash-<timestamp>.md" to the
// Desktop carrying the exception plus — when the UI is up — the same live-state
// snapshot a manual bug report captures, so a crash is always recoverable after
// the fact.
//
// Everything here is defensive to the extreme: a crash handler that throws
// takes the process down a second way and loses the report, so every step is
// wrapped and the file writer never propagates.
public static class CrashReporter
{
    private static int _installed;

    // Cap total reports so a cascading fault (e.g. an exception thrown from
    // inside the handler's own I/O, re-entering the same channel) can't carpet
    // the Desktop with files.
    private static int _written;
    private const int MaxReports = 5;

    private static Func<string?>? _stateProvider;

    // MainWindowViewModel registers a callback that renders the live client
    // state (scrollback, program log, player / party / engine state) as Markdown.
    // Optional: if it's unset or throws, the crash report still carries the
    // exception, just without the state dump.
    public static void RegisterStateProvider(Func<string?> provider) => _stateProvider = provider;

    // The whole crash document passes through this before it is written: the
    // account-detail scrub a bug report gets, since a crash report is posted the
    // same way. If it throws, the document is not written at all rather than
    // written unmasked.
    private static Func<string, string>? _textFilter;
    public static void RegisterTextFilter(Func<string, string> filter) => _textFilter = filter;

    // The program log file the report names (AppServices registers it); null
    // takes it away again.
    private static ProgramLogFile? _programLog;
    public static void RegisterProgramLog(ProgramLogFile? log) => _programLog = log;

    // Wire the two out-of-band failure channels. UI-thread crashes escape the
    // Avalonia run loop instead and are caught by Guard.
    public static void Install()
    {
        if (Interlocked.Exchange(ref _installed, 1) == 1) return;

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Report(e.ExceptionObject as Exception, "AppDomain.UnhandledException");

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            // A background DBus service-missing fault (Avalonia's clipboard /
            // freedesktop-portal integration on a desktop that doesn't run that
            // service) fire-and-forgets a Task that faults with
            // "ServiceUnknown: The name is not activatable" — it surfaces here as
            // unobserved. It's benign and out of our control, so mark it observed
            // and move on; dropping a "crash" report on the Desktop for it would
            // only alarm the user over a non-fatal background hiccup.
            if (!IsBenignBackgroundDBusFault(e.Exception))
                Report(e.Exception, "TaskScheduler.UnobservedTaskException");
            e.SetObserved();
        };
    }

    // Recognise the DBus service-missing fault that Avalonia raises in the
    // background on Linux desktops lacking the target service. Matched by type
    // name + message so we don't take a compile-time dependency on Tmds.DBus,
    // walking both the AggregateException fan-out and the InnerException chain.
    private static bool IsBenignBackgroundDBusFault(Exception? ex)
    {
        if (ex is null) return false;
        if (ex is AggregateException agg)
            return agg.Flatten().InnerExceptions.Any(IsBenignBackgroundDBusFault);
        for (Exception? e = ex; e is not null; e = e.InnerException)
        {
            if ((e.GetType().FullName ?? "").Contains("DBusException", StringComparison.Ordinal))
                return true;
            string msg = e.Message ?? "";
            if (msg.Contains("org.freedesktop.DBus.Error.ServiceUnknown", StringComparison.Ordinal)
             || msg.Contains("not activatable", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    // Run the app under the crash net. An exception escaping the Avalonia run
    // loop (the common UI-thread crash path) is captured, then rethrown with its
    // original stack intact so the process still exits non-zero and nothing is
    // silently swallowed.
    public static void Guard(Action run)
    {
        ArgumentNullException.ThrowIfNull(run);
        try
        {
            run();
        }
        catch (Exception ex)
        {
            Report(ex, "UI run loop");
            ExceptionDispatchInfo.Capture(ex).Throw();
        }
    }

    public static void Report(Exception? ex, string source)
    {
        if (Interlocked.Increment(ref _written) > MaxReports) return;
        string path = Path.Combine(ReportFolder(), $"Crash-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.md");
        try
        {
            string text;
            // A report that can't be built in full still goes out with the fault itself.
            try { text = Build(ex, source); }
            catch (Exception buildFault) { text = Minimal(ex, source, buildFault); }
            File.WriteAllText(path, text);
            SessionMarker.End();
        }
        catch
        {
            // The crash handler must never throw. If we can't even write the
            // report there is nothing further we can safely do — the process is
            // already going down. The run's marker stays, so the next start reports it.
        }
    }

    private static string Minimal(Exception? ex, string source, Exception buildFault) =>
        $"# MudPlay crash report\n\n- **Version**: {Safe(() => AppInfo.Version)}\n- **Source**: {source}\n"
        + $"- **Log folder**: {Safe(() => AppPaths.LogsDir)}\n\n## Exception\n\n```\n{ex}\n```\n\n"
        + $"_The full report couldn't be built: {buildFault.GetType().Name}: {buildFault.Message}_\n";

    // The program log is written by a background task: the report names the file
    // to send (LogToSend), so the lines leading up to the crash go in first, for
    // as long as bound allows.
    private static void LetProgramLogLand(TimeSpan bound)
    {
        try { _programLog?.WaitWritten(bound); }
        catch
        {
            // The crash handler must never throw: the report goes without the
            // last lines rather than not at all.
        }
    }

    // Where a crash or hang report lands: the Desktop, or, for a headless or
    // service account that reports none, the program's own folder, so the report
    // still lands somewhere. The executable's folder, not AppContext.BaseDirectory: a
    // Windows build runs unpacked in the temp folder (BundleExtraction).
    internal static string ReportFolder()
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        return string.IsNullOrEmpty(desktop)
            ? Update.UpdatePlatform.InstallDirectory() ?? AppContext.BaseDirectory
            : desktop;
    }

    // The log file a report's reader should ask for alongside it.
    internal static string LogToSend()
    {
        AppServices? svc = AppServices.CurrentOrNull;
        if (svc is null) return "(the client had not finished starting)";
        // With Auto-collect on, the last-minutes files stopped when it went
        // on: the full program log is the record, not they.
        if (svc.LogDiagnostics.AutoCollectLogs)
            return "the full program log: " + (svc.ProgramLog.CurrentPath is { } full ? Path.GetFileName(full) : "(not open)");
        return svc.RecentLog.CurrentFiles is { Count: > 0 } files
            ? "the last-minutes log: " + string.Join(" and ", files.Select(Path.GetFileName))
            : "(nothing was logged)";
    }

    // programLogBound: how long the program log is given to land, by default
    // ProgramLogFile.CrashDrainBound.
    internal static string Build(Exception? ex, string source, TimeSpan? programLogBound = null)
    {
        LetProgramLogLand(programLogBound ?? ProgramLogFile.CrashDrainBound);
        StringBuilder sb = new(capacity: 16 * 1024);
        sb.Append("# MudPlay crash report\n\n");
        sb.Append("_Captured ").Append(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz")).Append("_\n\n");

        sb.Append("## Fault\n\n");
        Kv(sb, "Version", Safe(() => AppInfo.Version));
        Kv(sb, "Source", source);
        Kv(sb, "OS", Safe(() => RuntimeInformation.OSDescription));
        Kv(sb, "Runtime", Safe(() => RuntimeInformation.FrameworkDescription));
        Kv(sb, "Build", Safe(() => ClientEnvironment.Build));
        Kv(sb, "Client started", Safe(() => $"{ClientEnvironment.ProcessStart:yyyy-MM-dd HH:mm:ss}, process {ClientEnvironment.ProcessId}"));
        // The log files outlive the process: say where they are, in case this
        // document's own state dump below could not be made.
        Kv(sb, "Log folder", Safe(() => BugReportContext.HomeRelative(AppPaths.LogsDir)));
        Kv(sb, "Log to send with this", Safe(LogToSend));
        sb.Append('\n');

        sb.Append("## Exception\n\n");
        if (ex is null)
            sb.Append("_(no exception object — the CLR reported a fault with no detail)_\n\n");
        else
            AppendException(sb, ex);

        string? state = SafeState();
        if (!string.IsNullOrWhiteSpace(state))
            sb.Append(state);
        else
            sb.Append("## State\n\n_(client state unavailable — the crash happened before the UI was ready, or state capture itself failed)_\n");

        return _textFilter is { } filter ? filter(sb.ToString()) : sb.ToString();
    }

    // Walk the inner-exception chain so a wrapped fault (AggregateException, a
    // rethrow, etc.) shows every layer, not just the outermost message.
    private static void AppendException(StringBuilder sb, Exception ex, int depth = 0)
    {
        for (Exception? e = ex; e is not null; e = e.InnerException)
        {
            sb.Append("**").Append(e.GetType().FullName).Append("**: ")
              .Append(e.Message)
              // The runtime's own wording of a missing assembly can itself be missing.
              .Append(e is FileNotFoundException { FileName: { Length: > 0 } missing } ? $" (file: {missing})" : string.Empty)
              .Append("\n\n```\n")
              .Append(e.StackTrace ?? "(no stack trace)").Append("\n```\n\n");
            // An AggregateException's InnerException is only the first of its
            // faults: a task that failed twice over shows every one.
            if (e is AggregateException { InnerExceptions.Count: > 1 } aggregate && depth < MaxAggregateDepth)
            {
                for (int i = 0; i < aggregate.InnerExceptions.Count; i++)
                {
                    sb.Append("Fault ").Append(i + 1).Append(" of ").Append(aggregate.InnerExceptions.Count).Append(":\n\n");
                    AppendException(sb, aggregate.InnerExceptions[i], depth + 1);
                }
                return;
            }
            if (e.InnerException is not null) sb.Append("Caused by:\n\n");
        }
    }

    // Aggregates nested inside aggregates are followed this far and no further.
    private const int MaxAggregateDepth = 4;

    private static string? SafeState()
    {
        try { return _stateProvider?.Invoke(); }
        catch { return null; }
    }

    private static string Safe(Func<string> read)
    {
        try { return read(); }
        catch { return "(unknown)"; }
    }

    private static void Kv(StringBuilder sb, string key, string value) =>
        sb.Append("- **").Append(key).Append("**: ").Append(value).Append('\n');
}
