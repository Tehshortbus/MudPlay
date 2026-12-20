using System.Text.Json.Nodes;
using MudPlay.Game.Map;

namespace MudPlay.Services;

// The way back out of a room walked into (user, 2026-12-20): a new room's exit opposite
// the one walked in by is taken to lead back to the room left, until somebody walks it.
// A row lists such exits in its Assumed column ("e se"); walking one settles it.
public sealed partial class DiscoveredRecordStore
{
    public const string AssumedColumn = "Assumed";

    public static IReadOnlySet<Direction> AssumedDirections(string? text)
    {
        HashSet<Direction> dirs = new();
        if (text is null) return dirs;
        foreach (string token in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (DirectionExtensions.TryFromToken(token, out Direction d)) dirs.Add(d);
        return dirs;
    }

    public static IReadOnlySet<Direction> AssumedOf(JsonObject row) =>
        AssumedDirections(row[AssumedColumn] is JsonValue v && v.TryGetValue(out string? s) ? s : null);

    public static void SetAssumed(JsonObject row, Direction dir, bool assumed)
    {
        HashSet<Direction> dirs = new(AssumedOf(row));
        if (!(assumed ? dirs.Add(dir) : dirs.Remove(dir))) return;
        if (dirs.Count == 0) row.Remove(AssumedColumn);
        else row[AssumedColumn] = string.Join(' ', dirs.Order().Select(d => d.ToToken()));
    }

    // At a set load: rooms saved before ways back were assumed (or a room walked into
    // again by another way). A new room's exit to an unvisited room only it leads to,
    // where exactly one room was walked into it the other way, is taken to lead back
    // there, and the unvisited room goes.
    private void AssumeWaysBack()
    {
        int linked = 0;
        Change(_files[RoomsTable], rows =>
        {
            linked = AssumeWaysBack(rows);
            return linked > 0;
        });
        if (linked > 0)
            _log?.Info(LogCategory, $"{linked} exit(s) of rooms discovered in '{_set}' taken to lead back the way they were walked into, until walked.");
    }

    private static int AssumeWaysBack(List<JsonObject> rows)
    {
        Dictionary<RoomKey, JsonObject> byKey = new();
        foreach (JsonObject row in rows)
            if (TryRoomKeyOf(row, out RoomKey key)) byKey[key] = row;
        HashSet<RoomKey> gone = new();
        int linked = 0;
        foreach ((RoomKey room, JsonObject row) in byKey)
        {
            if (KindOf(row) != NewRoom || gone.Contains(room)) continue;
            foreach (Direction dir in ExitDirections)
            {
                if (WalkedTarget(row, dir) is not { } stub || gone.Contains(stub)
                    || !byKey.TryGetValue(stub, out JsonObject? stubRow) || KindOf(stubRow) != UnvisitedRoom
                    || RoomGraphManager.EnteredBy(stubRow).Any(e => e.From != room))
                    continue;
                Direction into = dir.Opposite();
                HashSet<RoomKey> from = new();
                foreach ((RoomKey other, JsonObject otherRow) in byKey)
                    if (other != room && KindOf(otherRow) != UnvisitedRoom && WalkedTarget(otherRow, into) == room)
                        from.Add(other);
                foreach ((RoomKey other, Direction d, string? command) in RoomGraphManager.EnteredBy(row))
                    if (d == into && command is null && other != room) from.Add(other);
                if (from.Count != 1) continue;
                row[Column(dir)] = Cell(from.Single());
                SetAssumed(row, dir, true);
                gone.Add(stub);
                linked++;
            }
        }
        rows.RemoveAll(r => TryRoomKeyOf(r, out RoomKey k) && gone.Contains(k));
        return linked;
    }

    // Where a row's plain exit dir leads, walked: not assumed, not taken by a command.
    private static RoomKey? WalkedTarget(JsonObject row, Direction dir) =>
        row[Column(dir)] is JsonValue v && v.TryGetValue(out string? cell) && CommandOf(cell) is null
        && !AssumedOf(row).Contains(dir) && RoomKey.TryParseWire(cell, out RoomKey to) ? to : null;
}
