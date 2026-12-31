namespace MudPlay.Net;

// What SshTransport signs in with: the account, and a password, a private key file
// (with its passphrase when the key is encrypted), or both, tried key first. With
// neither, the server is offered no secret at all, which a board's guest gateway can
// accept.
public sealed record SshLogin(string Username, string? Password, string? KeyFile, string? KeyPassphrase);
