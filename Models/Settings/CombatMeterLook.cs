namespace MudPlay.Models.Settings;

// How the Combat Round Meter draws, edited in Settings → Display: its font and size,
// and the colour of each kind of bar. Install-wide (Global tier) so one look applies
// to every character. Delta only: a null field draws the default below.
public sealed class CombatMeterLook
{
    public const string DefaultSelfColor = "#D4A24C";
    public const string DefaultPartyColor = "#5FB3D9";
    public const string DefaultPlayerColor = "#7AB870";
    public const string DefaultMonsterColor = "#E06060";
    public const string DefaultBossColor = "#E0B040";
    public const string DefaultFontFamily = "avares://MudPlay/Assets/Fonts/IBMPlexSans-Regular.ttf#IBM Plex Sans";
    public const double DefaultFontSize = 11;

    public string? FontFamily { get; set; }
    public double? FontSize { get; set; }

    // "#RRGGBB": you, your party, other players in the room, monsters, and a boss on
    // the Player Workshop boss list.
    public string? SelfColor { get; set; }
    public string? PartyColor { get; set; }
    public string? PlayerColor { get; set; }
    public string? MonsterColor { get; set; }
    public string? BossColor { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsDefault => FontFamily is null && FontSize is null && SelfColor is null && PartyColor is null
        && PlayerColor is null && MonsterColor is null && BossColor is null;
}
