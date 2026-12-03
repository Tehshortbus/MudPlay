namespace MudPlay.Models.Settings;

// The look of MudPlay's own windows (Global tier: one look for every character),
// chosen in Settings → Display. Theme names a Services.AppTheme; null or an unknown
// name is Dark. Colors is the user's own set for the Custom theme, keyed by palette
// token name (Services.AppThemePalette.Tokens), each "#RRGGBB"; it is kept across a
// switch to another theme.
public sealed class AppThemeSettings
{
    public string? Theme { get; set; }
    public Dictionary<string, string>? Colors { get; set; }

    // Nothing worth a place in the file: the Dark theme and no colours kept.
    public bool IsEmpty => string.IsNullOrEmpty(Theme) && Colors is not { Count: > 0 };
}
