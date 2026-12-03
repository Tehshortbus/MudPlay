using Avalonia.Controls;

namespace MudPlay.Views.Settings;

public partial class DisplaySectionView : UserControl
{
    public DisplaySectionView()
    {
        InitializeComponent();
        Controls.RadioGroupScope.ToThisView(this);
    }
}
