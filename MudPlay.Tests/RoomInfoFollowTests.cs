using System;
using System.Collections.Generic;
using MudPlay.Game.Map;
using MudPlay.ViewModels.Navigation;
using Xunit;

namespace MudPlay.Tests;

// The Navigation window's ROOM INFO follows the room the player is in; a room picked
// by hand is shown for the map's recentre hold, then the panel goes back to following
// the player (user, 2026-12-03). A collapsed panel builds nothing until it is opened.
public sealed class RoomInfoFollowTests
{
    private static readonly RoomKey Here = new(1, 227);
    private static readonly RoomKey Next = new(1, 228);
    private static readonly RoomKey Picked = new(1, 290);

    private readonly List<RoomKey> _shown = new();
    private readonly ManualTimers _timers = new();
    private int _hold = 15;
    private bool _open = true;

    private RoomInfoFollow New() => new(_shown.Add, () => _hold, () => _open, _timers.Arm);

    [Fact]
    public void WithNothingPicked_ThePanelFollowsThePlayer()
    {
        RoomInfoFollow follow = New();

        follow.PlayerMoved(Here);
        follow.PlayerMoved(Next);

        Assert.Equal(new[] { Here, Next }, _shown);
    }

    // A pick holds through a move; when the hold is up the panel shows where the
    // player is now, and follows again.
    [Fact]
    public void APick_HoldsForTheRecentreHold_ThenThePanelFollowsThePlayerAgain()
    {
        RoomInfoFollow follow = New();
        follow.PlayerMoved(Here);

        follow.Picked(Picked);
        follow.PlayerMoved(Next);
        _timers.Advance(TimeSpan.FromSeconds(14));
        Assert.Equal(new[] { Here, Picked }, _shown);

        _timers.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(new[] { Here, Picked, Next }, _shown);

        follow.PlayerMoved(Here);
        Assert.Equal(Here, _shown[^1]);
    }

    [Fact]
    public void ASecondPick_StartsTheHoldAgain()
    {
        RoomInfoFollow follow = New();
        follow.PlayerMoved(Here);
        follow.Picked(Picked);
        _timers.Advance(TimeSpan.FromSeconds(10));

        follow.Picked(Next);
        _timers.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(Next, _shown[^1]);

        _timers.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(Here, _shown[^1]);
    }

    // A hold of 0 has no timer: the pick stays until the next move.
    [Fact]
    public void WithNoHold_APickLastsUntilTheNextMove()
    {
        _hold = 0;
        RoomInfoFollow follow = New();
        follow.PlayerMoved(Here);

        follow.Picked(Picked);
        Assert.Equal(0, _timers.Pending);
        Assert.Equal(Picked, _shown[^1]);

        follow.PlayerMoved(Next);
        Assert.Equal(Next, _shown[^1]);
    }

    // Steps taken with the panel collapsed build nothing; opening it shows the room
    // the player is in.
    [Fact]
    public void ACollapsedPanel_IsFilledWhenOpened_WithTheLatestRoom()
    {
        _open = false;
        RoomInfoFollow follow = New();

        follow.PlayerMoved(Here);
        follow.PlayerMoved(Next);
        Assert.Empty(_shown);

        _open = true;
        follow.PanelOpened();
        Assert.Equal(new[] { Next }, _shown);
        follow.PanelOpened();
        Assert.Single(_shown);
    }

    // A pick made with the panel collapsed is what opening it shows, not an earlier
    // step's room.
    [Fact]
    public void APickWhileCollapsed_IsWhatOpeningShows()
    {
        _open = false;
        RoomInfoFollow follow = New();
        follow.PlayerMoved(Here);

        follow.Picked(Picked);
        _open = true;
        follow.PanelOpened();

        Assert.Equal(new[] { Picked }, _shown);
    }

    [Fact]
    public void Stop_CancelsAHoldInFlight()
    {
        RoomInfoFollow follow = New();
        follow.PlayerMoved(Here);
        follow.Picked(Picked);

        follow.Stop();
        _timers.Advance(TimeSpan.FromSeconds(30));

        Assert.Equal(Picked, _shown[^1]);
    }
}
