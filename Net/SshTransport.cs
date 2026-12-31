using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace MudPlay.Net;

// A board reached over SSH: an interactive shell channel with a pty, whose bytes are
// the board's screen exactly as a Telnet link's display bytes are, with no protocol
// layer to strip. The pty carries what Telnet negotiates: the terminal type when the
// channel opens, the window size through the channel's window-change request.
//
// The server's host key is checked by the trust callback before anything is sent;
// a key it refuses ends the handshake, and RefusedHostKey holds it so the caller can
// put it to the player and connect again once it is trusted. A login the server or
// the key file turns away leaves LoginRefused saying why, since trying again with
// the same secret only repeats it (and can lock the account).
public sealed class SshTransport : IBbsTransport
{
    private readonly SshLogin _login;
    private readonly Func<SshHostKey, bool> _trusts;
    private SshClient? _client;
    private ShellStream? _shell;
    private PrivateKeyFile? _keyFile;
    private CancellationTokenSource? _cts;
    private Task? _readLoop;
    private Timer? _watchdog;
    private string _host = string.Empty;
    private int _port;
    private volatile bool _closing;
    private volatile string? _linkError;
    private int _ended;

    // One write at a time, for the same reason as TelnetClient's: the engines' sends
    // are fire-and-forget, and two writes racing would interleave on the channel.
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public SshTransport(SshLogin login, Func<SshHostKey, bool> trusts)
    {
        _login = login ?? throw new ArgumentNullException(nameof(login));
        _trusts = trusts ?? throw new ArgumentNullException(nameof(trusts));
    }

    public string Kind => "SSH";

    // The pty's terminal type and size, sent when the shell channel opens.
    public string TerminalType { get; set; } = "ansi-bbs";
    public int Cols { get; set; } = 80;
    public int Rows { get; set; } = 25;

    // Sets the keepalive interval and the unanswered-input cap (WentUnanswered).
    public int NoResponseTimeoutSeconds { get; set; }

    public SshHostKey? RefusedHostKey { get; private set; }
    public string? LoginRefused { get; private set; }

    private long _lastDataTicks = DateTimeOffset.MinValue.UtcTicks;
    public DateTimeOffset LastDataReceived => new(Interlocked.Read(ref _lastDataTicks), TimeSpan.Zero);

    private long _lastInputSentTicks = DateTimeOffset.MinValue.UtcTicks;
    public DateTimeOffset LastInputSent => new(Interlocked.Read(ref _lastInputSentTicks), TimeSpan.Zero);

    public string? EndedBecause { get; private set; }

    public bool GmcpEnabled => false;

    public event Action<ReadOnlyMemory<byte>>? DataReceived;
    public event Action? Connected;
    public event Action? Disconnected;
    public event Action<string>? Log;

    // Never raised: an SSH channel has no Telnet options to carry GMCP on.
    public event Action<GmcpMessage>? GmcpReceived { add { } remove { } }
    public event Action<bool>? GmcpNegotiated { add { } remove { } }

    public async Task ConnectAsync(string host, int port, CancellationToken ct = default)
    {
        _host = host;
        _port = port;
        ConnectionInfo info = new(host, port, _login.Username, AuthenticationMethods());
        _client = new SshClient(info) { KeepAliveInterval = TimeSpan.FromSeconds(KeepAliveSeconds(NoResponseTimeoutSeconds)) };
        _client.HostKeyReceived += OnHostKeyReceived;
        _client.ErrorOccurred += (_, e) =>
        {
            _linkError = e.Exception.Message;
            Log?.Invoke($"SSH error: {e.Exception.Message}");
        };

        try
        {
            await _client.ConnectAsync(ct).ConfigureAwait(false);
        }
        catch (SshAuthenticationException ex)
        {
            LoginRefused = $"the server refused the login for {_login.Username} ({ex.Message})";
            throw;
        }
        Log?.Invoke($"SSH: connected to {host}:{port} — server {info.ServerVersion}; key exchange {info.CurrentKeyExchangeAlgorithm}, "
                    + $"host key {info.CurrentHostKeyAlgorithm}, cipher {info.CurrentServerEncryption}, "
                    + $"signed in as {_login.Username}");

        _shell = _client.CreateShellStream(TerminalType, (uint)Cols, (uint)Rows, 0, 0, 16 * 1024);
        Log?.Invoke($"SSH: shell opened, terminal {TerminalType} {Cols}x{Rows}");
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _readLoop = Task.Run(() => ReadLoopAsync(_shell, _cts.Token));
        _watchdog = new Timer(_ => CheckUnanswered(), null, WatchdogPeriod, WatchdogPeriod);
        Connected?.Invoke();
    }

