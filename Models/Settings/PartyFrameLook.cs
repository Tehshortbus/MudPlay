namespace MudPlay.Models.Settings;

// How the Party & Healing window draws its frames, edited in Settings → Display: the
// font and size, each bar's colour, the marker lines, and the text over the bars.
// Install-wide (Global tier) so one look applies to every character. Delta only: a
// null field draws the default below.
public sealed class PartyFrameLook
{
    public const string DefaultFontFamily = "avares://MudPlay/Assets/Fonts/IBMPlexSans-Regular.ttf#IBM Plex Sans";
    public const double DefaultFontSize = 11;

    public const string DefaultHpHealthyColor = "#3FA34D";
    public const string DefaultHpBelowMinorColor = "#C9952E";
    public const string DefaultHpBelowMajorColor = "#C23B3B";
    public const string DefaultManaColor = "#2F7FC9";
    public const string DefaultKaiColor = "#8A5CD1";
    public const string DefaultTrackColor = "#1C2026";
    public const string DefaultDamageColor = "#F0E6D2";

    public const string DefaultWaitLineColor = "#5FC8E8";
    public const string DefaultMinorLineColor = "#F2D16B";
    public const string DefaultMajorLineColor = "#F08A3C";
    public const string DefaultEmergencyLineColor = "#FF4D4D";

    public const string DefaultNameColor = "#FFFFFF";
    public const string DefaultClassColor = "#D5D9E0";
    public const string DefaultNumbersColor = "#FFFFFF";
    public const string DefaultDamageNumberColor = "#FF8A80";
    public const string DefaultOutlineColor = "#000000";

    public string? FontFamily { get; set; }
    public double? FontSize { get; set; }

    // "#RRGGBB" each.
    public string? HpHealthyColor { get; set; }
    public string? HpBelowMinorColor { get; set; }
    public string? HpBelowMajorColor { get; set; }
    public string? ManaColor { get; set; }
    public string? KaiColor { get; set; }
    public string? TrackColor { get; set; }
    public string? DamageColor { get; set; }
    public string? WaitLineColor { get; set; }
    public string? MinorLineColor { get; set; }
    public string? MajorLineColor { get; set; }
    public string? EmergencyLineColor { get; set; }
    public string? NameColor { get; set; }
    public string? ClassColor { get; set; }
    public string? NumbersColor { get; set; }
    public string? DamageNumberColor { get; set; }
    public string? OutlineColor { get; set; }
}
