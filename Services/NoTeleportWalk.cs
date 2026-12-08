using MudPlay.Game.Map;

namespace MudPlay.Services;

// A walk that takes no teleport (RouteChoicePlanner.WalkWithoutTeleport): the rooms it
// passes, source first, and, when it can't go all the way, the obstacle it stops at.
public sealed record NoTeleportWalk(IReadOnlyList<RoomKey> Path, BlockedRoutePlan? Block)
{
    public int StepCount => Math.Max(0, Path.Count - 1);
}
