using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.ViewModels.Navigation;

// Which room the Navigation window's ROOM INFO panel shows (user, 2026-12-03). With
// no room picked it follows the room the player is in. A room picked by hand (a map
// click, a Game Data room chip) is shown and held for the map's recentre hold
// (Settings → Other, GlobalSettings.MapRecenterHoldSeconds), as the map holds its
// view while the user browses; each pick starts the hold again. A move inside the
// hold doesn't take the panel away from the pick. When the hold is up the panel goes
// back to the player's room and follows it again. A hold of 0 keeps a pick until
// the next move.
//
// The panel is filled only while it is open, so a step taken with it collapsed (a
// loop or an Auto-Lair run, mostly) builds nothing; the room it should show is kept
// until it is next opened.
public sealed class RoomInfoFollow
{
    private readonly Action<RoomKey> _show;
    private readonly Func<int> _holdSeconds;
    private readonly Func<bool> _panelOpen;
    private readonly Func<TimeSpan, Action, IDisposable> _schedule;

    private RoomKey? _here;
    private RoomKey? _pending;
    private bool _holding;
    private IDisposable? _holdTimer;

    // show: fill the panel for a room (RoomInfoViewModel.Show). holdSeconds: the
    // map's recentre hold, read at each pick. panelOpen: whether the panel is
    // expanded. schedule: a one-shot timer (the dispatcher's by default).
    public RoomInfoFollow(Action<RoomKey> show, Func<int> holdSeconds, Func<bool> panelOpen,
        Func<TimeSpan, Action, IDisposable>? schedule = null)
    {
        ArgumentNullException.ThrowIfNull(show);
        ArgumentNullException.ThrowIfNull(holdSeconds);
        ArgumentNullException.ThrowIfNull(panelOpen);
        _show = show;
        _holdSeconds = holdSeconds;
        _panelOpen = panelOpen;
        _schedule = schedule ?? DispatcherTicks.Once;
    }

    public void PlayerMoved(RoomKey? here)
    {
        if (here is not { } key) return;
        _here = key;
        // A hold of 0 has no timer: the move is what ends it.
        if (_holding && _holdTimer is null) _holding = false;
        if (!_holding) Present(key);
    }

    public void PanelOpened()
    {
        if (_pending is not { } key) return;
        _pending = null;
        _show(key);
    }

    // A picked room is filled at once, open or not, as a map click always has been.
    public void Picked(RoomKey key)
    {
        _holdTimer?.Dispose();
        _holdTimer = null;
        _holding = true;
        _pending = null;
        _show(key);
        int seconds = Math.Max(0, _holdSeconds());
        if (seconds > 0) _holdTimer = _schedule(TimeSpan.FromSeconds(seconds), HoldUp);
    }

    // The window is closing: no hold may fire into a panel that is gone.
    public void Stop()
    {
        _holdTimer?.Dispose();
        _holdTimer = null;
    }

    private void HoldUp()
    {
        _holdTimer = null;
        _holding = false;
        if (_here is { } key) Present(key);
    }

    private void Present(RoomKey key)
    {
        if (_panelOpen())
        {
            _pending = null;
            _show(key);
        }
        else
        {
            _pending = key;
        }
    }
}
