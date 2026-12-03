using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Models.Settings;
using MudPlay.Services;

namespace MudPlay.ViewModels.Settings;

// The theme picker in Settings → Display: Dark, Light or the user's own colours
// (user, 2026-12-03), and the palette colours of the one picked. The user's own
// colours are kept while another theme is picked, so going back to Custom finds them
// as they were left; Custom picked with none of their own starts from the theme they
// were looking at.
public sealed partial class AppThemeEditorViewModel : ObservableObject
{
    private readonly Action _onChanged;
    private readonly IReadOnlyDictionary<string, Color> _dark;
    // The user's own colours, by token. Empty until Custom is first picked or loaded.
    private readonly Dictionary<string, Color> _custom = new();
    private bool _loading;
    // The theme on show before the one just picked.
    private AppTheme _shown = AppTheme.Dark;

    public ObservableCollection<AppThemeColorRowViewModel> Rows { get; } = new();

    [ObservableProperty] private bool _isDark = true;
    [ObservableProperty] private bool _isLight;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hint))]
    private bool _isCustom;

    public string Hint => IsCustom
        ? "Click a colour to change it. Start from Dark or Light to copy one of them over your colours."
        : "The colours of this theme. Pick Custom to set your own.";

    // dark: the Dark theme's colours, as the application palette defines them.
    public AppThemeEditorViewModel(Action onChanged, IReadOnlyDictionary<string, Color> dark)
    {
        ArgumentNullException.ThrowIfNull(dark);
        _onChanged = onChanged;
        _dark = dark;
        foreach (AppThemePalette.Token token in AppThemePalette.Tokens)
            Rows.Add(new AppThemeColorRowViewModel(token, OnRowEdited));
    }

    public AppTheme Theme => IsCustom ? AppTheme.Custom : IsLight ? AppTheme.Light : AppTheme.Dark;

    // Seed from the saved setting. The caller holds its own dirty flag down.
    public void Load(AppThemeSettings? saved)
    {
        _loading = true;
        _custom.Clear();
        if (saved?.Colors is { Count: > 0 } colors)
            foreach ((string token, Color color) in AppThemePalette.ColorsOf(AppTheme.Custom, _dark, colors))
                _custom[token] = color;
        AppTheme theme = AppThemePalette.Parse(saved?.Theme);
        IsDark = theme == AppTheme.Dark;
        IsLight = theme == AppTheme.Light;
        IsCustom = theme == AppTheme.Custom;
        _loading = false;
        ShowTheme();
    }

    // What to save, or null for Dark with no colours of the user's own to keep.
    public AppThemeSettings? ToSettings()
    {
        AppThemeSettings settings = new()
        {
            Theme = Theme == AppTheme.Dark ? null : Theme.ToString(),
            Colors = _custom.Count == 0
                ? null
                : _custom.ToDictionary(kv => kv.Key, kv => AppThemePalette.ToHex(kv.Value)),
        };
        return settings.IsEmpty ? null : settings;
    }

    [RelayCommand] private void StartFromDark() => CopyOver(AppTheme.Dark);
    [RelayCommand] private void StartFromLight() => CopyOver(AppTheme.Light);

    private void CopyOver(AppTheme theme)
    {
        Fill(theme);
        if (IsCustom) ShowTheme();
        _onChanged();
    }

    private void Fill(AppTheme theme)
    {
        _custom.Clear();
        foreach ((string token, Color color) in AppThemePalette.ColorsOf(theme, _dark, null))
            _custom[token] = color;
    }

    partial void OnIsDarkChanged(bool value)   => OnThemePicked(value);
    partial void OnIsLightChanged(bool value)  => OnThemePicked(value);
    partial void OnIsCustomChanged(bool value) => OnThemePicked(value);

    // The radio group unchecks the old choice and checks the new one; act on the
    // check only.
    private void OnThemePicked(bool isChecked)
    {
        if (_loading || !isChecked) return;
        if (IsCustom && _custom.Count == 0) Fill(_shown);
        ShowTheme();
        _onChanged();
    }

    private void ShowTheme()
    {
        _shown = Theme;
        IReadOnlyDictionary<string, Color> colors = IsCustom ? _custom : AppThemePalette.ColorsOf(Theme, _dark, null);
        foreach (AppThemeColorRowViewModel row in Rows)
        {
            row.CanEdit = IsCustom;
            if (colors.TryGetValue(row.Token, out Color color)) row.Show(color);
        }
    }

    private void OnRowEdited(AppThemeColorRowViewModel row)
    {
        if (!IsCustom) return;
        _custom[row.Token] = row.Color;
        _onChanged();
    }
}
