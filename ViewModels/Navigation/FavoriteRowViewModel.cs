using MudPlay.Game.Map;

namespace MudPlay.ViewModels.Navigation;

// One row in the Navigation GOTO pane — a saved favourite room with the
// user's chosen label (or the graph display name when no label was
// supplied). Label drives the visible text; Key is the walk-to target;
// Folder (a /-separated path, empty = root) is the grouping the GOTO tree
// files this row under. IsStarred flags a quick-access favourite (shown with a
// ★ and mirrored in the terminal right-click Favorites flyout). InGameData is
// false for a room saved under other game data that the active data doesn't have.
public sealed record FavoriteRowViewModel(
    RoomKey Key, string Label, string Folder, bool IsStarred = false, bool InGameData = true)
{
    // Context-menu label for the star toggle — reflects the current state, the
    // same way a loop row's favourite toggle does.
    public string FavoriteMenuHeader => IsStarred ? "Remove from favourites" : "Add to favourites";

    // GOTO-pane display text with the map/room number appended so
    // identically-named rooms (and rooms whose label doesn't reveal where they
    // are) are distinguishable at a glance.
    public string LabelWithKey => $"{Label} ({Key.Map}/{Key.Room})" + (InGameData ? "" : $" {NotInGameData}");

    public const string NotInGameData = "(not in this game data)";

    public string DisplayLabel => InGameData ? Label : $"{Label} {NotInGameData}";
}
