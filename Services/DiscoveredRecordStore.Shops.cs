using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MudPlay.Game.GameData;
using MudPlay.Game.Map;
using MudPlay.Models.GameData;

namespace MudPlay.Services;

// The shops discovered in play, in discovered_shops.json: rows of the Shops table's
// own shape. A shop is tied to its room two ways, as the game data ties one: its
// `Assigned To` ("Room 1/297") and the room's Shop column, the shop's number. A
// shop's name is its room's, which other shops can share, so shops are told apart
// by their room, never by name.
public sealed partial class DiscoveredRecordStore
{
    public const string ShopsTable = "Shops";

    // The game data's shop types (GAME_MECHANICS "Shop stock & restock data").
    public const int MerchantShopType = 10;
    public const int TrainerShopType = 8;

    // A trainer the user marked (user, 2026-12-20): its fee was never seen, so what it
    // charges is unknown, never priced as if it had no markup.
    public static bool TrainerFeeUnknown(int shopNumber, int shopType) =>
        shopType == TrainerShopType && shopNumber >= FirstNumber;

    // A shop row holds twenty stock slots (Item-N, Max-N, ...).
    public const int ShopSlots = 20;

    public static string AssignedTo(RoomKey room) => $"Room {room.Map}/{room.Room}";

    public static bool IsAssignedTo(JsonObject shop, RoomKey room) =>
        shop["Assigned To"] is JsonValue v && v.TryGetValue(out string? text)
        && ShopRoomParser.ParseRooms(text).Contains((room.Map, room.Room));

    // The discovered shop of a room, if it has one.
    public JsonObject? FindShop(RoomKey room) => Rows(ShopsTable).FirstOrDefault(s => IsAssignedTo(s, room));

    public JsonObject? FindShop(int number) => Rows(ShopsTable).FirstOrDefault(s => NumberOf(s) == number);

    // A new shop row for room, numbered clear of taken (the Shops table's numbers).
    // Null when the room has one already, or the file can't be written.
    public int? AddShop(RoomKey room, string name, IReadOnlyDictionary<string, JsonNode?> fields, IReadOnlyCollection<int> taken)
    {
        if (!_files.TryGetValue(ShopsTable, out TableFile? file)) return null;
        int? added = null;
        Change(file, rows =>
        {
            if (rows.Any(r => IsAssignedTo(r, room))) return false;
            int number = FreeNumber(rows, taken);
            JsonObject row = new()
            {
                ["Number"] = number,
                ["Name"] = name,
                ["Assigned To"] = AssignedTo(room),
                ["In Game"] = 1,
                ["Markup%"] = 0,
            };
            foreach ((string field, JsonNode? value) in fields) row[field] = value?.DeepClone();
            rows.Add(row);
            added = number;
            return true;
        });
        if (added is int n) _log?.Info(LogCategory, $"discovered shop #{n} '{name}' in {room}: {Fields(fields)}.");
        return added;
    }

    // Change the discovered shop numbered number; change says whether it did.
    public bool ChangeShop(int number, Func<JsonObject, bool> change, string why)
    {
        if (!_files.TryGetValue(ShopsTable, out TableFile? file)) return false;
        bool wrote = Change(file, rows => rows.FirstOrDefault(r => NumberOf(r) == number) is { } row && change(row));
        if (wrote) _log?.Info(LogCategory, $"discovered shop #{number} {why}.");
        return wrote;
    }

    public bool RemoveShop(int number)
    {
        if (!_files.TryGetValue(ShopsTable, out TableFile? file)) return false;
        bool wrote = Change(file, rows => rows.RemoveAll(r => NumberOf(r) == number) > 0);
        if (wrote) _log?.Info(LogCategory, $"discovered shop #{number} removed from '{_set}'.");
        return wrote;
    }

    // The slot holding item in a shop row, or the first free one; null when the
    // twenty are full.
    public static int? SlotFor(JsonObject shop, int item)
    {
        int? free = null;
        for (int i = 0; i < ShopSlots; i++)
        {
            int held = shop[$"Item-{i}"] is JsonValue v && v.TryGetValue(out int n) ? n : 0;
            if (held == item) return i;
            if (held == 0) free ??= i;
        }
        return free;
    }

