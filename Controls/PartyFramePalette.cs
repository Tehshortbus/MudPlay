using Avalonia.Media;
using MudPlay.Models.Settings;

namespace MudPlay.Controls;

// The brushes and font a PartyFrameBar draws with, resolved once from Settings →
// Display's PartyFrameLook (a null field is its default) so every frame shares them.
public sealed class PartyFramePalette
{
    public required Typeface Typeface { get; init; }
    public required double FontSize { get; init; }
    public required IBrush HpHealthy { get; init; }
    public required IBrush HpBelowMinor { get; init; }
    public required IBrush HpBelowMajor { get; init; }
    public required IBrush Mana { get; init; }
    public required IBrush Kai { get; init; }
    public required IBrush Track { get; init; }
    public required IBrush Damage { get; init; }
    public required IBrush WaitLine { get; init; }
    public required IBrush MinorLine { get; init; }
    public required IBrush MajorLine { get; init; }
    public required IBrush EmergencyLine { get; init; }
    public required IBrush Name { get; init; }
    public required IBrush Class { get; init; }
    public required IBrush Numbers { get; init; }
    public required IBrush DamageNumber { get; init; }
    public required IBrush Outline { get; init; }

    public static PartyFramePalette Default { get; } = From(null);

    public static PartyFramePalette From(PartyFrameLook? look) => new()
    {
        Typeface = new Typeface(new FontFamily(look?.FontFamily ?? PartyFrameLook.DefaultFontFamily)),
        FontSize = look?.FontSize ?? PartyFrameLook.DefaultFontSize,
        HpHealthy = Brush(look?.HpHealthyColor, PartyFrameLook.DefaultHpHealthyColor),
        HpBelowMinor = Brush(look?.HpBelowMinorColor, PartyFrameLook.DefaultHpBelowMinorColor),
        HpBelowMajor = Brush(look?.HpBelowMajorColor, PartyFrameLook.DefaultHpBelowMajorColor),
        Mana = Brush(look?.ManaColor, PartyFrameLook.DefaultManaColor),
        Kai = Brush(look?.KaiColor, PartyFrameLook.DefaultKaiColor),
        Track = Brush(look?.TrackColor, PartyFrameLook.DefaultTrackColor),
        Damage = Brush(look?.DamageColor, PartyFrameLook.DefaultDamageColor),
        WaitLine = Brush(look?.WaitLineColor, PartyFrameLook.DefaultWaitLineColor),
        MinorLine = Brush(look?.MinorLineColor, PartyFrameLook.DefaultMinorLineColor),
        MajorLine = Brush(look?.MajorLineColor, PartyFrameLook.DefaultMajorLineColor),
        EmergencyLine = Brush(look?.EmergencyLineColor, PartyFrameLook.DefaultEmergencyLineColor),
        Name = Brush(look?.NameColor, PartyFrameLook.DefaultNameColor),
        Class = Brush(look?.ClassColor, PartyFrameLook.DefaultClassColor),
        Numbers = Brush(look?.NumbersColor, PartyFrameLook.DefaultNumbersColor),
        DamageNumber = Brush(look?.DamageNumberColor, PartyFrameLook.DefaultDamageNumberColor),
        Outline = Brush(look?.OutlineColor, PartyFrameLook.DefaultOutlineColor),
    };

    private static IBrush Brush(string? hex, string fallback) =>
        new SolidColorBrush(hex is not null && Color.TryParse(hex, out Color c) ? c : Color.Parse(fallback)).ToImmutable();
}
