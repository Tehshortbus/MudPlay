using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using MudPlay.Models.Profile;
using MudPlay.ViewModels;

namespace MudPlay.Views;

// The modeless Party & Healing window, bound to ViewModels.PartyViewModel. Code-behind
// attaches the saved window layout and the global hotkeys, turns a left / right click
// on a frame into its click cast, and sizes the window to the tab shown: the Healing
// tab grows the window to fit its setup but never past twice the Party tab's height
// (it scrolls beyond that), and Both widens it to put the setup beside the frames.
// Going back to the Party tab gives the Party tab's own size back.
public partial class PartyWindow : Window
{
    private const double HealingPaneWidth = 522;

    private PartyViewModel? _vm;
    private PartyHealingView _shown = PartyHealingView.Party;
    private Size _partySize;
    private readonly double _partyMinWidth;

    public PartyWindow()
    {
        InitializeComponent();
        _partyMinWidth = MinWidth;
        GlobalHotkeys.Attach(this);
        MudPlay.Services.AppServices.Current.WindowLayouts.AttachWindow(this, "party");
        Closed += OnClosed;
        DataContextChanged += OnDataContextChanged;
        Opened += (_, _) => ApplyView(sizeWindow: false);
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_vm is not null) _vm.PropertyChanged -= OnVmChanged;
        _vm = DataContext as PartyViewModel;
        if (_vm is not null) _vm.PropertyChanged += OnVmChanged;
    }

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PartyViewModel.View)) ApplyView(sizeWindow: true);
    }

    // Where the setup sits for the tab shown, and (on a tab switch) the window's size.
    private void ApplyView(bool sizeWindow)
    {
        if (_vm is null || this.FindControl<Border>("HealingPane") is not { } pane) return;
        PartyHealingView view = _vm.HasHealing ? _vm.View : PartyHealingView.Party;
        bool alone = view == PartyHealingView.Healing;
        Grid.SetColumn(pane, alone ? 0 : 1);
        Grid.SetColumnSpan(pane, alone ? 2 : 1);
        pane.BorderThickness = new Thickness(alone ? 0 : 1, 0, 0, 0);

        // The Party tab's own size, taken before a wider minimum can grow the window.
        bool switching = sizeWindow && view != _shown;
        if (switching && _shown == PartyHealingView.Party) _partySize = new Size(Width, Height);

        // The setup has a fixed width and never scrolls sideways, so the window is kept
        // wide enough for it whatever size it was saved at.
        MinWidth = view switch
        {
            PartyHealingView.Healing => HealingPaneWidth + 20,
            PartyHealingView.Both => _partyMinWidth + HealingPaneWidth,
            _ => _partyMinWidth,
        };

        if (!switching) { _shown = view; return; }
        _shown = view;
        if (_partySize.Width <= 0) _partySize = new Size(Width, Height);

        switch (view)
        {
            case PartyHealingView.Party:
                Width = _partySize.Width;
                Height = _partySize.Height;
                break;
            case PartyHealingView.Both:
                Width = Math.Max(_partySize.Width, _partyMinWidth) + HealingPaneWidth;
                Height = _partySize.Height;
                break;
            case PartyHealingView.Healing:
                Width = Math.Max(_partySize.Width, MinWidth);
                // Measure the setup once it's laid out, then grow to it, capped.
                Dispatcher.UIThread.Post(FitHealing, DispatcherPriority.Loaded);
                break;
        }
    }

    private void FitHealing()
    {
        if (_shown != PartyHealingView.Healing || this.FindControl<ScrollViewer>("HealingScroll") is not { } scroll) return;
        double chrome = Height - scroll.Bounds.Height;
        double wanted = chrome + scroll.Extent.Height;
        Height = Math.Max(MinHeight, Math.Min(wanted, 2 * _partySize.Height));
    }

    // A left or right click on a frame queues that click's spell on the member.
    private void OnFramePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_vm is null || sender is not Control { DataContext: PartyFrameRowViewModel row }) return;
        bool? left = e.InitialPressMouseButton switch
        {
            MouseButton.Left => true,
            MouseButton.Right => false,
            _ => null,
        };
        if (left is not { } isLeft) return;
        _vm.ClickFrame(row, isLeft);
        e.Handled = true;
    }

    // Dispose the VM so it detaches from app-lifetime PartyState: otherwise the closed
    // window's VM lingers, re-created fresh on every reopen (a slow leak). Disposing
    // also sends any Healing tab edit still waiting.
    private void OnClosed(object? sender, EventArgs e)
    {
        if (_vm is not null) _vm.PropertyChanged -= OnVmChanged;
        if (DataContext is PartyViewModel vm) vm.Dispose();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
