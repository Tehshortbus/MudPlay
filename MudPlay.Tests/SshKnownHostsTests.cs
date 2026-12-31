using System;
using System.IO;
using MudPlay.Net;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// The trusted SSH host keys, on a real file in a scratch folder: trust on first use,
// a replaced key is never let through on its own, and what's trusted survives a restart.
public sealed class SshKnownHostsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"mudplay-known-hosts-{Guid.NewGuid():N}");
    private string FilePath => Path.Combine(_dir, "ssh-known-hosts.json");

    public SshKnownHostsTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static SshHostKey Key(string host, int port, byte fill) =>
        new(host, port, "ssh-ed25519", [fill, fill, fill], $"SHA256:fp{fill}");

    [Fact]
    public void AHostNeverSeen_IsUnknown_AndTrustedOnceKept()
    {
        SshKnownHosts known = new(FilePath);
        SshHostKey key = Key("bbs.example", 22, 1);

        Assert.Equal(SshHostKeyVerdict.Unknown, known.Check(key));
        known.Trust(key);
        Assert.Equal(SshHostKeyVerdict.Trusted, known.Check(key));
        // The host is matched without regard to case, as DNS names are.
        Assert.Equal(SshHostKeyVerdict.Trusted, known.Check(key with { Host = "BBS.Example" }));
    }

    // Another key for a host that has one kept is the warning case; another port on
    // the same host is another server and asked about on its own.
    [Fact]
    public void ADifferentKey_IsChanged_AnotherPortIsUnknown()
    {
        SshKnownHosts known = new(FilePath);
        known.Trust(Key("bbs.example", 22, 1));

        Assert.Equal(SshHostKeyVerdict.Changed, known.Check(Key("bbs.example", 22, 2)));
        Assert.Equal(SshHostKeyVerdict.Unknown, known.Check(Key("bbs.example", 2222, 1)));
        Assert.Equal(["ssh-ed25519 SHA256:fp1"], known.FingerprintsFor("bbs.example", 22));
    }

    // Trusting a changed key replaces the old one: the old key no longer passes, so a
    // server that goes back to it is asked about again.
    [Fact]
    public void TrustingAChangedKey_ReplacesTheOldOne()
    {
        SshKnownHosts known = new(FilePath);
        known.Trust(Key("bbs.example", 22, 1));
        known.Trust(Key("bbs.example", 22, 2));

        Assert.Equal(SshHostKeyVerdict.Trusted, known.Check(Key("bbs.example", 22, 2)));
        Assert.Equal(SshHostKeyVerdict.Changed, known.Check(Key("bbs.example", 22, 1)));
        Assert.Equal(1, known.Count);
    }

    [Fact]
    public void TrustedKeys_SurviveARestart()
    {
        new SshKnownHosts(FilePath).Trust(Key("bbs.example", 22, 1));

        SshKnownHosts reopened = new(FilePath);
        Assert.Equal(SshHostKeyVerdict.Trusted, reopened.Check(Key("bbs.example", 22, 1)));
    }

    // A broken file trusts nothing, so every board is asked about again rather than
    // let through on a key nobody checked.
    [Fact]
    public void AnUnreadableFile_TrustsNothing()
    {
        File.WriteAllText(FilePath, "{ not json");
        SshKnownHosts known = new(FilePath);

        Assert.Equal(SshHostKeyVerdict.Unknown, known.Check(Key("bbs.example", 22, 1)));
    }
}
