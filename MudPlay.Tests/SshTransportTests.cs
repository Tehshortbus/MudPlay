using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using MudPlay.Net;
using Xunit;

namespace MudPlay.Tests;

// The SSH transport against a real OpenSSH server, started as the test user on a free
// loopback port with keys made for the run. Its shell stands in for a board: it
// prints the terminal type and size it was given and a few CP437 bytes, echoes each
// line back, answers "size" with the current window size, and hangs up on "quit".
// The tests return at once where sshd or ssh-keygen isn't installed, or sshd won't
// start as an ordinary user.
public sealed class SshTransportTests : IClassFixture<SshTransportTests.Server>
{
    private readonly Server _server;

    public SshTransportTests(Server server) => _server = server;

    // A server key the trust callback turns down ends the handshake before any
    // secret goes out, and the key is kept, fingerprinted as ssh-keygen shows it, for
    // the player to be asked about.
    [Fact]
    public async Task AnUntrustedHostKey_IsRefusedAndKept()
    {
        if (!_server.Up) return;
        SshTransport link = _server.Link(_server.UserKey, trusts: false);

        await Assert.ThrowsAnyAsync<Exception>(() => link.ConnectAsync("127.0.0.1", _server.Port));

        Assert.NotNull(link.RefusedHostKey);
        Assert.Equal("ssh-ed25519", link.RefusedHostKey!.Algorithm);
        Assert.Equal(_server.HostFingerprint, link.RefusedHostKey.Fingerprint);
        Assert.Equal(_server.Port, link.RefusedHostKey.Port);
        Assert.Null(link.LoginRefused);
        await link.DisposeAsync();
    }

    // The board sees the pty the client asked for, its bytes come through untouched
    // (0xFF included, which a Telnet link would read as IAC), input reaches it, a
    // resize reaches it, and its hanging up ends the link as the server's doing.
    [Fact]
    public async Task ATrustedLink_CarriesTheBoardBothWays()
    {
        if (!_server.Up) return;
        SshTransport link = _server.Link(_server.UserKey, trusts: true);
        Received got = new(link);
        TaskCompletionSource ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
        link.Disconnected += () => ended.TrySetResult();

        await link.ConnectAsync("127.0.0.1", _server.Port);

        await got.Until("size=25 80");
        Assert.Contains("TERM=ansi-bbs", got.Text);
        Assert.Contains(new byte[] { 0xB0, 0xB1, 0xB2, 0xDB, 0xFF }, got.Chunks());

        await link.SendTextAsync("hello\r");
        await got.Until("got:hello");
        Assert.True(link.LastInputSent > DateTimeOffset.MinValue);

        await link.SendWindowSizeAsync(100, 40);
        await link.SendTextAsync("size\r");
        await got.Until("size=40 100");

        await link.SendTextAsync("quit\r");
        await ended.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(IBbsTransport.ServerClosed, link.EndedBecause);
        await link.DisposeAsync();
    }

    [Fact]
    public async Task ClosingFromTheClient_EndsTheLinkAsTheClients()
    {
        if (!_server.Up) return;
        SshTransport link = _server.Link(_server.UserKey, trusts: true);
        Received got = new(link);
        int disconnects = 0;
        link.Disconnected += () => disconnects++;

        await link.ConnectAsync("127.0.0.1", _server.Port);
        await got.Until("Welcome");
        await link.DisconnectAsync();

        Assert.Equal(IBbsTransport.ClosedByClient, link.EndedBecause);
        Assert.Equal(1, disconnects);
        await link.DisposeAsync();
        Assert.Equal(1, disconnects);
    }

    // A key the account doesn't hold is the login's fault: LoginRefused says so,
    // which is what keeps the client from redialing a login that can't work.
    [Fact]
    public async Task AKeyTheServerDoesntHold_IsLoginRefused()
    {
        if (!_server.Up) return;
        SshTransport link = _server.Link(_server.StrangerKey, trusts: true);

        await Assert.ThrowsAnyAsync<Exception>(() => link.ConnectAsync("127.0.0.1", _server.Port));

        Assert.NotNull(link.LoginRefused);
        Assert.Null(link.RefusedHostKey);
        await link.DisposeAsync();
    }