    // Key first, then the password, both as a plain password and as the answer to a
    // keyboard-interactive prompt (how many servers ask for one). A key file that
    // can't be read is the login's problem, said as such, not a network failure.
    private AuthenticationMethod[] AuthenticationMethods()
    {
        List<AuthenticationMethod> methods = [];
        if (!string.IsNullOrWhiteSpace(_login.KeyFile))
        {
            try
            {
                _keyFile = new PrivateKeyFile(_login.KeyFile, string.IsNullOrEmpty(_login.KeyPassphrase) ? null : _login.KeyPassphrase);
            }
            catch (SshPassPhraseNullOrEmptyException)
            {
                throw Refused($"the key file {_login.KeyFile} is encrypted and no passphrase is saved for it");
            }
            catch (Exception ex) when (ex is SshException or IOException or UnauthorizedAccessException)
            {
                throw Refused($"the key file {_login.KeyFile} can't be used ({ex.Message}; a wrong passphrase reads as check bytes that don't match)");
            }
            methods.Add(new PrivateKeyAuthenticationMethod(_login.Username, _keyFile));
        }
        if (!string.IsNullOrEmpty(_login.Password))
        {
            methods.Add(new PasswordAuthenticationMethod(_login.Username, _login.Password));
            KeyboardInteractiveAuthenticationMethod prompts = new(_login.Username);
            prompts.AuthenticationPrompt += (_, e) =>
            {
                foreach (AuthenticationPrompt prompt in e.Prompts) prompt.Response = _login.Password;
            };
            methods.Add(prompts);
        }
        if (methods.Count == 0) methods.Add(new NoneAuthenticationMethod(_login.Username));
        return methods.ToArray();
    }

    private InvalidOperationException Refused(string why)
    {
        LoginRefused = why;
        return new InvalidOperationException(why);
    }

    // Raised on the handshake's thread, before any secret is sent.
    private void OnHostKeyReceived(object? sender, HostKeyEventArgs e)
    {
        SshHostKey key = new(_host, _port, e.HostKeyName, e.HostKey, "SHA256:" + e.FingerPrintSHA256);
        e.CanTrust = _trusts(key);
        if (!e.CanTrust) RefusedHostKey = key;
        Log?.Invoke($"SSH: {_host}:{_port} host key {key.Algorithm} {key.Fingerprint} — {(e.CanTrust ? "trusted" : "not trusted, not connecting")}");
    }

