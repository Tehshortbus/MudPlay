namespace MudPlay.Game.Map.MpFile;

// A loop MudPlay already has, by the rooms it passes.
public sealed record KnownRoute(string Name, IReadOnlySet<RoomKey> Rooms);
