namespace MudPlay.Game.Quests.Crafts;

// A key-making run's state line: the key, what the run is doing this moment
// ("farming white fang, blue fang on a loop through 12 lairs") and, ended, why.
public sealed record KeyCraftStatus(KeyCraftState State, string Key, string Doing, string? Reason)
{
    public static KeyCraftStatus Idle { get; } = new(KeyCraftState.Idle, string.Empty, string.Empty, null);
}
