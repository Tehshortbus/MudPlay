using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using MudPlay.ViewModels.DebuffWatchdog;

namespace MudPlay.Views;

// Modeless Debuff Watchdog window. Its setup is saved as it is edited, so the title-bar
// X, Esc and the toggle all just close it; the VM holds live engine subscriptions and
// is disposed on close.
public partial class DebuffWatchdogWindow : Window
{
    public DebuffWatchdogWindow()
    {
        InitializeComponent();
        GlobalHotkeys.Attach(this);
        MudPlay.Services.AppServices.Current.WindowLayouts.AttachWindow(this, "debuffwatchdog");
        Closed += OnClosed;
    }

    // A pick closes the picker; a filter that re-highlights the list leaves it open.
    private void OnBossTapped(object? sender, TappedEventArgs e) =>
        this.FindControl<DropDownButton>("BossPicker")!.Flyout?.Hide();

    private void OnClosed(object? sender, EventArgs e)
    {
        if (DataContext is DebuffWatchdogViewModel vm) vm.Dispose();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
