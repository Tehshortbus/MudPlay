using System;
using System.IO;
using System.Linq;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// A run that dies where no crash handler runs (native code, a stack overflow, killed
// from outside) leaves its marker behind, and the next start writes a report for it
// naming the run's program log; a run still up is left alone. Windows players lost
// crashes with no report at all (user, 2026-12-04).
public sealed class SessionMarkerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mudplay-session-" + Path.GetRandomFileName());
    private readonly string _logs;
    private readonly string _reports;

    public SessionMarkerTests()
    {
        _logs = Directory.CreateDirectory(Path.Combine(_root, "Logs")).FullName;
        _reports = Directory.CreateDirectory(Path.Combine(_root, "Desktop")).FullName;
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { /* best-effort cleanup of a scratch folder */ }
    }

    [Fact]
    public void ARunThatEndedWithoutTakingItsMarker_IsReported_WithItsLog()
    {
        DateTime started = DateTime.UtcNow.AddMinutes(-30);
        string marker = SessionMarker.Write(_logs, 424242, started, "3.219.9");
        string log = Path.Combine(_logs, "2026-12-04_08-00-00-p424242-program.log");
        File.WriteAllText(log, "last lines");

        string report = Assert.Single(SessionMarker.ReportUnclean(_logs, _reports, (_, _) => false));

        Assert.False(File.Exists(marker));
        Assert.StartsWith("Crash-", Path.GetFileName(report));
        Assert.EndsWith("-noreport.md", report);
        string text = File.ReadAllText(report);
        Assert.Contains("ended without one", text);
        Assert.Contains("- **Version**: 3.219.9", text);
        Assert.Contains("- **Process**: 424242", text);
        Assert.Contains("- **Log to send with this**: 2026-12-04_08-00-00-p424242-program.log", text);
        Assert.DoesNotContain("last lines", text);
    }

    [Fact]
    public void ARunStillUp_IsLeftAlone()
    {
        string marker = SessionMarker.Write(_logs, 424243, DateTime.UtcNow, "3.219.9");

        Assert.Empty(SessionMarker.ReportUnclean(_logs, _reports, (pid, _) => pid == 424243));

        Assert.True(File.Exists(marker));
        Assert.Empty(Directory.EnumerateFiles(_reports));
    }

    // Another run's log, or this process id's from an earlier run, isn't this run's.
    [Fact]
    public void OnlyTheRunsOwnLog_IsNamed()
    {
        DateTime started = DateTime.UtcNow;
        SessionMarker.Write(_logs, 424244, started, "3.219.9");
        string old = Path.Combine(_logs, "2026-11-01_08-00-00-p424244-program.log");
        File.WriteAllText(old, "");
        File.SetLastWriteTimeUtc(old, started.AddDays(-30));

        string report = Assert.Single(SessionMarker.ReportUnclean(_logs, _reports, (_, _) => false));

        Assert.Contains("(none found for this run)", File.ReadAllText(report));
    }
}
