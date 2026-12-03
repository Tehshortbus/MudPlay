using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;
using MudPlay.Models.Settings;
using MudPlay.Services;
using MudPlay.ViewModels.Settings;
using Xunit;

namespace MudPlay.Tests;

// The theme picker in Settings → Display (user, 2026-12-03): Dark, Light or the
// user's own colours, the palette colours of the one picked, and the user's own
// kept across a switch away and back.
public sealed class AppThemeEditorViewModelTests
{
    private static readonly Dictionary<string, Color> Dark =
        AppThemePalette.Tokens.ToDictionary(t => t.Name, _ => Color.FromRgb(0x22, 0x22, 0x22));

    private int _changes;
    private AppThemeEditorViewModel New(AppThemeSettings? saved = null)
    {
        AppThemeEditorViewModel vm = new(() => _changes++, Dark);
        vm.Load(saved);
        _changes = 0;
        return vm;
    }

    private static Color Shown(AppThemeEditorViewModel vm, string token) =>
        vm.Rows.Single(r => r.Token == token).Color;

    [Fact]
    public void NothingSaved_IsDark_AndSavesNothing()
    {
        AppThemeEditorViewModel vm = New();

        Assert.True(vm.IsDark);
        Assert.Equal(Dark["ChromeBg"], Shown(vm, "ChromeBg"));
        Assert.All(vm.Rows, r => Assert.False(r.CanEdit));
        Assert.Null(vm.ToSettings());
        Assert.Equal(0, _changes);
    }

    [Fact]
    public void PickingLight_ShowsItsColours_AndSavesItsName()
    {
        AppThemeEditorViewModel vm = New();

        vm.IsDark = false;
        vm.IsLight = true;

        Assert.Equal(AppThemePalette.Light["ChromeBg"], Shown(vm, "ChromeBg"));
        Assert.Equal("Light", vm.ToSettings()!.Theme);
        Assert.Null(vm.ToSettings()!.Colors);
        Assert.Equal(1, _changes);
    }

    // Custom picked with none of the user's own starts from the theme on show, and
    // its rows can be edited.
    [Fact]
    public void Custom_StartsFromTheThemeOnShow_AndItsRowsCanBeEdited()
    {
        AppThemeEditorViewModel vm = New(new AppThemeSettings { Theme = "Light" });

        vm.IsLight = false;
        vm.IsCustom = true;

        Assert.All(vm.Rows, r => Assert.True(r.CanEdit));
        Assert.Equal(AppThemePalette.Light["ChromeFg"], Shown(vm, "ChromeFg"));
        vm.Rows.Single(r => r.Token == "ChromeBg").Color = Color.FromRgb(0x10, 0x20, 0x30);

        AppThemeSettings saved = vm.ToSettings()!;
        Assert.Equal("Custom", saved.Theme);
        Assert.Equal("#102030", saved.Colors!["ChromeBg"]);
        Assert.Equal(AppThemePalette.ToHex(AppThemePalette.Light["ChromeFg"]), saved.Colors["ChromeFg"]);
    }

    [Fact]
    public void TheUsersColours_AreKeptWhileAnotherThemeIsPicked()
    {
        AppThemeEditorViewModel vm = New(new AppThemeSettings
        {
            Theme = "Custom",
            Colors = new Dictionary<string, string> { ["ChromeBg"] = "#102030" },
        });
        Assert.Equal(Color.FromRgb(0x10, 0x20, 0x30), Shown(vm, "ChromeBg"));

        vm.IsCustom = false;
        vm.IsDark = true;
        Assert.Equal(Dark["ChromeBg"], Shown(vm, "ChromeBg"));
        Assert.Equal("#102030", vm.ToSettings()!.Colors!["ChromeBg"]);

        vm.IsDark = false;
        vm.IsCustom = true;
        Assert.Equal(Color.FromRgb(0x10, 0x20, 0x30), Shown(vm, "ChromeBg"));
    }

    [Fact]
    public void StartFromLight_CopiesLightOverTheUsersColours()
    {
        AppThemeEditorViewModel vm = New(new AppThemeSettings
        {
            Theme = "Custom",
            Colors = new Dictionary<string, string> { ["ChromeBg"] = "#102030" },
        });

        vm.StartFromLightCommand.Execute(null);

        Assert.Equal(AppThemePalette.Light["ChromeBg"], Shown(vm, "ChromeBg"));
        Assert.Equal(AppThemePalette.ToHex(AppThemePalette.Light["ChromeBg"]), vm.ToSettings()!.Colors!["ChromeBg"]);
        Assert.Equal(1, _changes);
    }

    // Showing a theme's colours in the rows is not the user editing them.
    [Fact]
    public void ShowingATheme_IsNotTakenForAnEdit()
    {
        AppThemeEditorViewModel vm = New();

        vm.IsDark = false;
        vm.IsLight = true;
        vm.IsLight = false;
        vm.IsDark = true;

        Assert.Null(vm.ToSettings());
        Assert.Equal(2, _changes);
    }

    // A built-in theme's colours aren't the user's to change: a row set under Dark
    // keeps nothing and asks for no save.
    [Fact]
    public void AColourSetUnderABuiltInTheme_IsNotKept()
    {
        AppThemeEditorViewModel vm = New();

        vm.Rows.Single(r => r.Token == "ChromeBg").Color = Color.FromRgb(0x10, 0x20, 0x30);

        Assert.Null(vm.ToSettings());
        Assert.Equal(0, _changes);
    }
}
