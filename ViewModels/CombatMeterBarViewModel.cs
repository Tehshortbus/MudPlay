using Avalonia.Media;

namespace MudPlay.ViewModels;

// One bar of the Combat Round Meter, or one of its totals lines. BarWidth is the filled
// part's width in pixels; Edge and Fill are the colours Settings → Display gives its kind
// (you, party, other players, monsters, a boss); Tip is what hovering the bar shows: its
// attacks, or the Unknown row's lines.
public sealed record CombatMeterBarViewModel(
    string Name,
    string ValueText,
    string PerRoundText,
    double BarWidth,
    IBrush Edge,
    IBrush Fill,
    bool Bold,
    string? Tip);