    public async Task SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default)
    {
        if (_shell is null) return;
        await _sendLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_shell is not { } shell || _closing) return;
            Interlocked.Exchange(ref _lastInputSentTicks, DateTimeOffset.UtcNow.UtcTicks);
            await shell.WriteAsync(data, ct).ConfigureAwait(false);
            // The shell stream holds a write until it is flushed.
            await shell.FlushAsync(ct).ConfigureAwait(false);
        }
        // Said as a socket's would be, so the senders' guards (which take an
        // IOException as the link going) hold for SSH too.
        catch (SshException ex)
        {
            throw new IOException(ex.Message, ex);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public Task SendTextAsync(string text, CancellationToken ct = default)
        => SendAsync(Encoding.Latin1.GetBytes(text), ct);

    public Task SendGmcpAsync(string package, object payload, CancellationToken ct = default) => Task.CompletedTask;

    // The channel's window-change request: the pty's size, as NAWS is Telnet's.
    public Task SendWindowSizeAsync(int cols, int rows, CancellationToken ct = default)
    {
        Cols = cols;
        Rows = rows;
        if (_shell is not { } shell || _closing) return Task.CompletedTask;
        try
        {
            shell.ChangeWindowSize((uint)cols, (uint)rows, 0, 0);
            Log?.Invoke($"SSH: window size {cols}x{rows}");
        }
        catch (Exception ex) when (ex is SshException or ObjectDisposedException or InvalidOperationException)
        {
            Log?.Invoke($"SSH window size not sent: {ex.Message}");
        }
        return Task.CompletedTask;
    }

    public async Task DisconnectAsync()
    {
        _closing = true;
        _watchdog?.Dispose();
        try { _cts?.Cancel(); } catch (ObjectDisposedException) { /* already disposed by an earlier close */ }
        // Closing the channel is what ends the read: the shell stream's read waits on
        // the channel, not on the token.
        try { _shell?.Dispose(); } catch (Exception ex) when (ex is SshException or ObjectDisposedException or IOException) { /* the link is already gone */ }
        try { if (_client?.IsConnected == true) _client.Disconnect(); }
        catch (Exception ex) when (ex is SshException or ObjectDisposedException or SocketException or IOException) { /* the link is already gone */ }
        if (_readLoop is not null)
        {
            try { await _readLoop.ConfigureAwait(false); }
            catch (Exception ex) when (ex is IOException or SshException or ObjectDisposedException) { /* reported by the loop itself */ }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync().ConfigureAwait(false);
        _client?.Dispose();
        _keyFile?.Dispose();
        _cts?.Dispose();
        _sendLock.Dispose();
    }

    private async Task ReadLoopAsync(ShellStream shell, CancellationToken ct)
    {
        var buf = new byte[16 * 1024];
        try
        {
            while (!ct.IsCancellationRequested)
            {
                int n = await shell.ReadAsync(buf.AsMemory(), ct).ConfigureAwait(false);
                if (n == 0)
                {
                    EndedBecause ??= _closing ? IBbsTransport.ClosedByClient : _linkError ?? IBbsTransport.ServerClosed;
                    break;
                }
                Interlocked.Exchange(ref _lastDataTicks, DateTimeOffset.UtcNow.UtcTicks);
                DataReceived?.Invoke(new ReadOnlyMemory<byte>(buf, 0, n));
            }
        }
        catch (OperationCanceledException) { EndedBecause ??= IBbsTransport.ClosedByClient; }
        catch (Exception ex) when (ex is IOException or SshException or ObjectDisposedException or SocketException)
        {
            EndedBecause ??= _closing ? IBbsTransport.ClosedByClient : ex.Message;
        }
        finally
        {
            EndLink();
        }
    }

    private void EndLink()
    {
        if (Interlocked.Exchange(ref _ended, 1) != 0) return;
        _watchdog?.Dispose();
        Disconnected?.Invoke();
    }

    // ----- A link that died without closing ------------------------------------

    private static readonly TimeSpan WatchdogPeriod = TimeSpan.FromSeconds(5);

    // The system's TCP timers can't be set on SSH.NET's socket, and a vanished server
    // would take the kernel's ~13 minutes of retransmits to report. The game answers
    // every command it receives, with a prompt at the least, so input that has gone
    // unanswered for the cap a Telnet link uses (the idle window + 30 s, else 60 s)
    // is a dead link. A link that is only quiet is never ended by this.
    internal static bool WentUnanswered(DateTimeOffset lastInputSent, DateTimeOffset lastDataReceived, int idleSeconds, DateTimeOffset now)
    {
        if (lastInputSent == DateTimeOffset.MinValue || lastInputSent <= lastDataReceived) return false;
        return now - lastInputSent >= TimeSpan.FromMilliseconds(TelnetClient.DeadConnectionCapMs(idleSeconds));
    }

    private void CheckUnanswered()
    {
        if (_closing || Volatile.Read(ref _ended) != 0 || !WentUnanswered(LastInputSent, LastDataReceived, NoResponseTimeoutSeconds, DateTimeOffset.UtcNow)) return;
        // Once: the timer can tick again before the read loop has noticed the close.
        _watchdog?.Dispose();
        int seconds = (int)(DateTimeOffset.UtcNow - LastInputSent).TotalSeconds;
        _linkError = $"nothing came back for {seconds}s after input was sent";
        Log?.Invoke($"SSH: {_linkError} — closing the link");
        EndedBecause ??= _linkError;
        // The read is stuck on a channel that will never answer; closing it ends the loop.
        try { _shell?.Dispose(); } catch (Exception ex) when (ex is SshException or ObjectDisposedException or IOException) { /* gone already */ }
        try { _client?.Disconnect(); } catch (Exception ex) when (ex is SshException or ObjectDisposedException or SocketException or IOException) { /* gone already */ }
    }

    // SSH.NET's keepalive is a message the server doesn't answer: it keeps a quiet
    // link open through routers and gateways, and a write to a dead socket errors.
    internal static int KeepAliveSeconds(int idleSeconds) => idleSeconds > 0 ? Math.Clamp(idleSeconds, 5, 300) : 30;
}
