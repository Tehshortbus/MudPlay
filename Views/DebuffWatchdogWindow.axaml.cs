using System;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using MudPlay.ViewModels.DebuffWatchdog;

namespace MudPlay.Views;

// Modeless Debuff Watchdog window. Its setup is saved as it is edited, so the title-bar
// X, Esc and the toggle all just close it; the VM holds live engine subscriptions and
// is disposed on close.
public partial class DebuffWatchdogWindow : Window
{
    private const string SplitterId = "DebuffWatchdogWindow";

    public DebuffWatchdogWindow()
    {
        InitializeComponent();
        GlobalHotkeys.Attach(this);
        MudPlay.Services.AppServices.Current.WindowLayouts.AttachWindow(this, "debuffwatchdog");
        MudPlay.Services.AppServices.Current.SplitterLayouts.AttachGrid(
            owner: this, grid: this.FindControl<Grid>("PanesGrid")!,
            leftColumnIndex: 0, rightColumnIndex: 2, id: SplitterId);
        Closed += OnClosed;
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (DataContext is DebuffWatchdogViewModel vm) vm.Dispose();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
