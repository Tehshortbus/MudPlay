namespace MudPlay.Game.Remote;

// A remote command another player sent us that needs a per-player permission, as
// RemoteCommandManager settled it: Ran when the handler was called, else refused,
// with the reason when the manager gave one.
public readonly record struct RemoteCommandHeard(
    string Sender, string Command, IReadOnlyList<string> Args, RemoteChannel Channel, bool Ran, string? Why);
