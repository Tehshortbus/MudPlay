using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace MudPlay.ViewModels.Settings;

// One bar colour of the Combat Round Meter in Settings → Display. A colour still equal
// to its default persists as no override (null), so a later default change reaches
// anyone who never customised it.
public sealed partial class CombatMeterColorRowViewModel : ObservableObject
{
    private readonly Action _onChanged;

    public string Label { get; }
    public Color DefaultColor { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Swatch))]
    private Color _color;

    public IBrush Swatch => new SolidColorBrush(Color);

    public CombatMeterColorRowViewModel(string label, string defaultHex, Action onChanged)
    {
        Label = label;
        DefaultColor = Color.Parse(defaultHex);
        _color = DefaultColor;
        _onChanged = onChanged;
    }

    public string? Override => Color == DefaultColor ? null : $"#{Color.R:X2}{Color.G:X2}{Color.B:X2}";

    // Seed from a stored "#RRGGBB"; a missing or unreadable one is the default.
    public void Load(string? hex) => Color = hex is not null && Color.TryParse(hex, out Color c) ? c : DefaultColor;

    [RelayCommand]
    private void Reset() => Color = DefaultColor;

    partial void OnColorChanged(Color value) => _onChanged();
}