    [Fact]
    public async Task AnEncryptedKey_SignsInWithItsPassphrase_AndIsRefusedWithAWrongOne()
    {
        if (!_server.Up) return;
        SshTransport good = _server.Link(_server.PassphraseKey, trusts: true, passphrase: Server.Passphrase);
        Received got = new(good);
        await good.ConnectAsync("127.0.0.1", _server.Port);
        await got.Until("Welcome");
        await good.DisposeAsync();

        SshTransport wrong = _server.Link(_server.PassphraseKey, trusts: true, passphrase: "not it");
        await Assert.ThrowsAnyAsync<Exception>(() => wrong.ConnectAsync("127.0.0.1", _server.Port));
        Assert.Contains(_server.PassphraseKey, wrong.LoginRefused);
        await wrong.DisposeAsync();

        SshTransport none = _server.Link(_server.PassphraseKey, trusts: true);
        await Assert.ThrowsAnyAsync<Exception>(() => none.ConnectAsync("127.0.0.1", _server.Port));
        Assert.Contains("no passphrase", none.LoginRefused);
        await none.DisposeAsync();
    }

    // A link only ever counts as dead once input has gone unanswered past the cap a
    // Telnet link uses: a quiet link, or one answered since, is left alone.
    [Fact]
    public void UnansweredInput_EndsTheLinkOnlyPastTheCap()
    {
        DateTimeOffset sent = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);
        TimeSpan cap = TimeSpan.FromMilliseconds(TelnetClient.DeadConnectionCapMs(20));

