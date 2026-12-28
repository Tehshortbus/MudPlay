using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Game.GameData;
using MudPlay.Game.Map;

namespace MudPlay.ViewModels.DebuffWatchdog;

// One boss in the Debuff Watchdog's picker: the set's record, whether this character has
// changed anything for it (a box ticked or unticked), and whether we stand next to its
// room (shown green, where the cycle can start; yellow otherwise).
public sealed partial class DebuffBossRowViewModel : ObservableObject
{
    public DebuffBossRowViewModel(BossCandidate boss, bool setUp)
    {
        Boss = boss;
        SetUp = setUp;
        List<RoomKey> keys = new();
        foreach (string room in boss.Rooms)
            if (RoomKey.TryParseWire(room, out RoomKey key)) keys.Add(key);
        Rooms = keys;
    }

    public BossCandidate Boss { get; }
    public IReadOnlyList<RoomKey> Rooms { get; }
    public bool SetUp { get; }
    public string Name => Boss.Name;
    public string CountText => SetUp ? "set up" : string.Empty;

    [ObservableProperty] private bool _isNext;
}
