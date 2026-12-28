using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace MudPlay.Views.Settings;

// Settings → Healing: the chips over the Party & Healing window's own healing panel,
// which scopes its radio groups itself.
public partial class HealingSectionView : UserControl
{
    public HealingSectionView() => InitializeComponent();

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
