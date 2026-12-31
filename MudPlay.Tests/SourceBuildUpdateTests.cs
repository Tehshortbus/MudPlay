using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using MudPlay.Services.Update;
using Xunit;

namespace MudPlay.Tests;

// Updating a MudPlay built from source (user, 2026-12-23): which build is a source
// build, bringing a real git checkout forward to a release's tag from a real
// "upstream" repository (the git steps run as the client runs them), what refuses it
// and how it is put back, and the helper that rebuilds after the client exits, run
// with a stand-in dotnet. The helper only ever runs on a player's machine, so
// executing it is the only way to see that its relaunch argv and its failure log
// come out right.
public sealed class SourceBuildUpdateTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mudplay-source-" + Path.GetRandomFileName());

    public SourceBuildUpdateTests() => Directory.CreateDirectory(_root);

    public void Dispose() => DeleteTree(_root);

    // ----- Which build is a source build ----------------------------------------------

    [Fact]
    public void ABuildOutputFolderUnderACheckout_IsASourceBuild_InItsConfiguration()
    {
        string checkout = Path.Combine(_root, "MudPlay");
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(checkout).FullName, SourceCheckout.ProjectFile), "<Project/>");
        string debug = Directory.CreateDirectory(Path.Combine(checkout, "bin", "Debug", "net11.0")).FullName;
        string release = Directory.CreateDirectory(Path.Combine(checkout, "bin", "Release", "net11.0", "linux-x64")).FullName;

        SourceCheckout found = SourceCheckout.Find(debug)!;
        Assert.Equal(checkout, found.Root);
        Assert.Equal("Debug", found.Configuration);
        Assert.Equal(Path.Combine(checkout, SourceCheckout.ProjectFile), found.Project);
        Assert.Equal(debug, found.OutputDirectory);
        Assert.False(found.IsGitClone);
        Assert.Equal("Release", SourceCheckout.Find(release)!.Configuration);

        // A published build, wherever it sits, and a bin/ folder with no project above it.
        Assert.Null(SourceCheckout.Find(Directory.CreateDirectory(Path.Combine(_root, "Downloads", "MudPlay")).FullName));
        Assert.Null(SourceCheckout.Find(Directory.CreateDirectory(Path.Combine(_root, "other", "bin", "Debug", "net11.0")).FullName));
    }

    // ----- Bringing the checkout forward ----------------------------------------------

    [Fact]
    public async System.Threading.Tasks.Task ACheckoutOnItsBranch_IsFastForwardedToTheTag_AndPutBackOnRollBack()
    {
        if (Upstream() is not { } up) return;
        Repo src = Clone(up, at: "v1.0.0");
        SourceUpdater updater = new(src.Checkout, null, up.Path);

        (string? from, string? error) = await updater.BringForwardAsync("v1.1.0", default);

        Assert.Null(error);
        Assert.Equal(up.Commit("v1.0.0"), from);
        Assert.Equal(up.Commit("v1.1.0"), src.Head());
        Assert.Equal("refs/heads/main", src.Git("symbolic-ref", "HEAD"));
        Assert.Equal("1.1.0", src.Read("version.txt"));

        await updater.RollBackAsync(from!, default);
        Assert.Equal(up.Commit("v1.0.0"), src.Head());
        Assert.Equal("refs/heads/main", src.Git("symbolic-ref", "HEAD"));
        Assert.Equal("1.0.0", src.Read("version.txt"));
    }

    [Fact]
    public async System.Threading.Tasks.Task ADetachedCheckout_IsMovedToTheTag()
    {
        if (Upstream() is not { } up) return;
        Repo src = Clone(up, at: "v1.0.0");
        src.Git("checkout", "--detach", "v1.0.0");

        (string? from, string? error) = await new SourceUpdater(src.Checkout, null, up.Path).BringForwardAsync("v1.1.0", default);

        Assert.Null(error);
        Assert.NotNull(from);
        Assert.Equal(up.Commit("v1.1.0"), src.Head());
    }

    // Changes not committed, or commits the release doesn't hold, refuse with the reason
    // and leave the checkout where it was; so does a source folder that isn't a clone.
    [Fact]
    public async System.Threading.Tasks.Task WorkOfThePlayers_OrNoClone_RefusesTheUpdate_AndTouchesNothing()
    {
        if (Upstream() is not { } up) return;
        Repo dirty = Clone(up, at: "v1.0.0", name: "dirty");
        File.WriteAllText(Path.Combine(dirty.Path, "version.txt"), "mine");
        (string? from, string? error) = await new SourceUpdater(dirty.Checkout, null, up.Path).BringForwardAsync("v1.1.0", default);
        Assert.Null(from);
        Assert.Contains("changes not committed", error);
        Assert.Equal(up.Commit("v1.0.0"), dirty.Head());
        Assert.Equal("mine", dirty.Read("version.txt"));

        Repo ahead = Clone(up, at: "v1.0.0", name: "ahead");
        File.WriteAllText(Path.Combine(ahead.Path, "mine.txt"), "my work");
        ahead.Git("add", "mine.txt");
        ahead.Git("commit", "-q", "-m", "my work");
        string mine = ahead.Head();
        (from, error) = await new SourceUpdater(ahead.Checkout, null, up.Path).BringForwardAsync("v1.1.0", default);
        Assert.Null(from);
        Assert.Contains("can't be brought forward without a merge", error);
        Assert.Equal(mine, ahead.Head());

        string zip = Path.Combine(_root, "zip");
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(zip).FullName, SourceCheckout.ProjectFile), "<Project/>");
        SourceCheckout unzipped = SourceCheckout.Find(Directory.CreateDirectory(Path.Combine(zip, "bin", "Debug", "net11.0")).FullName)!;
        Assert.Contains("isn't a git clone", await new SourceUpdater(unzipped, null, up.Path).WhyNotAsync(default));
    }

    // ----- The rebuild after the client exits (bash) ----------------------------------

    // The rebuild runs in the build's own configuration into its own folder, then the
    // build in that folder is started with the session's profile and reconnect, and the helper leaves
    // nothing behind.
    [Fact]
    public void Posix_TheRebuild_StartsTheNewBuild_WithTheSession()
    {
        if (!Bash) return;
        RebuildBox box = new(_root, buildFails: false);

        box.Run(new UpdateRelaunch("Some BBS/Bob the Bard", Reconnect: true));

        Assert.Equal(new[] { "--profile", "Some BBS/Bob the Bard", "--reconnect" }, box.Launched());
        Assert.Equal($"build {box.Checkout.Project} -c Debug -o {box.Checkout.OutputDirectory} -nologo", box.BuildArgs());
        Assert.False(File.Exists(box.FailedLog));
        Assert.False(File.Exists(box.Script));
    }

    // A rebuild that fails leaves its output in the failure log beside the program, and
    // the build that was there is started all the same.
    [Fact]
    public void Posix_ARebuildThatFails_LeavesItsOutput_AndStartsTheBuildThatWasThere()
    {
        if (!Bash) return;
        RebuildBox box = new(_root, buildFails: true);

        box.Run(new UpdateRelaunch(null, Reconnect: false));

        Assert.Empty(box.Launched());
        string log = File.ReadAllText(box.FailedLog);
        Assert.Contains("rebuilding it failed", log);
        Assert.Contains("error CS0103: the build broke", log);
        Assert.False(File.Exists(box.Script));
    }

    // ----- The rebuild helper for Windows (cmd), its shape ----------------------------

    // cmd can't run here, so its shape is pinned: CRLF lines, every value read from the
    // environment, and no path from the player's folders expanded inside a ( ) block.
    [Fact]
    public void Windows_TheRebuildHelper_ReadsItsValues_AndKeepsPathsOutOfBlocks()
    {
        string cmd = SourceRebuildScriptBuilder.BuildWindows();
        Assert.DoesNotContain(cmd.Replace("\r\n", ""), c => c == '\n');
        foreach (string name in new[] { "PID", "ROOT", "PROJECT", "CONFIG", "OUT", "APPHOST", "DLL", "FAILED", "PROFILE", "RECONNECT" })
            Assert.Contains($"set \"{name}=%MUDPLAY_SRC_{name}%\"", cmd);
        Assert.Contains("call dotnet build \"%PROJECT%\" -c \"%CONFIG%\" -o \"%OUT%\" -nologo", cmd);
        foreach (string line in cmd.Split("\r\n").Where(l => l.Contains('(') && !l.TrimStart().StartsWith("rem", StringComparison.Ordinal)))
            Assert.DoesNotMatch(@"\(.*%(ROOT|PROJECT|OUT|APPHOST|DLL|FAILED|LOG)%", line);
    }

    // ----- Helpers --------------------------------------------------------------------

    private static bool Bash => OperatingSystem.IsLinux() || OperatingSystem.IsMacOS();

    // A repository with MudPlay.csproj and version.txt, tagged v1.0.0 then v1.1.0; null
    // when git isn't on the machine.
    private Repo? Upstream()
    {
        Repo up = new(Path.Combine(_root, "upstream"), checkout: false);
        if (!up.TryGit("init", "-q", "-b", "main")) return null;
        File.WriteAllText(Path.Combine(up.Path, SourceCheckout.ProjectFile), "<Project/>");
        File.WriteAllText(Path.Combine(up.Path, "version.txt"), "1.0.0");
        up.Git("add", ".");
        up.Git("commit", "-q", "-m", "1.0.0");
        up.Git("tag", "v1.0.0");
        File.WriteAllText(Path.Combine(up.Path, "version.txt"), "1.1.0");
        up.Git("commit", "-q", "-am", "1.1.0");
        up.Git("tag", "v1.1.0");
        return up;
    }

    // A clone of up, its main branch at a tag, built (its bin/Debug output folder there).
    private Repo Clone(Repo up, string at, string name = "src")
    {
        string path = Path.Combine(_root, name);
        Repo.RunGit(_root, "clone", "-q", "--no-tags", up.Path, path);
        Repo src = new(path, checkout: true);
        src.Git("fetch", "-q", up.Path, $"refs/tags/{at}:refs/tags/{at}");
        src.Git("reset", "-q", "--hard", at);
        return src;
    }

    private sealed class Repo
    {
        public Repo(string path, bool checkout)
        {
            Path = path;
            Directory.CreateDirectory(path);
            if (checkout)
                Checkout = SourceCheckout.Find(Directory.CreateDirectory(System.IO.Path.Combine(path, "bin", "Debug", "net11.0")).FullName)!;
        }

        public string Path { get; }
        public SourceCheckout Checkout { get; } = null!;

        public string Head() => Git("rev-parse", "HEAD");
        public string Commit(string tag) => Git("rev-parse", $"{tag}^{{commit}}");
        public string Read(string file) => File.ReadAllText(System.IO.Path.Combine(Path, file)).Trim();

        public string Git(params string[] args) => RunGit(Path, args);

        public bool TryGit(params string[] args)
        {
            try
            {
                RunGit(Path, args);
                return true;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return false;
            }
        }

        public static string RunGit(string dir, params string[] args)
        {
            var psi = new ProcessStartInfo("git")
            {
                WorkingDirectory = dir,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            foreach (string a in new[] { "-c", "user.name=test", "-c", "user.email=test@example.invalid", "-c", "commit.gpgsign=false" }.Concat(args))
                psi.ArgumentList.Add(a);
            using Process p = Process.Start(psi)!;
            string output = p.StandardOutput.ReadToEnd();
            string error = p.StandardError.ReadToEnd();
            p.WaitForExit();
            Assert.True(p.ExitCode == 0, $"git {string.Join(' ', args)} failed: {error}");
            return output.Trim();
        }
    }

    // A checkout's output folder holding a stand-in program that records its argv, a
    // stand-in dotnet ahead on PATH that records how it was run (and fails when asked),
    // and the helper as SourceUpdater writes and starts it.
    private sealed class RebuildBox
    {
        private readonly string _bin;
        private readonly bool _buildFails;

        public RebuildBox(string root, bool buildFails)
        {
            _buildFails = buildFails;
            string checkout = Directory.CreateDirectory(Path.Combine(root, "MudPlay")).FullName;
            File.WriteAllText(Path.Combine(checkout, SourceCheckout.ProjectFile), "<Project/>");
            Checkout = SourceCheckout.Find(Directory.CreateDirectory(Path.Combine(checkout, "bin", "Debug", "net11.0")).FullName)!;
            _bin = Directory.CreateDirectory(Path.Combine(root, "fakebin")).FullName;
            Marks = Directory.CreateDirectory(Path.Combine(root, "marks")).FullName;
            Executable(Checkout.AppHost, $"printf '%s\\n' \"$@\" > '{Marks}/argv.txt'; touch '{Marks}/launched'");
            Executable(Path.Combine(_bin, "dotnet"),
                $"printf '%s' \"$*\" > '{Marks}/build.txt'; "
                + "if [ -n \"${FAKE_BUILD_FAILS:-}\" ]; then echo 'error CS0103: the build broke'; exit 1; fi; echo built");
            Script = Path.Combine(root, "mudplay-rebuild-test.sh");
        }

        public SourceCheckout Checkout { get; }
        public string Marks { get; }
        public string Script { get; }
        public string FailedLog => Path.Combine(Checkout.OutputDirectory, "MudPlay-update-failed.log");

        public void Run(UpdateRelaunch relaunch)
        {
            File.WriteAllText(Script, SourceRebuildScriptBuilder.BuildPosix());
            // A client already gone: the helper's wait ends at once.
            using Process gone = Process.Start(new ProcessStartInfo("true") { UseShellExecute = false })!;
            gone.WaitForExit();
            ProcessStartInfo psi = SourceUpdater.RebuildStartInfo(Script, windows: false, Checkout, gone.Id, relaunch);
            psi.Environment["PATH"] = _bin + ":" + Environment.GetEnvironmentVariable("PATH");
            if (_buildFails) psi.Environment["FAKE_BUILD_FAILS"] = "1";
            using Process p = Process.Start(psi)!;
            Assert.True(p.WaitForExit(60_000), "the rebuild helper didn't finish");
        }

        public string[] Launched()
        {
            string done = Path.Combine(Marks, "launched");
            for (int i = 0; i < 200 && !File.Exists(done); i++) Thread.Sleep(50);
            Assert.True(File.Exists(done), "the build was never started");
            return File.ReadAllLines(Path.Combine(Marks, "argv.txt")).Where(l => l.Length > 0).ToArray();
        }

        public string BuildArgs() => File.ReadAllText(Path.Combine(Marks, "build.txt"));

        private static void Executable(string path, string body)
        {
            File.WriteAllText(path, "#!/usr/bin/env bash\n" + body + "\n");
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    // git leaves read-only object files, which Directory.Delete refuses on Windows.
    private static void DeleteTree(string dir)
    {
        if (!Directory.Exists(dir)) return;
        try
        {
            foreach (string f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                File.SetAttributes(f, FileAttributes.Normal);
            Directory.Delete(dir, recursive: true);
        }
        catch (IOException) { /* best-effort cleanup of a temp folder */ }
        catch (UnauthorizedAccessException) { /* best-effort cleanup of a temp folder */ }
    }
}
