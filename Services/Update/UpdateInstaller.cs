using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace MudPlay.Services.Update;

// The dangerous half: downloads the release archive, verifies its SHA-256 against
// the release's SHA256SUMS.txt (we're about to RUN this, so an unverified download
// is refused), extracts it, works out which files the swap touches (UpdatePlan),
// then spawns a detached swap helper and asks the app to exit. Nothing in the live
// install is touched until the app has exited and the helper runs — so any failure
// here leaves the current install intact.
public sealed class UpdateInstaller
{
    private const string ChecksumAssetName = "SHA256SUMS.txt";

    private readonly HttpClient _http;
    private readonly LogService? _log;

    public UpdateInstaller(HttpClient http, LogService? log)
    {
        _http = http;
        _log = log;
    }

    // installInto: a folder to install the published build into in place of the running
    // program's own, and start it from (a source build switching to the published one;
    // UpdatePlatform.PublishedInstallDirectory). Its program is updated if it has one.
    public async Task<UpdateApplyResult> ApplyAsync(
        UpdateCheckResult result, IProgress<double>? progress,
        Func<Task<UpdateRelaunch>> prepareExit, Action onExit, CancellationToken ct, string? installInto = null)
    {
        if (result.Asset is not { } asset) return UpdateApplyResult.Fail("no asset to download");
        string? installDir = installInto ?? UpdatePlatform.InstallDirectory();
        if (installDir is null) return UpdateApplyResult.Fail("couldn't locate the install directory");
        string? exe = installInto is null ? Environment.ProcessPath : Path.Combine(installInto, UpdatePlan.ReleaseExeName);
        if (string.IsNullOrEmpty(exe)) return UpdateApplyResult.Fail("couldn't locate the running executable");

        IReadOnlyList<UpdateStaging.Place> places = UpdateStaging.Places();
        long needed = UpdateStaging.Needed(asset.Size);
        if (UpdateStaging.Pick(places, needed) is not { } workParent)
        {
            string noRoom = UpdateStaging.NoRoom(places, needed);
            _log?.Warn("Update", noRoom);
            return UpdateApplyResult.Fail(noRoom);
        }
        _log?.Info("Update", $"staging in {workParent} (needs about {needed / (1024 * 1024)} MB; {UpdateStaging.Describe(places)})");
        string work = Path.Combine(workParent, "mudplay-update-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(work);
            // The asset's name comes from the release's page: kept to one file name in
            // the work folder.
            if (PathGuard.Child(work, Path.GetFileName(asset.Name)) is not { } archive)
            {
                _log?.Warn("Update", $"release asset name {PathGuard.Show(asset.Name)} can't be a file name — refusing to install");
                TryDelete(work);
                return UpdateApplyResult.Fail("the release's download has a name that can't be saved — not installed");
            }

            _log?.Info("Update", $"downloading {asset.Name} ({asset.Size / (1024 * 1024)} MB)");
            await DownloadAsync(asset, archive, progress, ct).ConfigureAwait(false);

            // Verify against a FRESH SHA256SUMS (never a cached hash) — the gate on
            // running downloaded code.
            string? expected = await FetchExpectedHashAsync(asset.DownloadUrl, asset.Name, ct).ConfigureAwait(false);
            if (expected is null)
                return UpdateApplyResult.Fail("no published checksum for this build — refusing to install unverified");
            string actual = ComputeSha256(archive);
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            {
                _log?.Warn("Update", $"checksum mismatch: expected {expected}, got {actual}");
                return UpdateApplyResult.Fail("download failed verification (checksum mismatch) — not installed");
            }
            _log?.Info("Update", "checksum verified — extracting");

            string staging = Path.Combine(work, "staging");
            Directory.CreateDirectory(staging);
            await ExtractAsync(archive, staging, asset.Name, ct).ConfigureAwait(false);

            string exeName = Path.GetFileName(exe);
            string newRoot = ResolveNewRoot(staging, exeName);
            if (installInto is not null && !PlaceFirstProgram(installInto, exe, newRoot))
            {
                TryDelete(work);
                return UpdateApplyResult.Fail($"couldn't put the published build in {installInto}");
            }

            // Exactly which files go in, decided here so the helper only works through
            // one list and touches nothing else in the install folder (it may be the
            // user's Downloads or Desktop).
            if (UpdatePlan.Build(installDir, exeName, newRoot, out string? refusal) is not { } plan)
            {
                _log?.Warn("Update", $"update refused: {refusal}");
                TryDelete(work);
                return UpdateApplyResult.Fail("update refused: " + refusal);
            }
            string installList = plan.WriteList(work);
            _log?.Info("Update", $"update plan for {installDir}: {plan.Describe()}");
            foreach (string line in RetiredFiles.CleanAbandonedSwapCopies(exe))
                _log?.Info("Update", line);

            // Write the swap helper OUTSIDE the work dir (it deletes work at the end,
            // so `rm -rf work` mustn't remove the helper before it's done). The helper
            // deletes itself as its final step, so no update leftovers survive. It
            // goes beside the work dir: a temp folder too full to stage in may not
            // take even the script.
            bool windows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
            string scriptPath = Path.Combine(workParent,
                $"mudplay-swap-{Guid.NewGuid():N}{(windows ? ".cmd" : ".sh")}");
            File.WriteAllText(scriptPath, windows ? SwapScriptBuilder.BuildWindows() : SwapScriptBuilder.BuildPosix());
            if (!windows) TryChmodExec(scriptPath);

            // Last point where a failure still leaves the install untouched, so this
            // is where the app stands the session down: it closes the connection and
            // tells us what the relaunch has to restore. Everything above this line
            // is recoverable; everything below assumes we're on our way out.
            UpdateRelaunch relaunch = await prepareExit().ConfigureAwait(false);

            Process.Start(SwapStartInfo(scriptPath, windows, new SwapRequest(
                Environment.ProcessId.ToString(), newRoot, Path.Combine(newRoot, plan.NewExe), installDir, exe,
                work, relaunch.ProfileToken ?? "", relaunch.Reconnect ? "1" : "", installList)));
            _log?.Info("Update", "swap helper launched — exiting to let it replace the install"
                                 + $" (relaunch: profile={relaunch.ProfileToken ?? "none"},"
                                 + $" reconnect={relaunch.Reconnect})");

            onExit();
            return UpdateApplyResult.Started();
        }
        catch (OperationCanceledException)
        {
            TryDelete(work);
            return UpdateApplyResult.Fail("update cancelled");
        }
        catch (Exception ex)
        {
            _log?.Warn("Update", $"apply failed: {ex.GetType().Name}: {ex.Message}");
            TryDelete(work);
            return UpdateApplyResult.Fail(ex.Message);
        }
    }

