using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace MudPlay.Views;

// The Party & Healing window's Healing tab; all of it is bindings to
// ViewModels.HealingPanelViewModel. Its % / values radio groups are scoped to this copy:
// Avalonia keeps group names app-wide, and an old copy not yet collected would share them.
public partial class HealingPanelView : UserControl
{
    public HealingPanelView()
    {
        InitializeComponent();
        Controls.RadioGroupScope.ToThisView(this);
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
