namespace MudPlay.Net;

// The key a server proved itself with during an SSH handshake. Key is the key's
// wire blob, compared byte for byte; Fingerprint is the OpenSSH form shown to the
// player ("SHA256:" and the unpadded base64 of its SHA-256).
public sealed record SshHostKey(string Host, int Port, string Algorithm, byte[] Key, string Fingerprint);
