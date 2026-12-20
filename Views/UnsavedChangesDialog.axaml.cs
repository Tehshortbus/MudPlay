using Avalonia.Controls;

namespace MudPlay.Views;

public partial class UnsavedChangesDialog : Window, MudPlay.Services.IShowsNoGameData
{
    public UnsavedChangesDialog()
    {
        InitializeComponent();
    }
}
