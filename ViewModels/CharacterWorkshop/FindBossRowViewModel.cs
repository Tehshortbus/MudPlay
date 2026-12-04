using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Game.GameData;

namespace MudPlay.ViewModels.CharacterWorkshop;

// One boss monster the Find bosses to add window offers, with its pick box.
public sealed partial class FindBossRowViewModel : ObservableObject
{
    public BossCandidate Candidate { get; }

    [ObservableProperty] private bool _isPicked;

    public FindBossRowViewModel(BossCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        Candidate = candidate;
        RoomsText = BossRoomText.Format(candidate.Rooms);
    }

    public string Name => Candidate.Name;
    public int Number => Candidate.Number;
    public int RegenHours => Candidate.RegenHours;
    public long Exp => Candidate.Exp;
    public string RoomsText { get; }
    public string SummonedBy => Candidate.SummonedBy;
}
