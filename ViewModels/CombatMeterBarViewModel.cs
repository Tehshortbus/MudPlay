namespace MudPlay.ViewModels;

// One bar of the Combat Round Meter. BarWidth is the filled part's width in pixels;
// the flags pick the bar's colour (party, other players, monsters, unknown); Tip is
// what hovering the bar shows: its attacks, or the Unknown row's lines.
public sealed record CombatMeterBarViewModel(
    string Name,
    string ValueText,
    string DprText,
    double BarWidth,
    bool IsSelf,
    bool IsParty,
    bool IsPlayer,
    bool IsMonster,
    bool IsUnknown,
    bool IsBoss,
    string? Tip);
