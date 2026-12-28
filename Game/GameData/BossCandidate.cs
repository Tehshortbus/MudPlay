namespace MudPlay.Game.GameData;

// A boss monster in the loaded game data: one the boss list doesn't track yet
// (BossCatalog.FindUntracked), or one the Debuff Watchdog lists (DebuffTargets). Rooms are "map/room" strings: where it's placed or
// lairs, else the rooms it's assigned to; empty when only a spell or textblock
// brings it, which SummonedBy then says.
public sealed record BossCandidate(
    int Number,
    string Name,
    int RegenHours,
    long Exp,
    IReadOnlyList<string> Rooms,
    string SummonedBy);