    private async Task DownloadAsync(UpdateAsset asset, string destPath, IProgress<double>? progress, CancellationToken ct)
    {
        using HttpResponseMessage resp = await _http
            .GetAsync(asset.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        long total = resp.Content.Headers.ContentLength ?? asset.Size;
        await using Stream net = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using var file = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None);

        var buffer = new byte[81920];
        long read = 0;
        int n;
        while ((n = await net.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            await file.WriteAsync(buffer.AsMemory(0, n), ct).ConfigureAwait(false);
            read += n;
            if (total > 0) progress?.Report(Math.Clamp((double)read / total, 0, 1));
        }
    }

    private async Task<string?> FetchExpectedHashAsync(string assetUrl, string assetName, CancellationToken ct)
    {
        // The asset and the checksums file share a release directory:
        // …/releases/download/<tag>/<name>. Swap the filename to reach SHA256SUMS.
        int slash = assetUrl.LastIndexOf('/');
        if (slash < 0) return null;
        string sumsUrl = assetUrl[..(slash + 1)] + ChecksumAssetName;
        try
        {
            string text = await _http.GetStringAsync(sumsUrl, ct).ConfigureAwait(false);
            return ReleaseParser.ParseSha256Sums(text).TryGetValue(assetName, out string? h) ? h : null;
        }
        catch
        {
            return null;
        }
    }

    private static async Task ExtractAsync(string archive, string destDir, string assetName, CancellationToken ct)
    {
        if (assetName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            await Task.Run(() => ZipFile.ExtractToDirectory(archive, destDir, overwriteFiles: true), ct)
                .ConfigureAwait(false);
            return;
        }
        // .tar.gz — gunzip then untar. TarFile sets unix permissions from the entries.
        await Task.Run(() =>
        {
            using FileStream fs = File.OpenRead(archive);
            using var gz = new GZipStream(fs, CompressionMode.Decompress);
            System.Formats.Tar.TarFile.ExtractToDirectory(gz, destDir, overwriteFiles: true);
        }, ct).ConfigureAwait(false);
    }

    // The publisher may tar the publish folder's CONTENTS (flat) or the folder
    // itself (one subdir). Descend into a lone subdirectory when the exe isn't at the
    // top; otherwise the staging dir is the new app root.
    private static string ResolveNewRoot(string staging, string exeName)
    {
        if (File.Exists(Path.Combine(staging, exeName))) return staging;
        string[] dirs = Directory.GetDirectories(staging);
        string[] files = Directory.GetFiles(staging);
        if (dirs.Length == 1 && files.Length == 0) return dirs[0];
        return staging;
    }

    // How the swap helper is started. Every value goes through the environment,
    // never the command line: cmd re-parses its command line, so a folder named
    // "R&D" would end the command at the "&", and more than two quotes on it lose
    // their meaning. The cmd line itself names only the script, by its own file
    // name (ours: "mudplay-swap-<guid>.cmd") from its own folder, so nothing the
    // user named is on it; /d skips any AutoRun command and /v:off delayed
    // expansion, either of which could rewrite the script's lines.
    public static ProcessStartInfo SwapStartInfo(string scriptPath, bool windows, SwapRequest request)
    {
        ProcessStartInfo psi = HelperStartInfo(scriptPath, windows);
        psi.Environment["MUDPLAY_SWAP_PID"] = request.Pid;
        psi.Environment["MUDPLAY_SWAP_NEW"] = request.NewRoot;
        psi.Environment["MUDPLAY_SWAP_NEWEXE"] = request.NewExe;
        psi.Environment["MUDPLAY_SWAP_DST"] = request.InstallDir;
        psi.Environment["MUDPLAY_SWAP_EXE"] = request.Exe;
        psi.Environment["MUDPLAY_SWAP_STAGE"] = request.Stage;
        psi.Environment["MUDPLAY_SWAP_PROFILE"] = request.Profile;
        psi.Environment["MUDPLAY_SWAP_RECONNECT"] = request.Reconnect;
        psi.Environment["MUDPLAY_SWAP_INSTALL"] = request.InstallList;
        return psi;
    }

    // A helper script started detached, with no console, its values to come in the
    // environment.
    public static ProcessStartInfo HelperStartInfo(string scriptPath, bool windows)
    {
        var psi = new ProcessStartInfo
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(scriptPath) ?? Path.GetTempPath(),
        };
        if (windows)
        {
            psi.FileName = "cmd.exe";
            psi.Arguments = $"/d /v:off /s /c \"\"{Path.GetFileName(scriptPath)}\"\"";
        }
        else
        {
            psi.FileName = "/usr/bin/env";
            psi.ArgumentList.Add("bash");
            psi.ArgumentList.Add(scriptPath);
        }
        return psi;
    }

    // A folder the published build is installed into for the first time has no program
    // for the swap to replace: the verified one goes in first, and the swap then puts the
    // whole build in beside it as an update does. A folder that has one is left as it is.
    private bool PlaceFirstProgram(string folder, string exe, string newRoot)
    {
        try
        {
            Directory.CreateDirectory(folder);
            if (File.Exists(exe)) return true;
            string staged = Path.Combine(newRoot, UpdatePlan.ReleaseExeName);
            if (!File.Exists(staged)) return false;
            File.Copy(staged, exe);
            _log?.Info("Update", $"first install of the published build in {folder}");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log?.Warn("Update", $"couldn't install the published build in {folder}: {ex.Message}");
            return false;
        }
    }

    private static string ComputeSha256(string path)
    {
        using FileStream fs = File.OpenRead(path);
        byte[] hash = SHA256.HashData(fs);
        return Convert.ToHexStringLower(hash);
    }

    private static void TryChmodExec(string path)
    {
        if (OperatingSystem.IsWindows()) return;   // no unix mode + satisfies CA1416
        try { File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }
        catch { /* unsupported filesystem — the env-bash spawn doesn't need the +x */ }
    }

    private static void TryDelete(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); }
        catch { /* best-effort temp cleanup */ }
    }
}
