using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MudPlay.Services;

namespace MudPlay.Controls;

// Esc closes the window it is pressed in, as MegaMUD's windows do: every window
// but the main one, where Esc belongs to the terminal. A window that answers Esc
// itself keeps it: a Cancel button (IsCancel), an open drop-down, a list that
// clears its selection. A window with pending edits implements IClosesOnEscape to
// ask before anything is lost; every other window closes as its title-bar X would.
public static class EscapeClosesWindow
{
    private static bool _installed;
    private static Window? _mainWindow;

    public static void Install(Window mainWindow)
    {
        _mainWindow = mainWindow;
        if (_installed) return;
        _installed = true;
        InputElement.KeyDownEvent.AddClassHandler<Window>(OnKeyDown, RoutingStrategies.Bubble);
    }

    private static void OnKeyDown(Window window, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || e.KeyModifiers != KeyModifiers.None) return;
        if (e.Handled || ReferenceEquals(window, _mainWindow)) return;

        // A class handler runs before the window's own handlers, and a Cancel
        // button hears Esc in one of those. Deciding after the key's whole route
        // has run lets the window answer it first.
        Dispatcher.UIThread.Post(() =>
        {
            if (e.Handled || !window.IsVisible) return;
            AppServices.CurrentOrNull?.Log.Debug("Window", $"Esc closes '{window.Title}'.");
            if (window is IClosesOnEscape asks) asks.CloseOnEscape();
            else window.Close();
        });
    }
}