        Assert.False(SshTransport.WentUnanswered(DateTimeOffset.MinValue, sent.AddMinutes(-30), 20, sent.AddHours(1)));
        Assert.False(SshTransport.WentUnanswered(sent, sent.AddSeconds(1), 20, sent.AddHours(1)));
        Assert.False(SshTransport.WentUnanswered(sent, sent.AddSeconds(-5), 20, sent + cap - TimeSpan.FromSeconds(1)));
        Assert.True(SshTransport.WentUnanswered(sent, sent.AddSeconds(-5), 20, sent + cap));
        Assert.True(SshTransport.WentUnanswered(sent, sent.AddSeconds(-5), 0,
            sent + TimeSpan.FromMilliseconds(TelnetClient.DeadConnectionCapMs(0))));
    }

    // What the board sent, kept as it arrived on the transport's read thread.
    private sealed class Received
    {
        private readonly object _lock = new();
        private readonly MemoryStream _bytes = new();

        public Received(IBbsTransport link) =>
            link.DataReceived += data => { lock (_lock) _bytes.Write(data.Span); };

        public byte[] Chunks() { lock (_lock) return _bytes.ToArray(); }

        public string Text => Encoding.Latin1.GetString(Chunks());

        public async Task Until(string text)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(10);
            while (!Text.Contains(text, StringComparison.Ordinal))
            {
                Assert.True(DateTime.UtcNow < deadline, $"never saw \"{text}\"; got: {Text}");
                await Task.Delay(20);
            }
        }
    }

    public sealed class Server : IDisposable
    {
        public const string Passphrase = "correct horse";

        private readonly string _dir = Path.Combine(Path.GetTempPath(), $"mudplay-sshd-{Guid.NewGuid():N}");
        private readonly Process? _sshd;

        public bool Up { get; }
        public int Port { get; }
        public string HostFingerprint { get; } = string.Empty;
        public string UserKey => Path.Combine(_dir, "user");
        public string PassphraseKey => Path.Combine(_dir, "user_pp");
        public string StrangerKey => Path.Combine(_dir, "stranger");

        public Server()
        {
            string? sshd = new[] { "/usr/sbin/sshd", "/usr/bin/sshd" }.FirstOrDefault(File.Exists);
            if (sshd is null || OperatingSystem.IsWindows()) return;
            Directory.CreateDirectory(_dir);
            string host = Path.Combine(_dir, "host");
            if (!KeyGen(host, "") || !KeyGen(UserKey, "") || !KeyGen(PassphraseKey, Passphrase) || !KeyGen(StrangerKey, "")) return;
            HostFingerprint = Run("ssh-keygen", "-l", "-E", "sha256", "-f", host + ".pub")?.Split(' ')[1] ?? string.Empty;
            File.WriteAllText(Path.Combine(_dir, "authorized_keys"),
                File.ReadAllText(UserKey + ".pub") + File.ReadAllText(PassphraseKey + ".pub"));

            string board = Path.Combine(_dir, "board.sh");
            File.WriteAllText(board, """
                #!/usr/bin/env bash
                printf '\033[1;33mWelcome\033[0m TERM=%s size=%s\r\n' "$TERM" "$(stty size)"
                printf 'cp437:\xb0\xb1\xb2\xdb\xff\r\n'
                while IFS= read -r line; do
                  line="${line%$'\r'}"
                  case "$line" in
                    size) printf 'size=%s\r\n' "$(stty size)";;
                    quit) printf 'bye\r\n'; exit 0;;
                    *) printf 'got:%s\r\n' "$line";;
                  esac
                done
                """.Replace("\r\n", "\n"));
            File.SetUnixFileMode(board, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

            Port = FreePort();
            string config = Path.Combine(_dir, "sshd_config");
            File.WriteAllText(config, $"""
                Port {Port}
                ListenAddress 127.0.0.1
                HostKey {host}
                PidFile {Path.Combine(_dir, "sshd.pid")}
                AuthorizedKeysFile {Path.Combine(_dir, "authorized_keys")}
                UsePAM no
                StrictModes no
                PasswordAuthentication no
                KbdInteractiveAuthentication no
                PubkeyAuthentication yes
                ForceCommand {board}
                """);
            try
            {
                _sshd = Process.Start(new ProcessStartInfo(sshd, ["-D", "-f", config, "-E", Path.Combine(_dir, "sshd.log")])
                {
                    UseShellExecute = false,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                });
            }
            catch (System.ComponentModel.Win32Exception) { return; }
            Up = _sshd is not null && Listening(Port);
        }

        public SshTransport Link(string keyFile, bool trusts, string? passphrase = null) =>
            new(new SshLogin(Environment.UserName, null, keyFile, passphrase), _ => trusts) { Cols = 80, Rows = 25 };

        private static bool KeyGen(string path, string passphrase) =>
            Run("ssh-keygen", "-q", "-t", "ed25519", "-N", passphrase, "-C", "mudplay-test", "-f", path) is not null;

        private static string? Run(string program, params string[] args)
        {
            try
            {
                using Process? p = Process.Start(new ProcessStartInfo(program, args)
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                });
                if (p is null) return null;
                string output = p.StandardOutput.ReadToEnd();
                p.StandardError.ReadToEnd();
                p.WaitForExit();
                return p.ExitCode == 0 ? output : null;
            }
            catch (System.ComponentModel.Win32Exception) { return null; }
        }

        private static int FreePort()
        {
            TcpListener probe = new(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return port;
        }

        // sshd takes a moment to bind; one that never does (no privilege-separation
        // folder for an ordinary user, say) leaves the tests skipped.
        private bool Listening(int port)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < deadline && _sshd is { HasExited: false })
            {
                try
                {
                    using TcpClient probe = new();
                    probe.Connect(IPAddress.Loopback, port);
                    return true;
                }
                catch (SocketException) { Thread.Sleep(50); }
            }
            return false;
        }

        public void Dispose()
        {
            if (_sshd is { HasExited: false }) _sshd.Kill(entireProcessTree: true);
            _sshd?.Dispose();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
        }
    }
}
