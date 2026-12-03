using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Services;

namespace MudPlay.ViewModels.Settings;

// One palette colour in the Settings → Display theme list: what it colours, and the
// colour the theme picked draws it in. Under Custom the swatch opens a picker; under
// Dark and Light the row only shows.
public sealed partial class AppThemeColorRowViewModel : ObservableObject
{
    private readonly Action<AppThemeColorRowViewModel> _onEdited;
    private bool _showing;

    public string Token { get; }
    public string Label { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Brush))]
    private Color _color = Colors.Black;

    // The row can be edited: the Custom theme is the one picked.
    [ObservableProperty] private bool _canEdit;

    public IBrush Brush => new SolidColorBrush(Color);

    public AppThemeColorRowViewModel(AppThemePalette.Token token, Action<AppThemeColorRowViewModel> onEdited)
    {
        ArgumentNullException.ThrowIfNull(token);
        Token = token.Name;
        Label = token.Label;
        _onEdited = onEdited;
    }

    // Show a colour without it counting as the user's edit.
    public void Show(Color color)
    {
        _showing = true;
        Color = color;
        _showing = false;
    }

    partial void OnColorChanged(Color value)
    {
        if (!_showing) _onEdited(this);
    }
}
