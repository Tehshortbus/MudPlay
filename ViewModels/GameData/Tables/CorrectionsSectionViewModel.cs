using System.Collections.Generic;
using System.Globalization;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.GameData;
using MudPlay.Game.Map;
using MudPlay.Services;
using MudPlay.ViewModels.GameData.Edit;

namespace MudPlay.ViewModels.GameData.Tables;

// Game Data Browser → Corrections tab. The game data is the truth for its own rooms
// and shops, so they aren't edited on the Rooms and Shops tabs (user, 2026-12-20);
// where the game shows otherwise, a correction is laid over the data instead. A
// correction is kept, and used, when the data is imported again. They come from
// play (a room updated to what the game shows, a shop `list` found in a room with
// none) or are made here: Add corrects a room by its map and room number, Edit
// changes a correction, and Remove undoes it, the game data's own room or shop used
// again at once (RoomDiscoverer).
public sealed class CorrectionsSectionViewModel : GameDataTableSectionViewModel, IEditableTableSectionViewModel
{
    private const string RoomKind = "Room";
    private const string ShopKind = "Shop";

    private readonly DiscoveredRecordStore _store;
    private readonly RoomDiscoverer _rooms;
    private readonly DialogService? _dialogs;
    private readonly Func<RoomKey?> _currentRoom;
    private readonly Func<string, string, string, Task<bool>> _confirm;
    private readonly Dictionary<GameDataRow, Correction> _rowTo = new();
    private bool _reloadPosted;

    private readonly record struct Correction(RoomKey? Room, int? Shop);

    public override string Id => "corrections";
    public override string Title => "Corrections";
    public override bool ShowInTableGroup => true;
    public override bool ShowUseColumn => false;

    public override IReadOnlyList<string> Columns { get; } = new[]
    {
        "What", "Room", "Name", "Shop", "Differs from the game data",
    };

    public override IEnumerable<string> SearchableLabels => new[]
    {
        Title, "correction", "corrected", "room", "shop", "game data",
    };

    public override string? BannerText =>
        "The game data's rooms and shops, corrected to what the game shows. A correction is used in place of the "
        + "game data's own, and kept when the game data is imported again. Add corrects a room; Remove undoes a "
        + "correction, and the game data's own is used again.";

    public IAsyncRelayCommand<GameDataRow?> OpenEditAsyncCommand { get; }
    public IAsyncRelayCommand AddAsyncCommand { get; }
    public IAsyncRelayCommand RemoveAsyncCommand { get; }

    ICommand IEditableTableSectionViewModel.OpenEditCommand => OpenEditAsyncCommand;
    ICommand? IEditableTableSectionViewModel.AddCommand => AddAsyncCommand;
    ICommand? IEditableTableSectionViewModel.RemoveCommand => RemoveAsyncCommand;

    // currentRoom: the room the character stands in, offered first by Add.
    // confirm: (title, body, the yes button's label) → whether the user agreed.
    public CorrectionsSectionViewModel(
        DiscoveredRecordStore store,
        RoomDiscoverer rooms,
        Func<RoomKey?> currentRoom,
        Func<string, string, string, Task<bool>> confirm,
        DialogService? dialogs = null)
    {
        _store = store;
        _rooms = rooms;
        _currentRoom = currentRoom;
        _confirm = confirm;
        _dialogs = dialogs;
        OpenEditAsyncCommand = new AsyncRelayCommand<GameDataRow?>(EditAsync);
        AddAsyncCommand = new AsyncRelayCommand(AddAsync);
        RemoveAsyncCommand = new AsyncRelayCommand(() => RemoveAsync(SelectedRow));
        _store.Changed += OnStoreChanged;
        Reload();
    }

    public override void Dispose()
    {
        _store.Changed -= OnStoreChanged;
        base.Dispose();
    }

    // The store changes from play as well as from this tab, and on another client's
    // write: one rebuild per burst, on the UI thread.
    private void OnStoreChanged(string table)
    {
        if (_reloadPosted || !(table == DiscoveredRecordStore.RoomsTable || table == DiscoveredRecordStore.ShopsTable)) return;
        _reloadPosted = true;
        Dispatcher.UIThread.Post(() =>
        {
            _reloadPosted = false;
            Reload();
        });
    }

    protected override void PopulateRows(IList<GameDataRow> rows)
    {
        _rowTo.Clear();
        List<(RoomKey Key, JsonObject Row)> corrected = _store.Rows(DiscoveredRecordStore.RoomsTable)
            .Where(r => DiscoveredRecordStore.KindOf(r) == DiscoveredRecordStore.CorrectedRoom)
            .Select(r => DiscoveredRecordStore.TryRoomKeyOf(r, out RoomKey k) ? (k, r) : ((RoomKey, JsonObject)?)null)
            .OfType<(RoomKey, JsonObject)>()
            .ToList();
        IReadOnlyDictionary<RoomKey, JsonObject> imported =
            _store.ImportedRoomRows(corrected.Select(c => c.Key).ToHashSet());
        foreach ((RoomKey key, JsonObject row) in corrected.OrderBy(c => c.Key.Map).ThenBy(c => c.Key.Room))
        {
            IReadOnlyList<string> differs = RoomDiscoverer.DiffersFrom(row, imported.GetValueOrDefault(key));
            Add(rows, new Correction(key, null), RoomKind, key.ToString(), DiscoveredRecordStore.NameOf(row),
                ShopNumber(row), differs.Count > 0 ? string.Join(", ", differs) : "nothing");
        }
        foreach (JsonObject shop in _store.Rows(DiscoveredRecordStore.ShopsTable).Where(DiscoveredRecordStore.IsCorrection))
        {
            if (DiscoveredRecordStore.NumberOf(shop) is not int number) continue;
            string? type = LookupEnums.FormatShopType(shop["ShopType"]?.ToString());
            Add(rows, new Correction(null, number), ShopKind, shop["Assigned To"]?.ToString(), DiscoveredRecordStore.NameOf(shop),
                number.ToString(CultureInfo.InvariantCulture),
                $"a {type?.ToLowerInvariant() ?? "shop"} the game data's room has none of");
        }
    }