    // A room the client numbered has taken another key (the game's number, or the
    // data room it was folded into): its shop goes with it.
    private void RepointShops(RoomKey from, RoomKey to)
    {
        if (!_files.TryGetValue(ShopsTable, out TableFile? file) || !file.Rows.Any(s => IsAssignedTo(s, from))) return;
        Change(file, rows =>
        {
            foreach (JsonObject shop in rows.Where(s => IsAssignedTo(s, from)))
                shop["Assigned To"] = ((string?)shop["Assigned To"])!.Replace(AssignedTo(from), AssignedTo(to), StringComparison.Ordinal);
            return true;
        });
        _log?.Info(LogCategory, $"the discovered shop of room {from} is now {to}'s.");
    }

    // At a set load: a shop the import gives a discovered shop's room stands in its
    // place (one that corrects a room of the game data stays, and is used), and a discovered shop whose number the import has come to use is given
    // a free one, its rooms' Shop column with it.
    private void ReconcileShops()
    {
        string dir = _setDirFor(_set!);
        Dictionary<RoomKey, int> roomShops = ImportedRoomShops(dir);
        IReadOnlySet<int> numbers = ImportedOf(dir, ShopsTable)?.Numbers ?? new HashSet<int>();
        List<string> dropped = new();
        List<(int From, int To)> renumbered = new();
        Change(_files[ShopsTable], rows =>
        {
            dropped.Clear();
            renumbered.Clear();
            for (int i = rows.Count - 1; i >= 0; i--)
                if (!IsCorrection(rows[i]) && RoomsOf(rows[i]).Any(roomShops.ContainsKey))
                {
                    dropped.Add($"#{NumberOf(rows[i])} '{NameOf(rows[i])}'");
                    rows.RemoveAt(i);
                }
            foreach (JsonObject row in rows)
                if (NumberOf(row) is int n && numbers.Contains(n))
                {
                    int free = FreeNumber(rows, numbers);
                    row["Number"] = free;
                    renumbered.Add((n, free));
                }
            return dropped.Count > 0 || renumbered.Count > 0;
        });
        if (dropped.Count > 0)
            _log?.Info(LogCategory, $"'{_set}' imports a shop for the rooms of {dropped.Count} discovered shop(s), dropped "
                + $"from its discovered file: {string.Join(", ", dropped)}.");
        foreach ((int from, int to) in renumbered)
        {
            ChangeRoomShops(from, to);
            _log?.Info(LogCategory, $"discovered shop #{from} in '{_set}' renumbered {to}: the import uses its number.");
        }
    }

    // Every discovered room whose Shop column is from takes to.
    private void ChangeRoomShops(int from, int to)
    {
        if (!_files.TryGetValue(RoomsTable, out TableFile? rooms)) return;
        Change(rooms, rows =>
        {
            bool any = false;
            foreach (JsonObject row in rows.Where(r => ShopOf(r) == from))
            {
                row["Shop"] = to;
                any = true;
            }
            return any;
        });
    }

    // A shop found in a room of the game data that had none (user, 2026-12-20).
    public static bool IsCorrection(JsonObject shop) =>
        shop["Discovered"] is JsonValue v && v.TryGetValue(out string? kind) && kind == CorrectedRoom;

    private static int ShopOf(JsonObject room) => room["Shop"] is JsonValue v && v.TryGetValue(out int n) ? n : 0;

    private static IEnumerable<RoomKey> RoomsOf(JsonObject shop) =>
        shop["Assigned To"] is JsonValue v && v.TryGetValue(out string? text)
            ? ShopRoomParser.ParseRooms(text).Select(r => new RoomKey(r.Map, r.Room))
            : [];

