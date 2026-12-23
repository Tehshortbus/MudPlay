using System;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace MudPlay.Services.Update;

// Self-update against GitHub Releases. Checks whether a newer published build
// exists for THIS platform, caches the verdict, and (on explicit user request)
// downloads + verifies + swaps it in and relaunches. It never installs on its
// own — a startup check only sets the availability flag the splash + Help menu
// read; the actual replace is user-initiated.
//
// Threading: CheckAsync runs its HTTP off the UI thread and raises
// AvailabilityChanged from wherever the await resumes — subscribers (splash,
// menu) marshal to the UI thread themselves.
public sealed class UpdateService : IDisposable
{
    private const string LatestReleaseApi =
        "https://api.github.com/repos/Tehshortbus/MudPlay/releases/latest";
    private const string RawContentBase =
        "https://raw.githubusercontent.com/Tehshortbus/MudPlay";
    private const string ChecksumAssetName = "SHA256SUMS.txt";

    // How often the auto-check timer wakes to ask "have we crossed a slot yet?".
    // Coarse on purpose — the work per tick is one DateTime compare.
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(5);

    private readonly HttpClient _http;
    private readonly LogService? _log;
    private Timer? _autoCheckTimer;
    private DateTime _nextAutoCheck;
    private bool _disposed;

    // The most recent check's verdict — null until the first check runs.
    public UpdateCheckResult? Last { get; private set; }

    public bool UpdateAvailable => Last?.UpdateAvailable == true;

    // Raised after every check that changes the availability verdict (may fire on a
    // background thread — marshal in the handler).
    public event Action? AvailabilityChanged;

    public UpdateService(LogService? log = null)
    {
        _log = log;
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        // GitHub's API rejects requests with no User-Agent.
        _http.DefaultRequestHeaders.UserAgent.ParseAdd($"MudPlay/{AppInfo.Version}");
        _http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }

    // Query GitHub for the latest release and decide whether it's a newer build with
    // an asset for this platform. Pure network + parsing — no side effects beyond
    // caching the result and raising AvailabilityChanged. Safe to call anywhere
    // (including a dev build); only ApplyAsync cares whether we're a real install.
    public async Task<UpdateCheckResult> CheckAsync(CancellationToken ct = default)
    {
        string current = AppInfo.Version;
        try
        {
            string json = await _http.GetStringAsync(LatestReleaseApi, ct).ConfigureAwait(false);
            if (ReleaseParser.ParseRelease(json) is not { } rel)
                return Store(UpdateCheckResult.Failed(current, "could not parse the latest release"));

            if (!ReleaseParser.IsNewer(current, rel.Version))
                return Store(new(UpdateAvailability.UpToDate, current, rel.Version,
                    null, null, rel.HtmlUrl, rel.Notes, null));

            // A newer build: show the CHANGELOG entries it brings, not the hand-authored
            // release body (that's publish boilerplate — the asset table + checksum
            // notes). Fall back to the release body if the changelog can't be fetched/parsed.
            string? notes = await TryFetchChangelogNotesAsync(rel, current, ct).ConfigureAwait(false) ?? rel.Notes;

            UpdateAsset? asset = rel.Assets.FirstOrDefault(a => UpdatePlatform.MatchesCurrentPlatform(a.Name));
            if (asset is null)
                return Store(new(UpdateAvailability.NoAssetForPlatform, current, rel.Version,
                    null, null, rel.HtmlUrl, notes, null, rel.RawTag));

            string? sha = await TryResolveChecksumAsync(rel, asset.Name, ct).ConfigureAwait(false);
            _log?.Info("Update", $"update available: {current} → {rel.Version} ({asset.Name}, {asset.Size / (1024 * 1024)} MB)");
            return Store(new(UpdateAvailability.UpdateAvailable, current, rel.Version,
                asset, sha, rel.HtmlUrl, notes, null, rel.RawTag));
        }
        catch (OperationCanceledException)
        {
            return Store(UpdateCheckResult.Failed(current, "check cancelled"));
        }
        catch (Exception ex)
        {
            _log?.Debug("Update", $"update check failed: {ex.GetType().Name}: {ex.Message}");
            return Store(UpdateCheckResult.Failed(current, ex.Message));
        }
    }

