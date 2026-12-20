using System.ComponentModel;
using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;
using MudPlay.Services;
using MudPlay.ViewModels.GameData.Edit;

namespace MudPlay.ViewModels.GameData.Tables;

// The Items, Monsters and Rooms tabs' actions on records discovered in play: Add a
// record by hand (not a room: rooms are found by walking into them), edit the
// game-data columns of the selected one, and Remove it. Only a discovered record
// can be edited or removed here; an imported one is the database's. A room is
// told apart by its map and room number, and an edit reaches the map at once.
public sealed class DiscoveredRecordActions
{
    private readonly GameDataTableSectionViewModel _section;
    private readonly string _table;
    private readonly AppServices _app;
    private readonly bool _rooms;

    public DiscoveredRecordActions(GameDataTableSectionViewModel section, string table, AppServices app)
    {
        _section = section;
        _table = table;
        _app = app;
        _rooms = string.Equals(table, DiscoveredRecordStore.RoomsTable, StringComparison.OrdinalIgnoreCase);
        AddCommand = new AsyncRelayCommand(AddAsync);
        EditCommand = new AsyncRelayCommand(EditAsync, () => Selected() is not null);
        RemoveCommand = new AsyncRelayCommand(RemoveAsync, () => Selected() is not null);
        section.PropertyChanged += OnSectionChanged;
    }

    public IAsyncRelayCommand AddCommand { get; }
    public IAsyncRelayCommand EditCommand { get; }
    public IAsyncRelayCommand RemoveCommand { get; }

    // The Discovered column's cell for a row: set for a discovered record.
    public string? CellFor(int number) => _app.Discovered.IsDiscovered(_table, number) ? "✓" : null;

    private void OnSectionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(GameDataTableSectionViewModel.SelectedRow)) return;
        EditCommand.NotifyCanExecuteChanged();
        RemoveCommand.NotifyCanExecuteChanged();
    }

    private JsonObject? Selected() =>
        _rooms ? SelectedRoom() is { } key ? _app.Discovered.FindRoom(key) : null
        : _section.SelectedRow?.Get("Number") is { } text && int.TryParse(text, out int number)
            ? _app.Discovered.Rows(_table).FirstOrDefault(r => DiscoveredRecordStore.NumberOf(r) == number)
            : null;

    private RoomKey? SelectedRoom() =>
        int.TryParse(_section.SelectedRow?.Get("Map Number"), out int map)
        && int.TryParse(_section.SelectedRow?.Get("Room Number"), out int room)
            ? new RoomKey(map, room) : null;

    private async Task AddAsync()
    {
        IReadOnlyDictionary<string, JsonNode?>? fields =
            await _app.Dialogs.OpenWindowAsync<DiscoveredRecordDialogViewModel, IReadOnlyDictionary<string, JsonNode?>>(
                new DiscoveredRecordDialogViewModel(_table, record: null));
        if (fields?.GetValueOrDefault("Name") is not JsonValue named || named.ToString().Trim() is not { Length: > 0 } name) return;
        if (!_app.EnsureSetForDiscoveries()) return;
        if (_app.GameData.FindRowByName(_table, name) is not null)
        {
            await _app.Confirm.ConfirmAsync("Already known", $"'{name}' is already in the game data.", "OK");
            return;
        }
        if (_app.Discovered.Add(_table, name, DiscoveredRecordStore.TakenNumbers(_app.GameData, _table)) is not int number)
            return;
        Dictionary<string, JsonNode?> rest = fields
            .Where(f => !string.Equals(f.Key, "Name", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(f => f.Key, f => f.Value);
        if (rest.Count > 0) _app.Discovered.Update(_table, number, rest);
    }

    private async Task EditAsync()
    {
        if (_rooms)
        {
            await EditRoomAsync();
            return;
        }
        if (Selected() is not { } record || DiscoveredRecordStore.NumberOf(record) is not int number) return;
        IReadOnlyDictionary<string, JsonNode?>? fields =
            await _app.Dialogs.OpenWindowAsync<DiscoveredRecordDialogViewModel, IReadOnlyDictionary<string, JsonNode?>>(
                new DiscoveredRecordDialogViewModel(_table, record));
        if (fields is { Count: > 0 }) _app.Discovered.Update(_table, number, fields);
    }

    private async Task RemoveAsync()
    {
        if (_rooms)
        {
            await RemoveRoomAsync();
            return;
        }
        if (Selected() is not { } record || DiscoveredRecordStore.NumberOf(record) is not int number) return;
        string name = DiscoveredRecordStore.NameOf(record) ?? $"#{number}";
        bool ok = await _app.Confirm.ConfirmAsync("Remove discovered record",
            $"Remove '{name}' from the records discovered in play? It is added again the next time it is met, "
            + "while discovery is on.", "Remove");
        if (ok) _app.Discovered.Remove(_table, number);
    }

    private async Task EditRoomAsync()
    {
        if (SelectedRoom() is not { } key || _app.Discovered.FindRoom(key) is not { } record) return;
        IReadOnlyDictionary<string, JsonNode?>? fields =
            await _app.Dialogs.OpenWindowAsync<DiscoveredRecordDialogViewModel, IReadOnlyDictionary<string, JsonNode?>>(
                new DiscoveredRecordDialogViewModel(_table, record));
        if (fields is not { Count: > 0 }) return;
        bool changed = _app.Discovered.ChangeRoom(key, row =>
        {
            foreach ((string column, JsonNode? value) in fields)
                if (value is null) row.Remove(column);
                else row[column] = value.DeepClone();
            return true;
        });
        if (changed && _app.Discovered.FindRoom(key) is { } saved) _app.RoomGraph.PutDiscoveredRoom(saved);
    }

    private async Task RemoveRoomAsync()
    {
        if (SelectedRoom() is not { } key || _app.Discovered.FindRoom(key) is not { } record) return;
        if (record["Discovered"]?.ToString() == DiscoveredRecordStore.CorrectedRoom)
        {
            if (await _app.Confirm.ConfirmAsync("Undo correction",
                    $"Undo the correction of room {key} '{DiscoveredRecordStore.NameOf(record)}'? "
                    + "The game data's own room is used again.", "Undo"))
                _app.RoomDiscoverer.UndoRoomCorrection(key);
            return;
        }
        bool ok = await _app.Confirm.ConfirmAsync("Remove discovered room",
            $"Remove room {key} '{DiscoveredRecordStore.NameOf(record)}' from the rooms discovered in play? "
            + "It leaves the map when the game data is next loaded, and is found again when walked into, "
            + "while discovery is on.", "Remove");
        if (ok && _app.Discovered.RemoveRoom(key)) _app.RoomGraph.RemoveDiscoveredRoom(key);
    }
}
