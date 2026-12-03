using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// The look of the client's own windows can be Dark, Light or the user's own colours
// (Settings → Display; user, 2026-12-03). A theme recolours the application palette's
// brushes in place, so a window already open, which took them by StaticResource,
// follows without being rebuilt.
public sealed class AppThemePaletteTests
{
    private static readonly Color DarkBg = Color.FromRgb(0x1A, 0x1A, 0x1A);

    // A palette shaped as Themes/Palette.axaml is: each token's Color and Brush, the
    // three soft washes and the severity brushes.
    private static ResourceDictionary Palette()
    {
        ResourceDictionary resources = new();
        foreach (AppThemePalette.Token token in AppThemePalette.Tokens)
        {
            Color color = token.Name == "ChromeBg" ? DarkBg : Color.FromRgb(0x40, 0x40, 0x40);
            resources[token.Name + "Color"] = color;
            resources[token.Name + "Brush"] = new SolidColorBrush(color);
        }
        foreach (string soft in new[] { "AccentAmberSoft", "AccentCyanSoft", "AccentRedSoft" })
        {
            resources[soft + "Color"] = Colors.Transparent;
            resources[soft + "Brush"] = new SolidColorBrush(Colors.Transparent);
        }
        foreach (string severity in new[] { "Debug", "Info", "Warn", "Error", "Combat" })
            resources[$"Severity{severity}Brush"] = new SolidColorBrush(Colors.Gray);
        return resources;
    }

    [Theory]
    [InlineData(null, AppTheme.Dark)]
    [InlineData("", AppTheme.Dark)]
    [InlineData("light", AppTheme.Light)]
    [InlineData("Custom", AppTheme.Custom)]
    [InlineData("Neon", AppTheme.Dark)]
    public void Parse_ReadsASavedName(string? name, AppTheme expected) =>
        Assert.Equal(expected, AppThemePalette.Parse(name));

    [Fact]
    public void Dark_IsThePaletteAsDefined_AndLight_SetsEveryToken()
    {
        Dictionary<string, Color> dark = AppThemePalette.ReadColors(Palette());

        Assert.Equal(AppThemePalette.Tokens.Select(t => t.Name), dark.Keys);
        Assert.Equal(DarkBg, AppThemePalette.ColorsOf(AppTheme.Dark, dark, null)["ChromeBg"]);
        Assert.Equal(AppThemePalette.Tokens.Select(t => t.Name).Order(), AppThemePalette.Light.Keys.Order());
        Assert.Equal(AppThemePalette.Light["ChromeBg"], AppThemePalette.ColorsOf(AppTheme.Light, dark, null)["ChromeBg"]);
    }

    // Custom is the user's own colour where they have one, Dark's elsewhere; a value
    // that isn't a colour, or a token the palette doesn't have, is left out.
    [Fact]
    public void Custom_LaysTheUsersColoursOverDark()
    {
        Dictionary<string, Color> dark = AppThemePalette.ReadColors(Palette());
        Dictionary<string, string> mine = new()
        {
            ["ChromeBg"] = "#203040",
            ["ChromeFg"] = "not a colour",
            ["NoSuchToken"] = "#FFFFFF",
        };

        Dictionary<string, Color> colors = AppThemePalette.ColorsOf(AppTheme.Custom, dark, mine);

        Assert.Equal(Color.FromRgb(0x20, 0x30, 0x40), colors["ChromeBg"]);
        Assert.Equal(dark["ChromeFg"], colors["ChromeFg"]);
        Assert.False(colors.ContainsKey("NoSuchToken"));
        // Another theme ignores the kept colours.
        Assert.Equal(DarkBg, AppThemePalette.ColorsOf(AppTheme.Dark, dark, mine)["ChromeBg"]);
    }

    // Fluent's own controls take Light when the window background is pale.
    [Fact]
    public void TheVariant_FollowsTheWindowBackground()
    {
        Dictionary<string, Color> dark = AppThemePalette.ReadColors(Palette());

        Assert.Equal(ThemeVariant.Dark, AppThemePalette.VariantOf(AppThemePalette.ColorsOf(AppTheme.Dark, dark, null)));
        Assert.Equal(ThemeVariant.Light, AppThemePalette.VariantOf(AppThemePalette.ColorsOf(AppTheme.Light, dark, null)));
        Assert.Equal(ThemeVariant.Light, AppThemePalette.VariantOf(
            AppThemePalette.ColorsOf(AppTheme.Custom, dark, new Dictionary<string, string> { ["ChromeBg"] = "#E0E8F0" })));
    }

    // The brush a window already holds is the one recoloured, so it repaints; the
    // soft washes and the severity brushes follow their accents.
    [Fact]
    public void Apply_RecoloursTheBrushesInPlace()
    {
        ResourceDictionary resources = Palette();
        Dictionary<string, Color> dark = AppThemePalette.ReadColors(resources);
        SolidColorBrush held = (SolidColorBrush)resources["ChromeBgBrush"]!;
        SolidColorBrush error = (SolidColorBrush)resources["SeverityErrorBrush"]!;

        AppThemePalette.Apply(resources, AppThemePalette.ColorsOf(AppTheme.Light, dark, null));

        IReadOnlyDictionary<string, Color> light = AppThemePalette.Light;
        Assert.Same(held, resources["ChromeBgBrush"]);
        Assert.Equal(light["ChromeBg"], held.Color);
        Assert.Equal(light["ChromeBg"], resources["ChromeBgColor"]);
        Assert.Equal(light["AccentRed"], error.Color);
        Color redSoft = ((SolidColorBrush)resources["AccentRedSoftBrush"]!).Color;
        Assert.Equal(Color.FromArgb(0x2E, light["AccentRed"].R, light["AccentRed"].G, light["AccentRed"].B), redSoft);

        AppThemePalette.Apply(resources, AppThemePalette.ColorsOf(AppTheme.Dark, dark, null));
        Assert.Equal(DarkBg, held.Color);
    }

    // Every token the theme sets is a Color and a Brush in Themes/Palette.axaml, so
    // Dark reads all of them and no recolour misses one.
    [Fact]
    public void ThePaletteFile_DefinesEveryTokensColourAndBrush()
    {
        XDocument palette = XDocument.Load(Path.Combine(RepoRoot(), "Themes", "Palette.axaml"));
        HashSet<string> keys = palette.Descendants()
            .Select(e => e.Attributes().FirstOrDefault(a => a.Name.LocalName == "Key")?.Value)
            .OfType<string>()
            .ToHashSet();

        foreach (AppThemePalette.Token token in AppThemePalette.Tokens)
        {
            Assert.Contains(token.Name + "Color", keys);
            Assert.Contains(token.Name + "Brush", keys);
        }
        foreach (string key in new[] { "AccentAmberSoftBrush", "AccentCyanSoftBrush", "AccentRedSoftBrush",
                     "SeverityDebugBrush", "SeverityInfoBrush", "SeverityWarnBrush", "SeverityErrorBrush", "SeverityCombatBrush" })
            Assert.Contains(key, keys);
    }

    private static string RepoRoot([CallerFilePath] string here = "") =>
        Path.GetDirectoryName(Path.GetDirectoryName(here)!)!;
}
