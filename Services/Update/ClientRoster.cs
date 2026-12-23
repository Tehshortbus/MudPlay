using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MudPlay.Services.Update;

// The clients running on this machine, so an update closes them all and opens them
// again (user, 2026-12-23). Each client keeps a file under the app folder's Clients/
// while it is up, naming its process and the folder it runs from. An update asks the
// other clients in its own folder to stand down, since they run the program it
// replaces and a source build's rebuild can't write the folder one of them holds. It
// waits for them to exit, then leaves the sessions they report for the build started
// after the update, which opens each again. A client in another folder runs another
// copy of MudPlay, which the update leaves alone.
public sealed class ClientRoster
{
    private const string ClientSuffix = ".client";
    private const string CloseSuffix = ".close";
    private const string ReopenSuffix = ".reopen";
    private const string ReopenList = "reopen.list";

    // Long enough for a client to answer a question about an unsaved profile.
    public static readonly TimeSpan StandDownTimeout = TimeSpan.FromSeconds(60);
    // A source rebuild can take minutes before the new build starts and reads the list.
    public static readonly TimeSpan ReopenFreshness = TimeSpan.FromMinutes(30);

    private readonly string _folder;
    private readonly LogService? _log;
    private string? _registered;

    public ClientRoster(string folder, LogService? log = null)
    {
        _folder = folder;
        _log = log;
    }

    public static string DefaultFolder => Path.Combine(AppPaths.DataRoot, "Clients");

    // The folder this client runs from, as the roster compares it.
    public static string ThisInstall => NormalizeFolder(AppContext.BaseDirectory);

    public readonly record struct Peer(int Pid, DateTime Started);