    private void Add(IList<GameDataRow> rows, Correction correction, string what, string? room, string? name,
        string? shop, string differs)
    {
        GameDataRow row = GameDataRow.FromDictionary(new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["What"] = what,
            ["Room"] = room,
            ["Name"] = name,
            ["Shop"] = shop,
            ["Differs from the game data"] = differs,
        }, Columns);
        _rowTo[row] = correction;
        rows.Add(row);
    }

    private static string? ShopNumber(JsonObject room) =>
        room["Shop"] is JsonValue v && v.TryGetValue(out int n) && n > 0 ? n.ToString(CultureInfo.InvariantCulture) : null;

    private async Task AddAsync()
    {
        if (_dialogs is null) return;
        IReadOnlyDictionary<string, JsonNode?>? picked =
            await _dialogs.OpenWindowAsync<DiscoveredRecordDialogViewModel, IReadOnlyDictionary<string, JsonNode?>>(
                DiscoveredRecordDialogViewModel.PickRoomToCorrect(_currentRoom()));
        if (picked is null) return;
        if (picked.GetValueOrDefault("Map Number") is not JsonValue m || !m.TryGetValue(out long map)
            || picked.GetValueOrDefault("Room Number") is not JsonValue r || !r.TryGetValue(out long room)
            || map is <= 0 or > int.MaxValue || room is <= 0 or > int.MaxValue)
        {
            await _confirm("Correct a room", "A room is given by two whole numbers, its map and its room.", "OK");
            return;
        }
        await CorrectRoomAsync(new RoomKey((int)map, (int)room));
    }

    private async Task CorrectRoomAsync(RoomKey key)
    {
        if (_dialogs is null) return;
        if (_rooms.CorrectionOf(key) is not { } row)
        {
            await _confirm("Correct a room", _store.FindRoom(key) is not null
                ? $"Room {key} was discovered in play, so it isn't the game data's: edit it on the Rooms tab."
                : $"The game data has no room {key}.", "OK");
            return;
        }
        row["Discovered"] = DiscoveredRecordStore.CorrectedRoom;
        IReadOnlyDictionary<string, JsonNode?>? changed =
            await _dialogs.OpenWindowAsync<DiscoveredRecordDialogViewModel, IReadOnlyDictionary<string, JsonNode?>>(
                new DiscoveredRecordDialogViewModel(DiscoveredRecordStore.RoomsTable, row));
        if (changed is { Count: > 0 }) _rooms.SaveCorrection(key, changed);
    }

    private async Task EditAsync(GameDataRow? row)
    {
        if (row is null || _dialogs is null || !_rowTo.TryGetValue(row, out Correction correction)) return;
        if (correction.Room is { } key)
        {
            await CorrectRoomAsync(key);
            return;
        }
        if (correction.Shop is not int number || _store.FindShop(number) is not { } shop) return;
        IReadOnlyDictionary<string, JsonNode?>? changed =
            await _dialogs.OpenWindowAsync<DiscoveredRecordDialogViewModel, IReadOnlyDictionary<string, JsonNode?>>(
                new DiscoveredRecordDialogViewModel(DiscoveredRecordStore.ShopsTable, (JsonObject)shop.DeepClone()));
        if (changed is { Count: > 0 }) _rooms.SaveShopCorrection(number, changed);
    }

    private async Task RemoveAsync(GameDataRow? row)
    {
        if (row is null || !_rowTo.TryGetValue(row, out Correction correction)) return;
        if (correction.Room is { } key)
        {
            int? shop = _store.Rows(DiscoveredRecordStore.ShopsTable)
                .FirstOrDefault(s => DiscoveredRecordStore.IsCorrection(s) && DiscoveredRecordStore.IsAssignedTo(s, key)) is { } held
                ? DiscoveredRecordStore.NumberOf(held) : null;
            if (await _confirm("Undo correction",
                    $"Undo the correction of room {key} '{row.Get("Name")}'? The game data's own room is used again"
                    + (shop is int n ? $", and shop #{n}, found in it, goes with it." : "."), "Undo"))
                _rooms.UndoRoomCorrection(key);
            return;
        }
        if (correction.Shop is int number
            && await _confirm("Undo correction",
                $"Undo shop #{number} '{row.Get("Name")}'? Its room is left with the game data's own shop, or none.", "Undo"))
            _rooms.UndoShopCorrection(number);
    }
}