    // Download + verify + swap-in + relaunch the update in `result`. Delegates the
    // risky part to UpdateInstaller; returns its outcome. `prepareExit` is invoked
    // once the new build is staged and verified — the app closes its connection there
    // and reports what the relaunch should restore. `onExit` then closes the app so
    // the detached swap helper (which waits for this process to exit before replacing
    // files) can do its work. Refuses in a dev build.
    public async Task<UpdateApplyResult> ApplyAsync(
        UpdateCheckResult result, IProgress<double>? progress,
        Func<Task<UpdateRelaunch>> prepareExit, Action onExit, CancellationToken ct = default)
    {
        if (!result.UpdateAvailable || result.Asset is null)
            return UpdateApplyResult.Fail("no update to apply");
        if (!UpdatePlatform.IsSelfContainedInstall())
            return UpdateApplyResult.Fail("self-update isn't available for this build — download it from the release page");

        var installer = new UpdateInstaller(_http, _log);
        return await installer.ApplyAsync(result, progress, prepareExit, onExit, ct).ConfigureAwait(false);
    }

    // The checkout this client was built from, when it runs from a source build rather
    // than a published one: its update brings the source forward or switches to the
    // published build (user, 2026-12-23). Null for a published build, which updates
    // itself as ever.
    public SourceCheckout? Source { get; } = UpdatePlatform.IsSelfContainedInstall() ? null : SourceCheckout.Find();

    // Why the source build can't be brought forward here, or null when it can.
    public Task<string?> WhyNotUpdateSourceAsync(CancellationToken ct) =>
        Source is { } source ? new SourceUpdater(source, _log).WhyNotAsync(ct) : Task.FromResult<string?>("this isn't a source build");

    // Brings the source build's checkout forward to the release and rebuilds it: a test
    // build first, the checkout put back if it fails, then the client exits for the
    // helper to rebuild in place and start the new build. stage reports each step.
    public async Task<UpdateApplyResult> UpdateSourceAsync(UpdateCheckResult result, IProgress<string>? stage,
        Func<Task<UpdateRelaunch>> prepareExit, Action onExit, CancellationToken ct = default)
    {
        if (Source is not { } source) return UpdateApplyResult.Fail("this isn't a source build");
        if (result.Tag is not { Length: > 0 } tag) return UpdateApplyResult.Fail("no newer release to bring the source to");
        var updater = new SourceUpdater(source, _log);
        try
        {
            stage?.Report($"Fetching {tag} and bringing the source forward…");
            (string? from, string? error) = await updater.BringForwardAsync(tag, ct).ConfigureAwait(false);
            if (from is null) return UpdateApplyResult.Fail(error ?? "the source couldn't be brought forward");
            stage?.Report("Building the new source (this can take a minute or two)…");
            if (await updater.TestBuildAsync(ct).ConfigureAwait(false) is { } failed)
            {
                await updater.RollBackAsync(from, CancellationToken.None).ConfigureAwait(false);
                return UpdateApplyResult.Fail($"the new source didn't build, so the checkout was put back as it was:\n{failed}");
            }
            stage?.Report("Built. Restarting to put the new build in place…");
            UpdateRelaunch relaunch = await prepareExit().ConfigureAwait(false);
            updater.StartRebuild(relaunch);
            onExit();
            return UpdateApplyResult.Started();
        }
        catch (OperationCanceledException)
        {
            return UpdateApplyResult.Fail("update cancelled");
        }
        catch (Exception ex)
        {
            _log?.Warn("Update", $"source update failed: {ex.GetType().Name}: {ex.Message}");
            return UpdateApplyResult.Fail(ex.Message);
        }
    }

    // Installs the published build into a folder of its own and starts it in place of
    // this source build (the profiles and settings are shared, in the app folder).
    public async Task<UpdateApplyResult> SwitchToPublishedAsync(
        UpdateCheckResult result, IProgress<double>? progress,
        Func<Task<UpdateRelaunch>> prepareExit, Action onExit, CancellationToken ct = default)
    {
        if (Source is null) return UpdateApplyResult.Fail("this isn't a source build");
        if (!result.UpdateAvailable || result.Asset is null) return UpdateApplyResult.Fail("no published build for this platform");
        string folder = UpdatePlatform.PublishedInstallDirectory();
        _log?.Info("Update", $"switching from the source build to the published {result.LatestVersion} in {folder}");
        var installer = new UpdateInstaller(_http, _log);
        return await installer.ApplyAsync(result, progress, prepareExit, onExit, ct, installInto: folder).ConfigureAwait(false);
    }