    // Puts this client on the roster until the process exits.
    public void Register(int pid, DateTime started, string install)
    {
        try
        {
            Directory.CreateDirectory(_folder);
            string path = Path.Combine(_folder, pid.ToString(CultureInfo.InvariantCulture) + ClientSuffix);
            File.WriteAllText(path, string.Join('\n',
                started.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture), NormalizeFolder(install)));
            _registered = path;
            AppDomain.CurrentDomain.ProcessExit += (_, _) => Unregister(pid);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log?.Warn("Update", $"couldn't put this client on the roster ({ex.Message}); an update won't reopen it");
        }
    }

    public void Unregister(int pid)
    {
        if (Interlocked.Exchange(ref _registered, null) is not { } path) return;
        TryDelete(path);
        TryDelete(Path.Combine(_folder, pid.ToString(CultureInfo.InvariantCulture) + CloseSuffix));
    }

    // The other clients up and running from install. An entry whose process is gone is
    // a client that didn't exit in order, and is taken off.
    public IReadOnlyList<Peer> Others(int pid, string install)
    {
        string wanted = NormalizeFolder(install);
        List<Peer> peers = [];
        if (!Directory.Exists(_folder)) return peers;
        foreach (string path in Directory.EnumerateFiles(_folder, "*" + ClientSuffix))
        {
            if (!int.TryParse(Path.GetFileNameWithoutExtension(path), NumberStyles.None, CultureInfo.InvariantCulture, out int other)
                || other == pid)
                continue;
            string[] lines;
            try { lines = File.ReadAllLines(path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
            if (lines.Length < 2
                || !DateTime.TryParse(lines[0], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime started))
                continue;
            if (!SessionMarker.IsRunning(other, started))
            {
                TryDelete(path);
                continue;
            }
            if (string.Equals(lines[1], wanted, FolderComparison)) peers.Add(new Peer(other, started));
        }
        return peers;
    }

    // Whether an update asked this client to stand down.
    public bool CloseRequested(int pid) =>
        File.Exists(Path.Combine(_folder, pid.ToString(CultureInfo.InvariantCulture) + CloseSuffix));

    // This client stood down for another's update: what to open it again with.
    public void AnswerClose(int pid, UpdateRelaunch relaunch)
    {
        string id = pid.ToString(CultureInfo.InvariantCulture);
        try
        {
            File.WriteAllText(Path.Combine(_folder, id + ReopenSuffix), Line(relaunch));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log?.Warn("Update", $"couldn't leave this client's session for the update to reopen: {ex.Message}");
        }
        TryDelete(Path.Combine(_folder, id + CloseSuffix));
    }

    // Asks the other clients running from install to stand down, waits for them to exit,
    // and leaves their sessions for the next build to reopen. Returns how many closed;
    // one still up at the timeout is left running, and isn't reopened.
    public async Task<int> CloseOthersAsync(int pid, string install, TimeSpan timeout, CancellationToken ct)
    {
        IReadOnlyList<Peer> peers = Others(pid, install);
        if (peers.Count == 0) return 0;
        _log?.Info("Update", $"asking {peers.Count} other client(s) to close for the update");
        foreach (Peer peer in peers)
        {
            try { File.WriteAllText(Path.Combine(_folder, peer.Pid.ToString(CultureInfo.InvariantCulture) + CloseSuffix), ""); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log?.Warn("Update", $"couldn't ask client {peer.Pid} to close: {ex.Message}");
            }
        }

        DateTime until = DateTime.UtcNow + timeout;
        List<Peer> waiting = [.. peers];
        while (waiting.Count > 0 && DateTime.UtcNow < until)
        {
            waiting.RemoveAll(p => !SessionMarker.IsRunning(p.Pid, p.Started));
            if (waiting.Count > 0) await Task.Delay(250, ct).ConfigureAwait(false);
        }

        List<string> reopen = [];
        foreach (Peer peer in peers)
        {
            string id = peer.Pid.ToString(CultureInfo.InvariantCulture);
            string answer = Path.Combine(_folder, id + ReopenSuffix);
            if (waiting.Contains(peer))
            {
                _log?.Warn("Update", $"client {peer.Pid} didn't close in {timeout.TotalSeconds:0}s; it's left running and isn't reopened");
                TryDelete(Path.Combine(_folder, id + CloseSuffix));
                TryDelete(answer);
                continue;
            }
            try
            {
                if (File.Exists(answer)) reopen.Add(File.ReadAllText(answer).Trim('\r', '\n'));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log?.Warn("Update", $"couldn't read client {peer.Pid}'s session: {ex.Message}");
            }
            TryDelete(answer);
            TryDelete(Path.Combine(_folder, id + CloseSuffix));
        }
        if (reopen.Count > 0)
        {
            try { File.WriteAllLines(Path.Combine(_folder, ReopenList), reopen); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log?.Warn("Update", $"couldn't leave the other clients' sessions to reopen: {ex.Message}");
            }
        }
        int closed = peers.Count - waiting.Count;
        _log?.Info("Update", $"{closed} other client(s) closed for the update; {reopen.Count} to reopen on the new build");
        return closed;
    }

    // The sessions an update closed, for this client to open again; taken once, so a
    // second client starting at the same moment doesn't open them twice. A list older
    // than ReopenFreshness belongs to an update that never restarted, and is dropped.
    public IReadOnlyList<UpdateRelaunch> TakeReopenList(int pid, DateTime nowUtc)
    {
        string list = Path.Combine(_folder, ReopenList);
        string taken = list + "." + pid.ToString(CultureInfo.InvariantCulture);
        try
        {
            if (!File.Exists(list)) return [];
            File.Move(list, taken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
        try
        {
            if (nowUtc - File.GetLastWriteTimeUtc(taken) > ReopenFreshness)
            {
                _log?.Info("Update", "a list of clients to reopen was left by an update that never restarted; dropped");
                return [];
            }
            return File.ReadAllLines(taken).Where(l => l.Length > 0).Select(Parse).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log?.Warn("Update", $"couldn't read the clients to reopen: {ex.Message}");
            return [];
        }
        finally
        {
            TryDelete(taken);
        }
    }

    // Starts another copy of this program on a session: one an update closed, or a
    // --profile start's extra profile. Best-effort: a failed start never stops this client.
    public static bool Launch(UpdateRelaunch session, LogService? log)
    {
        if (Environment.ProcessPath is not { Length: > 0 } exe) return false;
        try
        {
            ProcessStartInfo psi = new(exe) { UseShellExecute = false };
            if (session.ProfileToken is { Length: > 0 } token)
            {
                psi.ArgumentList.Add("--profile");
                psi.ArgumentList.Add(token);
                if (session.Reconnect) psi.ArgumentList.Add("--reconnect");
            }
            Process.Start(psi)?.Dispose();
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException or PlatformNotSupportedException)
        {
            log?.Warn("Update", $"couldn't reopen the client on '{session.ProfileToken ?? "no profile"}': {ex.Message}");
            return false;
        }
    }

    // A tab between the token and the flag: a profile or BBS name can hold spaces.
    private static string Line(UpdateRelaunch r) => $"{r.ProfileToken}\t{(r.Reconnect ? "1" : "")}";

    private static UpdateRelaunch Parse(string line)
    {
        string[] parts = line.Split('\t');
        string? token = parts[0].Length > 0 ? parts[0] : null;
        return new UpdateRelaunch(token, token is not null && parts.Length > 1 && parts[1] == "1");
    }

    private static StringComparison FolderComparison =>
        OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    private static string NormalizeFolder(string folder) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* left for the next update to overwrite */ }
    }
}
