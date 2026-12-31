namespace MudPlay.Services;

// What SshKnownHosts makes of the key a server presented.
public enum SshHostKeyVerdict
{
    // No key is kept for this host and port: the first connection, asked about.
    Unknown,
    // The key is one the player trusted for this host and port.
    Trusted,
    // A key is kept for this host and port, and this isn't it: the server's key was
    // replaced, or someone stands between the client and the server.
    Changed,
}
