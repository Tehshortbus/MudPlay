using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace MudPlay.Services.Update;

// Updates a source build: brings the git checkout forward to the release's tag and
// rebuilds it. The tag is fetched from MudPlay's own repository, whatever the clone's
// remotes are (a fork's origin may not carry it), and the checkout only ever moves
// forward along history: a branch is fast-forwarded, a detached checkout moved to the
// tag. Uncommitted changes, or commits the release doesn't hold, refuse the update
// with the reason, since a merge could need the player's hand. The brought-forward
// source is built into a scratch folder while the client still runs, so a build that
// fails puts the checkout back where it was, with the build's error, and nothing else
// changes. Only then does the client exit, for a helper (SourceRebuildScriptBuilder)
// to rebuild into the running build's own folder, which the running program locks,
// and start the new build.
public sealed class SourceUpdater
{
    public const string OfficialRepository = "https://github.com/Tehshortbus/MudPlay.git";
    private static readonly TimeSpan GitTimeout = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes(15);

    private readonly SourceCheckout _checkout;
    private readonly string _repository;
    private readonly LogService? _log;

    // repository: where the release tags are fetched from.
    public SourceUpdater(SourceCheckout checkout, LogService? log, string repository = OfficialRepository)
    {
        _checkout = checkout ?? throw new ArgumentNullException(nameof(checkout));
        _repository = repository;
        _log = log;
    }

    // Why the source can't be brought forward and rebuilt, or null when it can.
    public async Task<string?> WhyNotAsync(CancellationToken ct)
    {
        if (!_checkout.IsGitClone)
            return "this source folder isn't a git clone (a downloaded ZIP of the source has no history to bring forward)";
        if (await GitAsync(ct, "status", "--porcelain", "--untracked-files=no").ConfigureAwait(false) is not { } status)
            return "git isn't on your PATH";
        if (!status.Succeeded) return $"git can't read the checkout: {status.Tail(3)}";
        if (status.Output.Trim().Length > 0)
            return $"the checkout has changes not committed; commit or stash them first ({_checkout.Root})";
        if (await ToolRun.RunAsync("dotnet", ["--version"], _checkout.Root, GitTimeout, ct).ConfigureAwait(false) is not { Succeeded: true })
            return "the .NET SDK (dotnet) isn't on your PATH";
        return null;
    }

    // Brings the checkout to tag. From is the commit it was at, for RollBackAsync; Error
    // says why it didn't move (the checkout is then untouched).
    public async Task<(string? From, string? Error)> BringForwardAsync(string tag, CancellationToken ct)
    {
        if (await WhyNotAsync(ct).ConfigureAwait(false) is { } why) return (null, why);
        if (await GitAsync(ct, "rev-parse", "HEAD").ConfigureAwait(false) is not { Succeeded: true } head)
            return (null, "git can't tell which commit the checkout is on");
        string from = head.Output.Trim();
        string tagRef = $"refs/tags/{tag}";

        _log?.Info("Update", $"source update: fetching {tag} from {_repository} into {_checkout.Root} (at {Short(from)})");
        ToolRun.Result? fetch = await GitAsync(ct, "fetch", "--no-tags", _repository, $"+{tagRef}:{tagRef}").ConfigureAwait(false);
        if (fetch is not { Succeeded: true })
            return (null, $"fetching {tag} failed: {fetch?.Tail(4)}");
        if (await GitAsync(ct, "merge-base", "--is-ancestor", "HEAD", tagRef).ConfigureAwait(false) is not { ExitCode: 0 })
            return (null, $"the checkout holds commits {tag} doesn't (another branch, or work of your own), "
                          + "so it can't be brought forward without a merge; merge it yourself, or switch to the published build");

        ToolRun.Result? move = await OnBranchAsync(ct).ConfigureAwait(false)
            ? await GitAsync(ct, "merge", "--ff-only", tagRef).ConfigureAwait(false)
            : await GitAsync(ct, "checkout", "--detach", tagRef).ConfigureAwait(false);
        if (move is not { Succeeded: true })
            return (null, $"moving the checkout to {tag} failed: {move?.Tail(4)}");
        _log?.Info("Update", $"source update: the checkout moved from {Short(from)} to {tag}");
        return (from, null);
    }

