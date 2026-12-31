using System.Threading;
using System.Threading.Tasks;

namespace MudPlay.Net;

// The link to a board, whichever way it is reached: TelnetClient over a TCP socket,
// SshTransport over an SSH shell channel. Everything above it (the terminal, the
// engines, the logon steps, the reconnect policy) only sends and receives the
// display bytes, so it works the same over either.
public interface IBbsTransport : IAsyncDisposable
{
    // Why the read loop ended (EndedBecause), when it wasn't a socket or SSH error.
    const string ServerClosed = "the server closed the connection";
    const string ClosedByClient = "closed by the client";

    // "Telnet" or "SSH": the program log's category and the connect lines name it.
    string Kind { get; }

    // The idle window this link was opened with, which ConnectionLoss judges a
    // silent drop against.
    int NoResponseTimeoutSeconds { get; }

    // DateTimeOffset.MinValue until the first bytes arrive.
    DateTimeOffset LastDataReceived { get; }

    // When game input last went out (SendAsync, not protocol frames).
    DateTimeOffset LastInputSent { get; }

    // Set before Disconnected is raised: ServerClosed, ClosedByClient, or the error.
    string? EndedBecause { get; }

    // Server data (GMCP) rides Telnet's option negotiation, so only a Telnet link
    // ever has it.
    bool GmcpEnabled { get; }

    // Raised on the read loop's thread.
    event Action<ReadOnlyMemory<byte>>? DataReceived;
    event Action? Connected;
    event Action? Disconnected;
    event Action<string>? Log;
    event Action<GmcpMessage>? GmcpReceived;
    event Action<bool>? GmcpNegotiated;

    Task ConnectAsync(string host, int port, CancellationToken ct = default);
    Task SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default);
    Task SendTextAsync(string text, CancellationToken ct = default);
    Task SendGmcpAsync(string package, object payload, CancellationToken ct = default);
    Task SendWindowSizeAsync(int cols, int rows, CancellationToken ct = default);
    Task DisconnectAsync();
}