    // Shops carried to another set with the rooms they are in: one whose room the
    // destination has a shop for already (its import's or one discovered there) is
    // left out, and one whose number is taken there is given a free one, the
    // destination's discovered rooms' Shop column with it.
    private static (int Added, int Skipped) MergeShops(string sourceDir, string destDir)
    {
        string from = FileFor(sourceDir, ShopsTable)!, to = FileFor(destDir, ShopsTable)!;
        if (!File.Exists(from)) return (0, 0);
        List<JsonObject> incoming = ReadRows(from);
        if (incoming.Count == 0) return (0, 0);
        Dictionary<RoomKey, int> roomShops = ImportedRoomShops(destDir);
        IReadOnlySet<int> numbers = ImportedOf(destDir, ShopsTable)?.Numbers ?? new HashSet<int>();
        Directory.CreateDirectory(destDir);
        List<(int From, int To)> renumbered = new();
        int added = 0, skipped = 0;
        using (SharedFileWrite.Hold(to, out _))
        {
            List<JsonObject> rows = File.Exists(to) ? ReadRows(to) : new();
            foreach (JsonObject shop in incoming)
            {
                List<RoomKey> its = RoomsOf(shop).ToList();
                if (its.Count == 0 || its.Any(roomShops.ContainsKey) || rows.Any(r => its.Any(k => IsAssignedTo(r, k))))
                {
                    skipped++;
                    continue;
                }
                JsonObject copy = (JsonObject)shop.DeepClone();
                if (NumberOf(copy) is not int n || numbers.Contains(n) || rows.Any(r => NumberOf(r) == n))
                {
                    int free = FreeNumber(rows, numbers);
                    if (NumberOf(copy) is int old) renumbered.Add((old, free));
                    copy["Number"] = free;
                }
                rows.Add(copy);
                added++;
            }
            WriteRows(to, rows);
        }
        if (renumbered.Count > 0 && FileFor(destDir, RoomsTable) is { } roomsFile && File.Exists(roomsFile))
        {
            using IDisposable hold = SharedFileWrite.Hold(roomsFile, out _);
            List<JsonObject> rooms = ReadRows(roomsFile);
            foreach (JsonObject room in rooms)
                if (renumbered.FirstOrDefault(r => r.From == ShopOf(room)) is { To: > 0 } move)
                    room["Shop"] = move.To;
            WriteRows(roomsFile, rooms);
        }
        return (added, skipped);
    }

    // The Shop column of each room imported into setDir that has a shop.
    private static Dictionary<RoomKey, int> ImportedRoomShops(string setDir)
    {
        Dictionary<RoomKey, int> shops = new();
        if (ImportedFile(setDir, RoomsTable) is not { } path) return shops;
        try
        {
            using FileStream file = File.OpenRead(path);
            foreach (GameRow row in GameTableReader.Read(file).Rows)
                if (row.TryGetProperty("Map Number", out GameValue m) && m.TryGetInt32(out int map)
                    && row.TryGetProperty("Room Number", out GameValue r) && r.TryGetInt32(out int number)
                    && row.TryGetProperty("Shop", out GameValue s) && s.TryGetInt32(out int shop) && shop > 0)
                    shops[new RoomKey(map, number)] = shop;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // An import that can't be read gives no room a shop; the discovered shops stand.
        }
        return shops;
    }

    private static string Fields(IReadOnlyDictionary<string, JsonNode?> fields) =>
        string.Join(", ", fields.Select(f => $"{f.Key} = {f.Value?.ToJsonString() ?? "(cleared)"}"));

    // The listed price of a stock row as an item's Price and Currency (0 copper to
    // 4 the fifth coin), read off its coin word; null when it can't be read.
    public static (int Price, int Currency)? PriceOf(string listed, Func<string, string> canonicalCoin)
    {
        string text = listed.Trim();
        if (string.Equals(text, "Free", StringComparison.OrdinalIgnoreCase)) return (0, 0);
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length < 2 || !int.TryParse(words[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int amount))
            return null;
        int? currency = canonicalCoin(words[1]) switch
        {
            "copper" => 0,
            "silver" => 1,
            "gold" => 2,
            "platinum" => 3,
            "runic" => 4,
            _ => null,
        };
        return currency is int c ? (amount, c) : null;
    }
}
