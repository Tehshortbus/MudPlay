using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace MudPlay.Services;

// A run that dies in native code (the graphics stack, a driver), on a stack overflow,
// out of memory, or killed from outside never reaches the crash handlers, so it leaves
// no Crash- file (Windows players lost several runs that way). Each run therefore
// keeps a marker under Logs/ while it is up, and takes it away on any orderly exit
// (Main returning, or ProcessExit) or once a crash report is written. The next start finds a marker
// whose run is gone and writes a report saying so, naming the run's log to send.
public static class SessionMarker
{
    private const string Prefix = "session-p";
    private const string Suffix = ".running";

    private static string? _path;

    // Leave this run's marker, and report the runs before it that ended without one
    // being taken away.
    public static void Start()
    {
        try
        {
            ReportUnclean(AppPaths.LogsDir, CrashReporter.ReportFolder(), IsRunning);
            _path = Write(AppPaths.LogsDir, Environment.ProcessId, ClientEnvironment.ProcessStart.UtcDateTime, AppInfo.Version);
            AppDomain.CurrentDomain.ProcessExit += (_, _) => End();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Without the marker only this safety net is lost; the run goes on.
        }
    }

    // This run ended in order, or its crash has a report of its own.
    public static void End()
    {
        if (Interlocked.Exchange(ref _path, null) is not { } path) return;
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Left behind, the next start reports this run as unclean: a false alarm,
            // never a lost crash.
        }
    }

    internal static string Write(string logsDir, int pid, DateTime started, string version)
    {
        string path = Path.Combine(logsDir, $"{Prefix}{pid}{Suffix}");
        File.WriteAllText(path, string.Join('\n',
            started.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture), version));
        return path;
    }

    // Named seam: the folders and the test of whether a run is still up are passed in,
    // so a test can leave a marker for a run that isn't. Returns the reports written.
    internal static IReadOnlyList<string> ReportUnclean(string logsDir, string reportFolder, Func<int, DateTime, bool> isRunning)
    {
        List<string> written = [];
        foreach (string marker in Directory.EnumerateFiles(logsDir, $"{Prefix}*{Suffix}"))
        {
            string name = Path.GetFileName(marker);
            if (!int.TryParse(name[Prefix.Length..^Suffix.Length], NumberStyles.None, CultureInfo.InvariantCulture, out int pid))
                continue;
            string[] lines = File.ReadAllLines(marker);
            DateTime started = lines.Length > 0 && DateTime.TryParse(lines[0], CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out DateTime s) ? s : File.GetLastWriteTimeUtc(marker);
            if (isRunning(pid, started)) continue;
            string version = lines.Length > 1 ? lines[1] : "(unknown)";
            string? log = ProgramLogOf(logsDir, pid, started);
            DateTime lastSign = log is not null ? File.GetLastWriteTime(log) : started.ToLocalTime();
            string report = Path.Combine(reportFolder, $"Crash-{lastSign:yyyyMMdd-HHmmss}-noreport.md");
            File.WriteAllText(report, Build(pid, started.ToLocalTime(), lastSign, version, log));
            File.Delete(marker);
            written.Add(report);
        }
        return written;
    }

    // The run's program log: its process id, written since it started.
    private static string? ProgramLogOf(string logsDir, int pid, DateTime started) =>
        Directory.EnumerateFiles(logsDir, $"*-p{pid}-program.log")
            .Where(f => File.GetLastWriteTimeUtc(f) >= started.ToUniversalTime().AddMinutes(-1))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();

    private static string Build(int pid, DateTime started, DateTime lastSign, string version, string? log)
    {
        StringBuilder sb = new();
        sb.Append("# MudPlay crash report: a run ended without one\n\n");
        sb.Append("_Found ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
          .Append(" by the next start_\n\n");
        sb.Append("A MudPlay run stopped without shutting down and without writing a crash report. That happens on a ")
          .Append("crash inside native code (graphics, a driver), a stack overflow, running out of memory, or when the ")
          .Append("program is ended from outside (Task Manager, a system shutdown, power loss).\n\n");
        sb.Append("## The run\n\n");
        Kv(sb, "Version", version);
        Kv(sb, "OS", RuntimeInformation.OSDescription);
        Kv(sb, "Process", pid.ToString(CultureInfo.InvariantCulture));
        Kv(sb, "Started", started.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        Kv(sb, "Last sign of life", lastSign.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            + (log is null ? " (no program log found; this is when it started)" : " (its program log's last write)"));
        Kv(sb, "Log folder", BugReportContext.HomeRelative(AppPaths.LogsDir));
        Kv(sb, "Log to send with this", log is null ? "(none found for this run)" : Path.GetFileName(log));
        sb.Append('\n');
        if (OperatingSystem.IsWindows())
            sb.Append("## On Windows\n\nOpen Event Viewer → Windows Logs → Application and look near the last sign of life ")
              .Append("for an **Application Error** or **.NET Runtime** entry naming MudPlay. Copy its text into the issue: ")
              .Append("it names the module that failed.\n");
        return sb.ToString();
    }

    // A run is still up when a process with its id started when it did; an id the
    // system has since given to another program is not it.
    internal static bool IsRunning(int pid, DateTime started)
    {
        try
        {
            using Process process = Process.GetProcessById(pid);
            return Math.Abs((process.StartTime.ToUniversalTime() - started.ToUniversalTime()).TotalSeconds) < 5;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
            // Up, but its start time can't be read (another user's process): leave it.
            return true;
        }
    }

    private static void Kv(StringBuilder sb, string key, string value) =>
        sb.Append("- **").Append(key).Append("**: ").Append(value).Append('\n');
}
