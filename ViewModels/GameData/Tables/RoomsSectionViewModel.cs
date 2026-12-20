using System.Collections.Generic;
using System.Globalization;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.ViewModels.GameData.Tables;

// Game Data Browser → Rooms tab. Renders the imported MajorMUD Rooms table — fuel for the
// RoomGraphManager (seeded from Rooms + the embedded N / S / E / W / NE / NW / SE / SW / U / D
// exit fields at import time) and the Workshop's room-name lookups.
//
// MajorMUD MDBs store room exits inline on the Rooms row — there's no separate Paths table —
// so each direction is a column carrying the destination room number (or 0 / blank for a
// wall). The listing surfaces the most diagnostic fields plus the four cardinal exits.
//
// Double-click a row → open the Navigation map on that room and select it, so its
// details (exits, illumination, shop, room spell, placed/spawned monsters) show in
// the map's ROOM INFO panel.
//
// Rooms discovered in play (discovered_rooms.json) are listed with the rest, and a
// corrected room in place of the imported row it stands in for: the tab shows the
// rooms the client reads. "Edit discovered…" and Remove act on them; the Corrections
// tab corrects the game data's rooms.
public sealed class RoomsSectionViewModel : JsonTableSectionViewModel, IEditableTableSectionViewModel
{
    private readonly DialogService? _dialogs;

    public override string Id => "rooms";
    public override string Title => "Rooms";

    protected override string TableName => "Rooms";

    public override IReadOnlyList<string> Columns { get; } = new[]
    {
        "Map Number",
        "Room Number",
        "Name",
        "Light",
        "Shop",
        "NPC",
        "CMD",
        "Lair",
        "N", "S", "E", "W",
        "Discovered",    // "new" for a room found in play, "corrected" for one updated to what the game shows
    };

    public override IEnumerable<string> SearchableLabels => new[]
    {
        Title, "room", "map", "area", "shop", "lair", "exit",
    };

    public IRelayCommand<GameDataRow?> OpenDetailCommand { get; }
    ICommand IEditableTableSectionViewModel.OpenEditCommand => OpenDetailCommand;

    // Edit and remove the rooms discovered in play (null in a bare section). Rooms
    // are found by walking into them, so none is added here.
    private readonly DiscoveredRecordActions? _discovered;
    ICommand? IEditableTableSectionViewModel.RemoveCommand => _discovered?.RemoveCommand;
    ICommand? IEditableTableSectionViewModel.DiscoveredCommand => _discovered?.EditCommand;

    public RoomsSectionViewModel(GameDataCache cache, SettingsResolver? resolver = null, DialogService? dialogs = null)
        : base(cache, resolver)
    {
        _dialogs = dialogs;
        OpenDetailCommand = new RelayCommand<GameDataRow?>(OpenRoomInNavigation);
        if (dialogs is not null) _discovered = new DiscoveredRecordActions(this, "Rooms", AppServices.Current);
    }

    // The table holds a corrected room twice, the imported row then the correction read
    // after it; only the correction, the row every lookup finds, is listed.
    protected override void PopulateRows(IList<GameDataRow> rows)
    {
        List<GameDataRow> all = new();
        base.PopulateRows(all);
        Dictionary<(string?, string?), int> last = new();
        for (int i = 0; i < all.Count; i++) last[(all[i].Get("Map Number"), all[i].Get("Room Number"))] = i;
        for (int i = 0; i < all.Count; i++)
            if (last[(all[i].Get("Map Number"), all[i].Get("Room Number"))] == i) rows.Add(all[i]);
    }

    // A "map,room" coordinate query (e.g. "1,1", "1/1", "1 1") matches the single row
    // whose Map Number and Room Number equal those two integers. The base substring pass
    // can't serve this: comma never appears in any cell, and "1/1" only hits by accident
    // via exit columns that store "map/room" destinations. Any filter that isn't exactly
    // two integer tokens falls through to the normal substring match.
    protected override bool RowMatches(GameDataRow row, string filter)
    {
        if (TryParseCoordinate(filter, out int map, out int room))
            return IntEquals(row.Get("Map Number"), map) && IntEquals(row.Get("Room Number"), room);
        return base.RowMatches(row, filter);
    }

    private static bool TryParseCoordinate(string filter, out int map, out int room)
    {
        map = room = 0;
        string[] parts = filter.Split(
            new[] { ',', '/', ' ', '\t' },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2) return false;
        return int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out map)
            && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out room);
    }

    private static bool IntEquals(string? cell, int value)
        => int.TryParse(cell, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n == value;

    // Resolve the row's (Map Number, Room Number) and open the Navigation map on
    // it, selecting the room so its details show in the ROOM INFO panel. No-op in
    // design-time (no DialogService → no live app) or when the pair can't be parsed.
    private void OpenRoomInNavigation(GameDataRow? row)
    {
        if (row is null || _dialogs is null) return;
        if (!int.TryParse(row.Get("Map Number"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int map))
            return;
        if (!int.TryParse(row.Get("Room Number"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int room))
            return;
        AppServices.Current.NavigateToRoom(new RoomKey(map, room));
    }
}
