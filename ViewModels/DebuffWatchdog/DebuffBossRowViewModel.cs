using MudPlay.Game.GameData;

namespace MudPlay.ViewModels.DebuffWatchdog;

// One boss in the Debuff Watchdog's list: the set's record and how many debuffs this
// character has set up for it.
public sealed class DebuffBossRowViewModel
{
    public DebuffBossRowViewModel(BossCandidate boss, int debuffCount)
    {
        Boss = boss;
        DebuffCount = debuffCount;
    }

    public BossCandidate Boss { get; }
    public int DebuffCount { get; }
    public string Name => Boss.Name;
    public string CountText => DebuffCount switch
    {
        0 => string.Empty,
        1 => "1 debuff",
        _ => $"{DebuffCount} debuffs",
    };
}
