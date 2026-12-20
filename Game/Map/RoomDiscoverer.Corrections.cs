using System.Text.Json.Nodes;
using MudPlay.Services;

namespace MudPlay.Game.Map;

// Corrections the user makes by hand to the game data's rooms, and the undoing of
// any correction (user, 2026-12-20). The game data is the truth a correction is laid
// over: a correction is kept, and used, when the data is imported again, so taking
// one away puts the imported room back in its place at once.
//
// A shop found in a room of the game data that had none is a correction too: the
// shop's row, and the room saved as corrected to name it. Undoing the room takes its
// shop with it, since the game data's room has none; undoing the shop gives the room
// back the game data's shop, and the room's correction goes too when nothing else of
// it differs from the data.
public sealed partial class RoomDiscoverer
{
    // Columns that are never a difference from the game data: the room's key, and what
    // a corrected row carries besides the room's own columns.
    private static readonly HashSet<string> CorrectionBookkeeping = new(StringComparer.OrdinalIgnoreCase)
        { "Discovered", "EnteredBy", "Map Number", "Room Number" };

    // The row a correction of the room starts from: its correction when it has one,
    // else the game data's own row. Null for a room the game data doesn't import (a
    // room discovered in play is edited as discovered, not corrected).
    public JsonObject? CorrectionOf(RoomKey key)
    {
        if (_store.FindRoom(key) is { } held)
            return DiscoveredRecordStore.KindOf(held) == DiscoveredRecordStore.CorrectedRoom ? (JsonObject)held.DeepClone() : null;
        return _store.ImportedRoomRow(key);
    }

    // Save the columns changed over the room's correction (or the game data's row),
    // and put the room into the graph as corrected. A correction left the same as the
    // data is undone instead.
    public bool SaveCorrection(RoomKey key, IReadOnlyDictionary<string, JsonNode?> changed)
    {
        if (CorrectionOf(key) is not { } row || !_ensureSet()) return false;
        foreach ((string column, JsonNode? value) in changed)
            if (value is null) row.Remove(column);
            else row[column] = value.DeepClone();
        row["Map Number"] = key.Map;
        row["Room Number"] = key.Room;
        row["Discovered"] = DiscoveredRecordStore.CorrectedRoom;
        if (SameAsImported(row)) return UndoRoomCorrection(key);
        if (!_store.PutRooms([row])) return false;
        _graph.PutDiscoveredRooms([row]);
        _log?.Info(LogSource, $"room {key} '{DiscoveredRecordStore.NameOf(row)}' corrected by hand: "
            + string.Join(", ", changed.Select(c => $"{c.Key} = {c.Value?.ToJsonString() ?? "(cleared)"}")) + ".");
        return true;
    }

    // Take the room's correction away, with the shop correction it names: the game
    // data's own room stands in its place from now on.
    public bool UndoRoomCorrection(RoomKey key)
    {
        if (_store.FindRoom(key) is not { } held || DiscoveredRecordStore.KindOf(held) != DiscoveredRecordStore.CorrectedRoom)
            return false;
        foreach (JsonObject shop in _store.Rows(DiscoveredRecordStore.ShopsTable).ToList())
            if (DiscoveredRecordStore.IsCorrection(shop) && DiscoveredRecordStore.IsAssignedTo(shop, key)
                && DiscoveredRecordStore.NumberOf(shop) is int number)
                _store.RemoveShop(number);
        if (!_store.RemoveRoom(key)) return false;
        // The rooms not yet walked that only exits of the correction led to go with it.
        foreach (JsonObject row in _store.Rows(DiscoveredRecordStore.RoomsTable).ToList())
            if (DiscoveredRecordStore.KindOf(row) == DiscoveredRecordStore.UnvisitedRoom
                && DiscoveredRecordStore.TryRoomKeyOf(row, out RoomKey stub)
                && RoomGraphManager.EnteredBy(row).ToList() is { Count: > 0 } ways && ways.All(w => w.From == key)
                && _store.RemoveRoom(stub))
                _graph.RemoveDiscoveredRoom(stub);
        if (_store.ImportedRoomRow(key) is { } imported) _graph.PutDiscoveredRooms([imported]);
        else _graph.RemoveDiscoveredRoom(key);
        _log?.Info(LogSource, $"room {key}'s correction undone: the game data's room is used again.");
        return true;
    }

    // Take a shop correction away: each room it is in gets the game data's shop back,
    // and loses its correction when that leaves it the same as the data.
    public bool UndoShopCorrection(int number)
    {
        if (_store.FindShop(number) is not { } shop || !DiscoveredRecordStore.IsCorrection(shop)) return false;
        List<RoomKey> rooms = _store.Rows(DiscoveredRecordStore.RoomsTable)
            .Where(r => DiscoveredRecordStore.KindOf(r) == DiscoveredRecordStore.CorrectedRoom
                && r["Shop"] is JsonValue v && v.TryGetValue(out int held) && held == number)
            .Select(r => DiscoveredRecordStore.TryRoomKeyOf(r, out RoomKey k) ? k : (RoomKey?)null)
            .OfType<RoomKey>()
            .ToList();
        if (!_store.RemoveShop(number)) return false;
        foreach (RoomKey key in rooms)
        {
            JsonObject? imported = _store.ImportedRoomRow(key);
            JsonNode? dataShop = imported?["Shop"]?.DeepClone();
            SaveCorrection(key, new Dictionary<string, JsonNode?> { ["Shop"] = dataShop ?? JsonValue.Create(0) });
        }
        _log?.Info(LogSource, $"shop #{number}'s correction undone.");
        return true;
    }

    // Save the columns changed over a shop correction.
    public bool SaveShopCorrection(int number, IReadOnlyDictionary<string, JsonNode?> changed)
    {
        if (_store.FindShop(number) is not { } shop || !DiscoveredRecordStore.IsCorrection(shop) || changed.Count == 0) return false;
        return _store.ChangeShop(number, row =>
        {
            foreach ((string column, JsonNode? value) in changed)
                if (value is null) row.Remove(column);
                else row[column] = value.DeepClone();
            return true;
        }, "corrected by hand: " + string.Join(", ", changed.Select(c => $"{c.Key} = {c.Value?.ToJsonString() ?? "(cleared)"}")));
    }

    // The columns a corrected row says otherwise than the game data's own row; all of
    // them with no imported row. A column the data leaves blank reads the same as one
    // it holds as 0 or "".
    public static IReadOnlyList<string> DiffersFrom(JsonObject corrected, JsonObject? imported) =>
        corrected.Select(c => c.Key).Concat(imported?.Select(c => c.Key) ?? [])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(column => !CorrectionBookkeeping.Contains(column)
                && !JsonNode.DeepEquals(Blank(corrected[column]), Blank(imported?[column])))
            .ToList();

    private bool SameAsImported(JsonObject row) =>
        DiscoveredRecordStore.TryRoomKeyOf(row, out RoomKey key) && _store.ImportedRoomRow(key) is { } imported
        && DiffersFrom(row, imported).Count == 0;

    private static JsonNode? Blank(JsonNode? value) => value switch
    {
        JsonValue v when v.TryGetValue(out long n) && n == 0 => null,
        JsonValue v when v.TryGetValue(out string? s) && string.IsNullOrEmpty(s) => null,
        _ => value,
    };
}
