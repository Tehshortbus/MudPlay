using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Game.GameData;
using MudPlay.Game.Map;

namespace MudPlay.ViewModels.DebuffWatchdog;

// One boss in the Debuff Watchdog's picker: the set's record, how many debuffs this
// character has set up for it, and whether we stand next to its room (shown green,
// where the cycle can start; yellow otherwise).
public sealed partial class DebuffBossRowViewModel : ObservableObject
{
    public DebuffBossRowViewModel(BossCandidate boss, int debuffCount)
    {
        Boss = boss;
        DebuffCount = debuffCount;
        List<RoomKey> keys = new();
        foreach (string room in boss.Rooms)
            if (RoomKey.TryParseWire(room, out RoomKey key)) keys.Add(key);
        Rooms = keys;
    }

    public BossCandidate Boss { get; }
    public IReadOnlyList<RoomKey> Rooms { get; }
    public int DebuffCount { get; }
    public string Name => Boss.Name;
    public string CountText => DebuffCount switch
    {
        0 => string.Empty,
        1 => "1 debuff",
        _ => $"{DebuffCount} debuffs",
    };

    [ObservableProperty] private bool _isNext;
}
