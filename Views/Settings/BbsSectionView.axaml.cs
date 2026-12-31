using Avalonia.Controls;

namespace MudPlay.Views.Settings;

public partial class BbsSectionView : UserControl
{
    public BbsSectionView()
    {
        InitializeComponent();
        Controls.RadioGroupScope.ToThisView(this);
    }
}