    // Fetch CHANGELOG.md at the release's tag — never main, which already carries
    // entries merged after the release — and pull out every entry newer than what's
    // running: the real "what's new" the update window shows. Best-effort: a null (repo
    // has no CHANGELOG at that ref, network hiccup, unparsable) falls back to the
    // release body.
    private async Task<string?> TryFetchChangelogNotesAsync(UpdateRelease rel, string current, CancellationToken ct)
    {
        string url = $"{RawContentBase}/{rel.RawTag}/CHANGELOG.md";
        try
        {
            string md = await _http.GetStringAsync(url, ct).ConfigureAwait(false);
            return ChangelogExtractor.EntriesSince(md, current, rel.Version);
        }
        catch
        {
            return null;
        }
    }

    // Fetch SHA256SUMS.txt (if the release carries it) and pull out the checksum for
    // assetName. Best-effort at check time — ApplyAsync re-fetches + enforces it, so
    // a null here just means "we'll verify at download time".
    private async Task<string?> TryResolveChecksumAsync(UpdateRelease rel, string assetName, CancellationToken ct)
    {
        UpdateAsset? sums = rel.Assets.FirstOrDefault(
            a => a.Name.Equals(ChecksumAssetName, StringComparison.OrdinalIgnoreCase));
        if (sums is null) return null;
        try
        {
            string text = await _http.GetStringAsync(sums.DownloadUrl, ct).ConfigureAwait(false);
            return ReleaseParser.ParseSha256Sums(text).TryGetValue(assetName, out string? h) ? h : null;
        }
        catch
        {
            return null;
        }
    }

    private UpdateCheckResult Store(UpdateCheckResult r)
    {
        bool changed = Last?.State != r.State || Last?.LatestVersion != r.LatestVersion;
        Last = r;
        if (changed) AvailabilityChanged?.Invoke();
        return r;
    }

    // ----- Automatic re-check ---------------------------------------------------

    // Start the twice-a-day re-check. Without it the startup verdict is all a client
    // ever has: one left running for a week keeps reporting whatever was true when it
    // launched, because nothing re-queries on its own.
    //
    // The poll is coarse (PollInterval) and compares wall-clock against the next due
    // slot rather than counting elapsed ticks, so a laptop that suspends across a slot
    // notices on the first tick after it wakes instead of silently skipping the day.
    // `isEnabled` is re-read every tick, so toggling the setting takes effect without
    // restarting anything.
    public void StartAutoChecks(Func<bool> isEnabled)
    {
        ArgumentNullException.ThrowIfNull(isEnabled);
        if (_disposed || _autoCheckTimer is not null) return;

        // First slot is the next one AFTER launch — the startup check already covers
        // right now, so an app opened at 08:59 doesn't check twice in a minute.
        _nextAutoCheck = UpdateSchedule.NextSlotAfter(DateTime.Now);
        _log?.Info("Update", $"Automatic re-check armed — next at {_nextAutoCheck:yyyy-MM-dd HH:mm}.");

        _autoCheckTimer = new Timer(_ => AutoCheckTick(isEnabled), null, PollInterval, PollInterval);
    }

    // The next scheduled automatic check, or null when none is armed. Read by the bug
    // report so "why didn't it notice the new build" is answerable from a capture.
    public DateTime? NextAutoCheck => _autoCheckTimer is null ? null : _nextAutoCheck;

    private void AutoCheckTick(Func<bool> isEnabled)
    {
        if (_disposed) return;

        // Slot still rolls forward while the setting is off, so switching it back on
        // resumes the normal cadence instead of firing for every slot that elapsed.
        if (DateTime.Now < _nextAutoCheck) return;
        _nextAutoCheck = UpdateSchedule.NextSlotAfter(DateTime.Now);

        if (!isEnabled()) return;
        _log?.Info("Update", $"Scheduled update check — next at {_nextAutoCheck:yyyy-MM-dd HH:mm}.");
        _ = CheckAsync();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _autoCheckTimer?.Dispose();
        _http.Dispose();
    }
}
