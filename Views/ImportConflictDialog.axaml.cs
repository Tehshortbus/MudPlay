using Avalonia.Controls;

namespace MudPlay.Views;

public partial class ImportConflictDialog : Window, MudPlay.Services.IShowsNoGameData
{
    public ImportConflictDialog()
    {
        InitializeComponent();
    }
}
