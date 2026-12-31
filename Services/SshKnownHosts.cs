using MudPlay.Net;

namespace MudPlay.Services;

// The SSH host keys the player has trusted, kept per host and port in the Global
// folder, as OpenSSH's known_hosts keeps them: trust on first use, then the same key
// every time. SshTransport asks Check during the handshake, on SSH.NET's thread,
// while the UI may be trusting another key, so every read and write holds _lock.
public sealed class SshKnownHosts
{
    private sealed record Entry(string Host, int Port, string Algorithm, string Key, string Fingerprint, DateTimeOffset TrustedAt);

    private readonly string _path;
    private readonly LogService? _log;
    private readonly object _lock = new();
    private List<Entry>? _entries;

    public SshKnownHosts(string? path = null, LogService? log = null)
    {
        _path = path ?? AppPaths.SshKnownHostsFile;
        _log = log;
    }

    public int Count
    {
        get { lock (_lock) return Entries().Count; }
    }

    public SshHostKeyVerdict Check(SshHostKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        string blob = Convert.ToBase64String(key.Key);
        lock (_lock)
        {
            List<Entry> forHost = Entries().Where(e => SameHost(e, key)).ToList();
            if (forHost.Count == 0) return SshHostKeyVerdict.Unknown;
            return forHost.Any(e => e.Algorithm == key.Algorithm && e.Key == blob)
                ? SshHostKeyVerdict.Trusted
                : SshHostKeyVerdict.Changed;
        }
    }

    // The fingerprints kept for a host and port, for the warning a changed key shows.
    public IReadOnlyList<string> FingerprintsFor(string host, int port)
    {
        lock (_lock)
            return Entries().Where(e => SameHost(e, host, port)).Select(e => $"{e.Algorithm} {e.Fingerprint}").ToList();
    }

    // Keeps the key as the one this host and port prove themselves with. A trusted
    // changed key replaces the ones kept before, so the old key no longer passes.
    public void Trust(SshHostKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        lock (_lock)
        {
            List<Entry> entries = Entries().Where(e => !SameHost(e, key)).ToList();
            bool replaced = entries.Count != Entries().Count;
            entries.Add(new Entry(key.Host.Trim(), key.Port, key.Algorithm, Convert.ToBase64String(key.Key), key.Fingerprint, DateTimeOffset.UtcNow));
            _entries = entries;
            _log?.Info("SSH", $"Host key for {key.Host}:{key.Port} {(replaced ? "replaced with" : "trusted:")} {key.Algorithm} {key.Fingerprint}");
            // Kept for this session when the file can't be written; the next start
            // asks again, which is the safe way to lose it.
            try { JsonStore.Save(_path, entries); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log?.Warn("SSH", $"Trusted host keys not saved ({ex.Message}); {key.Host}:{key.Port} is asked about again next start.");
            }
        }
    }

    private static bool SameHost(Entry e, SshHostKey key) => SameHost(e, key.Host, key.Port);

    private static bool SameHost(Entry e, string host, int port) =>
        e.Port == port && string.Equals(e.Host, host.Trim(), StringComparison.OrdinalIgnoreCase);

    // A file that can't be read keeps nothing for this session: every host is asked
    // about again, never let through on a key nobody checked.
    private List<Entry> Entries()
    {
        if (_entries is not null) return _entries;
        try
        {
            _entries = JsonStore.Load<List<Entry>>(_path)?
                .Where(e => !string.IsNullOrWhiteSpace(e.Host) && !string.IsNullOrEmpty(e.Key)).ToList() ?? [];
        }
        catch (InvalidDataException ex)
        {
            _log?.Warn("SSH", $"Trusted host keys not read ({ex.Message}); every SSH board is asked about again.");
            _entries = [];
        }
        return _entries;
    }
}