    // Puts the checkout back on from, after a build of the brought-forward source failed.
    public async Task RollBackAsync(string from, CancellationToken ct)
    {
        ToolRun.Result? back = await OnBranchAsync(ct).ConfigureAwait(false)
            ? await GitAsync(ct, "reset", "--keep", from).ConfigureAwait(false)
            : await GitAsync(ct, "checkout", "--detach", from).ConfigureAwait(false);
        if (back is { Succeeded: true }) _log?.Info("Update", $"source update: the checkout is back on {Short(from)}");
        else _log?.Warn("Update", $"source update: putting the checkout back on {Short(from)} failed: {back?.Tail(4)}");
    }

    // Builds the checkout into a scratch folder; null when it built, else the build's error.
    public async Task<string?> TestBuildAsync(CancellationToken ct)
    {
        string scratch = Path.Combine(Path.GetTempPath(), "mudplay-source-build-" + Guid.NewGuid().ToString("N"));
        try
        {
            _log?.Info("Update", $"source update: test build ({_checkout.Configuration}) of {_checkout.Project}");
            ToolRun.Result? build = await ToolRun.RunAsync("dotnet",
                ["build", _checkout.Project, "-c", _checkout.Configuration, "-o", scratch, "-nologo"],
                _checkout.Root, BuildTimeout, ct).ConfigureAwait(false);
            if (build is { Succeeded: true }) return null;
            _log?.Warn("Update", $"source update: the test build failed:\n{build?.Tail(30)}");
            return build is null ? "dotnet couldn't be started" : build.Value.Tail(8);
        }
        finally
        {
            try { if (Directory.Exists(scratch)) Directory.Delete(scratch, recursive: true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* best-effort temp cleanup */ }
        }
    }

    // Starts the helper that waits for this client to exit, rebuilds in place and starts
    // the new build (the old one if the rebuild fails, with its output beside it).
    public void StartRebuild(UpdateRelaunch relaunch)
    {
        bool windows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
        string script = Path.Combine(Path.GetTempPath(), $"mudplay-rebuild-{Guid.NewGuid():N}{(windows ? ".cmd" : ".sh")}");
        File.WriteAllText(script, windows ? SourceRebuildScriptBuilder.BuildWindows() : SourceRebuildScriptBuilder.BuildPosix());
        Process.Start(RebuildStartInfo(script, windows, _checkout, Environment.ProcessId, relaunch));
        _log?.Info("Update", $"source update: rebuild helper started — exiting for it to rebuild {_checkout.OutputDirectory}"
                             + $" (relaunch: profile={relaunch.ProfileToken ?? "none"}, reconnect={relaunch.Reconnect})");
    }

    // Every value goes through the environment, as the swap helper's do
    // (UpdateInstaller.SwapStartInfo): cmd re-parses its command line.
    public static ProcessStartInfo RebuildStartInfo(string scriptPath, bool windows, SourceCheckout checkout, int pid,
        UpdateRelaunch relaunch)
    {
        ProcessStartInfo psi = UpdateInstaller.HelperStartInfo(scriptPath, windows);
        psi.Environment["MUDPLAY_SRC_PID"] = pid.ToString(System.Globalization.CultureInfo.InvariantCulture);
        psi.Environment["MUDPLAY_SRC_ROOT"] = checkout.Root;
        psi.Environment["MUDPLAY_SRC_PROJECT"] = checkout.Project;
        psi.Environment["MUDPLAY_SRC_CONFIG"] = checkout.Configuration;
        psi.Environment["MUDPLAY_SRC_OUT"] = checkout.OutputDirectory;
        psi.Environment["MUDPLAY_SRC_APPHOST"] = checkout.AppHost;
        psi.Environment["MUDPLAY_SRC_DLL"] = checkout.Assembly;
        psi.Environment["MUDPLAY_SRC_FAILED"] = Path.Combine(checkout.OutputDirectory, "MudPlay-update-failed.log");
        psi.Environment["MUDPLAY_SRC_PROFILE"] = relaunch.ProfileToken ?? "";
        psi.Environment["MUDPLAY_SRC_RECONNECT"] = relaunch.Reconnect ? "1" : "";
        return psi;
    }

    private async Task<bool> OnBranchAsync(CancellationToken ct) =>
        await GitAsync(ct, "symbolic-ref", "-q", "HEAD").ConfigureAwait(false) is { Succeeded: true };

    private Task<ToolRun.Result?> GitAsync(CancellationToken ct, params string[] args) =>
        ToolRun.RunAsync("git", ["-C", _checkout.Root, .. args], _checkout.Root, GitTimeout, ct);

    private static string Short(string commit) => commit.Length > 9 ? commit[..9] : commit;
}
