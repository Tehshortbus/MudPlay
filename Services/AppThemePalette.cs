using System.Globalization;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace MudPlay.Services;

// The colours of MudPlay's own windows under each theme, and the recolouring of the
// application palette (Themes/Palette.axaml) to them.
//
// The palette's brushes are recoloured in place rather than replaced: every window
// takes them by StaticResource, which hands out the brush itself, so a window open
// at the switch repaints with the new colour without being rebuilt. Fluent's own
// controls (text boxes, menus, grids, scroll bars) follow the theme variant instead.
// The terminal, the backscroll and the map draw their own colours and are untouched.
public static class AppThemePalette
{
    // One palette colour the user can set: its token (the key Themes/Palette.axaml
    // gives it, less "Color" / "Brush") and the name Settings shows for it.
    public sealed record Token(string Name, string Label);

    public static readonly IReadOnlyList<Token> Tokens =
    [
        new("ChromeBg", "Window background"),
        new("ChromeBgElev", "Raised panels"),
        new("ChromeBgSunken", "Sunken panels"),
        new("ChromeBgHover", "Hover"),
        new("ChromeBorder", "Borders"),
        new("ChromeBorderSoft", "Soft borders"),
        new("ChromeFg", "Text"),
        new("ChromeFgSec", "Secondary text"),
        new("ChromeFgMuted", "Muted text"),
        new("AccentAmber", "Amber accent"),
        new("AccentCyan", "Cyan accent"),
        new("AccentRed", "Red accent"),
        new("AccentYellow", "Yellow accent"),
        new("AccentGreen", "Green accent"),
        new("AccentMagenta", "Magenta accent"),
        new("AccentViolet", "Violet accent"),
    ];

    // The Light theme. Not white on white: the window is a cool mid-light grey,
    // raised panels (sidebars, cards, toolbars) a step lighter and sunken wells a
    // step darker, with borders dark enough to see, so the layers read as they do
    // in Dark. Each accent is darker than its Dark twin so text in it reads on a
    // pale panel, and dark text on an accent fill (an active chip) too.
    private static readonly Dictionary<string, Color> s_light = new()
    {
        ["ChromeBg"]         = Color.FromRgb(0xDF, 0xE3, 0xE8),
        ["ChromeBgElev"]     = Color.FromRgb(0xF1, 0xF3, 0xF6),
        ["ChromeBgSunken"]   = Color.FromRgb(0xD2, 0xD7, 0xDD),
        ["ChromeBgHover"]    = Color.FromRgb(0xC6, 0xCD, 0xD5),
        ["ChromeBorder"]     = Color.FromRgb(0x9A, 0xA3, 0xAD),
        ["ChromeBorderSoft"] = Color.FromRgb(0xB8, 0xC0, 0xC8),
        ["ChromeFg"]         = Color.FromRgb(0x17, 0x1B, 0x21),
        ["ChromeFgSec"]      = Color.FromRgb(0x38, 0x41, 0x4B),
        ["ChromeFgMuted"]    = Color.FromRgb(0x5A, 0x64, 0x6F),
        ["AccentAmber"]      = Color.FromRgb(0x9C, 0x62, 0x05),
        ["AccentCyan"]       = Color.FromRgb(0x14, 0x63, 0x91),
        ["AccentRed"]        = Color.FromRgb(0xB3, 0x2D, 0x2D),
        ["AccentYellow"]     = Color.FromRgb(0x80, 0x5E, 0x00),
        ["AccentGreen"]      = Color.FromRgb(0x2F, 0x6E, 0x26),
        ["AccentMagenta"]    = Color.FromRgb(0x8A, 0x33, 0x8A),
        ["AccentViolet"]     = Color.FromRgb(0x58, 0x3D, 0xAE),
    };

    // The washes drawn behind an active or flagged item: their accent at about 18%.
    private static readonly (string Soft, string Of)[] s_soft =
    [
        ("AccentAmberSoft", "AccentAmber"),
        ("AccentCyanSoft", "AccentCyan"),
        ("AccentRedSoft", "AccentRed"),
    ];
    private const byte SoftAlpha = 0x2E;

    // The Program Log's severity brushes, each the colour of one token.
    private static readonly (string Brush, string Of)[] s_severity =
    [
        ("SeverityDebugBrush", "ChromeFgMuted"),
        ("SeverityInfoBrush", "AccentCyan"),
        ("SeverityWarnBrush", "AccentYellow"),
        ("SeverityErrorBrush", "AccentRed"),
        ("SeverityCombatBrush", "AccentMagenta"),
    ];

    // The theme a saved name stands for. Null, empty or a name this build doesn't
    // know is Dark.
    public static AppTheme Parse(string? name) =>
        Enum.TryParse(name, ignoreCase: true, out AppTheme theme) && Enum.IsDefined(theme) ? theme : AppTheme.Dark;

    // The Dark theme is the palette as Themes/Palette.axaml defines it, read before
    // anything recolours it, so the file stays the one place its colours are written.
    public static Dictionary<string, Color> ReadColors(IResourceNode resources)
    {
        ArgumentNullException.ThrowIfNull(resources);
        Dictionary<string, Color> colors = new();
        foreach (Token token in Tokens)
            if (resources.TryGetResource(token.Name + "Color", null, out object? value) && value is Color color)
                colors[token.Name] = color;
        return colors;
    }

    public static IReadOnlyDictionary<string, Color> Light => s_light;

    // The colours a theme draws. Custom is the user's own, with Dark's for any token
    // they have no colour for (or one that isn't a colour).
    public static Dictionary<string, Color> ColorsOf(AppTheme theme, IReadOnlyDictionary<string, Color> dark,
        IReadOnlyDictionary<string, string>? custom)
    {
        ArgumentNullException.ThrowIfNull(dark);
        Dictionary<string, Color> colors = new(theme == AppTheme.Light ? s_light : dark);
        if (theme == AppTheme.Custom && custom is not null)
            foreach ((string token, string hex) in custom)
                if (colors.ContainsKey(token) && TryParseHex(hex, out Color color))
                    colors[token] = color;
        return colors;
    }

    // Which variant Fluent's own controls take: Light when the window background is
    // pale, Dark otherwise. For the built-in themes that is their own name; for
    // Custom it follows the background the user picked.
    public static ThemeVariant VariantOf(IReadOnlyDictionary<string, Color> colors)
    {
        ArgumentNullException.ThrowIfNull(colors);
        if (!colors.TryGetValue("ChromeBg", out Color bg)) return ThemeVariant.Dark;
        double luminance = (0.2126 * bg.R + 0.7152 * bg.G + 0.0722 * bg.B) / 255.0;
        return luminance > 0.5 ? ThemeVariant.Light : ThemeVariant.Dark;
    }

    // Recolour the palette in resources to colors: each token's brush in place, its
    // Color resource, the soft washes and the severity brushes.
    public static void Apply(IResourceDictionary resources, IReadOnlyDictionary<string, Color> colors)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(colors);
        foreach ((string token, Color color) in colors) SetColor(resources, token, color);
        foreach ((string soft, string of) in s_soft)
            if (colors.TryGetValue(of, out Color c))
                SetColor(resources, soft, Color.FromArgb(SoftAlpha, c.R, c.G, c.B));
        foreach ((string brushKey, string of) in s_severity)
            if (colors.TryGetValue(of, out Color c)
                && resources.TryGetResource(brushKey, null, out object? b) && b is SolidColorBrush brush)
                brush.Color = c;
    }

    private static void SetColor(IResourceDictionary resources, string token, Color color)
    {
        if (resources.TryGetResource(token + "Brush", null, out object? b) && b is SolidColorBrush brush)
            brush.Color = color;
        // A Color resource is a value, so it can't be recoloured in place: the new
        // one shadows the file's and is what a window opened from now on reads.
        resources[token + "Color"] = color;
    }

    public static bool TryParseHex(string? hex, out Color color)
    {
        color = default;
        if (hex is not { Length: 7 } || hex[0] != '#'
            || !uint.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
            return false;
        color = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        return true;
    }

    public static string ToHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
}
