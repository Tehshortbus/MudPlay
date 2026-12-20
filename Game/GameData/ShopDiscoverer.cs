using System.Text.Json.Nodes;
using MudPlay.Game.Inventory;
using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.Game.GameData;

// Shops and trainers the game data lacks, kept with the shops discovered in play
// (DiscoveredRecordStore.Shops.cs):
//   * a shop's `list` readout, in a room the tracker is sure of, is what the room
//     sells: an item it lists that no record names is discovered with the price it
//     is listed at, the room is made a shop when the data has none for it, and a
//     discovered shop takes in what it lists that it didn't hold. A shop of the
//     imported data is left as it is, a listed item it lacks only logged.
//   * a trainer is marked by the user, with the levels it trains (user, 2026-12-19),
//     as the game data has one: a shop of type 8 with MinLVL / MaxLVL.
// A discovered shop is priced with no markup, so an item's price is what the shop
// lists it at: what a shop adds to an item's price is in no listing.
public sealed class ShopDiscoverer
{
    private const string LogSource = DiscoveredRecordStore.LogCategory;

    // `list` cuts an item's name to 29 characters (GAME_MECHANICS "`list` — live shop
    // stock readout"), so a name that long may be the start of a longer one.
    private const int ListedNameWidth = 29;

    private readonly DiscoveredRecordStore _store;
    private readonly GameDataCache _cache;
    private readonly RoomTracker _tracker;
    private readonly RoomGraphManager _graph;
    private readonly DiscoveryWatcher _items;
    private readonly Func<string, string> _canonicalCoin;
    private readonly Func<RoomKey, int, bool> _markRoomShop;
    private readonly Func<bool> _enabled;
    private readonly Func<bool> _ensureSet;
    private readonly Action<string> _notice;
    private readonly LogService? _log;

    public ShopDiscoverer(
        DiscoveredRecordStore store,
        GameDataCache cache,
        RoomTracker tracker,
        RoomGraphManager graph,
        DiscoveryWatcher items,
        Func<string, string> canonicalCoin,
        Func<RoomKey, int, bool> markRoomShop,
        Func<bool> enabled,
        Func<bool> ensureSet,
        Action<string> notice,
        LogService? log = null)
    {
        _store = store;
        _cache = cache;
        _tracker = tracker;
        _graph = graph;
        _items = items;
        _canonicalCoin = canonicalCoin;
        _markRoomShop = markRoomShop;
        _enabled = enabled;
        _ensureSet = ensureSet;
        _notice = notice;
        _log = log;
    }

    // A shop's `list` readout (AutoBuyManager.StockListed).
    public void NoteStock(IReadOnlyList<ShopListParser.StockRow> stock)
    {
        if (stock.Count == 0 || !_enabled() || Here() is not { } room) return;

        List<(int Item, int Quantity, string Name)> listed = new();
        foreach (ShopListParser.StockRow row in stock)
        {
            string name = row.Name.Trim();
            if (name.Length >= ListedNameWidth && _store.Find(DiscoveredRecordStore.ItemsTable, name) is null
                && _cache.FindRowByName(DiscoveredRecordStore.ItemsTable, name) is null)
            {
                _log?.Info(LogSource, $"{room.Key}: '{name}' is listed cut to {ListedNameWidth} characters and no item "
                    + "starts that way; it isn't filed");
                continue;
            }
            Dictionary<string, JsonNode?> fields = new();
            if (DiscoveredRecordStore.PriceOf(row.Price, _canonicalCoin) is { } price)
            {
                fields["Price"] = price.Price;
                fields["Currency"] = price.Currency;
            }
            if (_items.FileItem(name, fields) is int number) listed.Add((number, row.Quantity, name));
        }
        if (listed.Count == 0) return;

        JsonObject? ours = _store.FindShop(room.Key) ?? (room.Shop > 0 ? _store.FindShop(room.Shop) : null);
        if (ours is null && room.Shop > 0)
        {
            NoteImportedShop(room, listed);
            return;
        }
        if (!_ensureSet()) return;
        if (ours is null)
        {
            AddShop(room, listed);
            return;
        }
        if (DiscoveredRecordStore.NumberOf(ours) is not int shop) return;
        List<string> added = new();
        _store.ChangeShop(shop, row =>
        {
            bool any = false;
            foreach ((int item, int quantity, string name) in listed)
            {
                if (DiscoveredRecordStore.SlotFor(row, item) is not int slot) continue;
                bool held = row[$"Item-{slot}"] is JsonValue v && v.TryGetValue(out int n) && n == item;
                int max = row[$"Max-{slot}"] is JsonValue m && m.TryGetValue(out int cap) ? cap : 0;
                if (held && max >= quantity) continue;
                row[$"Item-{slot}"] = item;
                row[$"Max-{slot}"] = Math.Max(max, quantity);
                if (!held) added.Add(name);
                any = true;
            }
            return any;
        }, "took in what its list shows");
        if (room.Shop != shop) _markRoomShop(room.Key, shop);
        if (added.Count > 0) _notice($"[SHOP #{shop} ({room.Name}) NOW SELLS: {string.Join(", ", added)}]");
    }

    private void AddShop(Room room, List<(int Item, int Quantity, string Name)> listed)
    {
        // A shop found in a room of the game data corrects it, and is kept when the data is
        // imported again; one in a room discovered in play is discovered with the room.
        Dictionary<string, JsonNode?> fields = new()
        {
            ["ShopType"] = DiscoveredRecordStore.MerchantShopType,
            ["Discovered"] = _store.FindRoom(room.Key) is { } row && DiscoveredRecordStore.KindOf(row) == DiscoveredRecordStore.NewRoom
                ? DiscoveredRecordStore.NewRoom : DiscoveredRecordStore.CorrectedRoom,
        };
        int slot = 0;
        foreach ((int item, int quantity, _) in listed.Take(DiscoveredRecordStore.ShopSlots))
        {
            fields[$"Item-{slot}"] = item;
            fields[$"Max-{slot}"] = quantity;
            slot++;
        }
        if (listed.Count > DiscoveredRecordStore.ShopSlots)
            _log?.Info(LogSource, $"{room.Key} lists {listed.Count} items; a shop holds {DiscoveredRecordStore.ShopSlots}, "
                + "so the rest aren't filed with it");
        if (_store.AddShop(room.Key, room.Name, fields, DiscoveredRecordStore.TakenNumbers(_cache, DiscoveredRecordStore.ShopsTable))
            is not int shop)
            return;
        _markRoomShop(room.Key, shop);
        _notice($"[NEW SHOP DISCOVERED: {room.Name} (shop #{shop}, {Math.Min(listed.Count, DiscoveredRecordStore.ShopSlots)} "
            + "item(s)), edit shop properties when able]");
    }

    // A shop of the imported data: what it lists that its slots lack is logged,
    // not filed over the data.
    private void NoteImportedShop(Room room, List<(int Item, int Quantity, string Name)> listed)
    {
        if (_cache.FindRowByNumber(DiscoveredRecordStore.ShopsTable, room.Shop) is not { } shop) return;
        HashSet<int> slots = new();
        for (int i = 0; i < DiscoveredRecordStore.ShopSlots; i++)
            if (shop.TryGetProperty($"Item-{i}", out GameValue v) && v.TryGetInt32(out int n) && n > 0) slots.Add(n);
        List<string> missing = listed.Where(l => !slots.Contains(l.Item)).Select(l => l.Name).ToList();
        if (missing.Count > 0)
            _log?.Info(LogSource, $"shop #{room.Shop} of the game data ({room.Key}) lists what its record lacks: "
                + string.Join(", ", missing));
    }

    // The levels the trainer in room trains, when it is one the user marked.
    public (int Min, int Max)? TrainerLevels(RoomKey room) =>
        _store.FindShop(room) is { } shop && IntOf(shop, "ShopType") == DiscoveredRecordStore.TrainerShopType
            ? (IntOf(shop, "MinLVL"), IntOf(shop, "MaxLVL"))
            : null;

    // Only a room discovered in play is marked a trainer: the game data's rooms stay as
    // imported (user, 2026-12-20).
    public bool CanMarkTrainer(RoomKey room) =>
        _store.FindRoom(room) is { } row && DiscoveredRecordStore.KindOf(row) == DiscoveredRecordStore.NewRoom;

    // Mark room a trainer of levels min to max; the message says what was done.
    public (bool Done, string Message) MarkTrainer(RoomKey key, int min, int max)
    {
        if (min < 1 || max < min) return (false, "The levels run from 1 up, the highest no lower than the lowest.");
        if (_graph.GetRoom(key) is not { } room) return (false, "That room isn't on the map.");
        if (!CanMarkTrainer(key))
            return (false, $"{room.Name} is a room of the game data; only a room discovered in play is marked a trainer here.");
        if (!_ensureSet()) return (false, "No game data set can hold it.");
        Dictionary<string, JsonNode?> trainer = new()
        {
            ["ShopType"] = DiscoveredRecordStore.TrainerShopType,
            ["MinLVL"] = min,
            ["MaxLVL"] = max,
            ["ClassRest"] = 0,
            ["Discovered"] = DiscoveredRecordStore.NewRoom,
        };
        int? shop = _store.FindShop(key) is { } ours ? DiscoveredRecordStore.NumberOf(ours) : null;
        if (shop is int number)
            _store.ChangeShop(number, row =>
            {
                foreach ((string field, JsonNode? value) in trainer) row[field] = value?.DeepClone();
                return true;
            }, $"is a trainer of levels {min} to {max}");
        else
            shop = _store.AddShop(key, room.Name, trainer, DiscoveredRecordStore.TakenNumbers(_cache, DiscoveredRecordStore.ShopsTable));
        if (shop is not int marked) return (false, "It couldn't be saved; the program log says why.");
        if (room.Shop != marked) _markRoomShop(key, marked);
        _notice($"[TRAINER MARKED: {room.Name} trains levels {min} to {max}]");
        return (true, $"{room.Name} trains levels {min} to {max}.");
    }

    // Take the trainer mark off room: a shop that sells something stays a shop.
    public (bool Done, string Message) UnmarkTrainer(RoomKey key)
    {
        if (_store.FindShop(key) is not { } shop || DiscoveredRecordStore.NumberOf(shop) is not int number
            || IntOf(shop, "ShopType") != DiscoveredRecordStore.TrainerShopType)
            return (false, "That room isn't a trainer you marked.");
        string name = _graph.GetRoom(key)?.Name ?? key.ToString();
        bool sells = Enumerable.Range(0, DiscoveredRecordStore.ShopSlots).Any(i => IntOf(shop, $"Item-{i}") > 0);
        if (sells)
            _store.ChangeShop(number, row =>
            {
                row["ShopType"] = DiscoveredRecordStore.MerchantShopType;
                row.Remove("MinLVL");
                row.Remove("MaxLVL");
                row.Remove("ClassRest");
                return true;
            }, "is no longer a trainer");
        else
        {
            _store.RemoveShop(number);
            _markRoomShop(key, 0);
        }
        _notice($"[TRAINER UNMARKED: {name}]");
        return (true, $"{name} is no longer a trainer.");
    }

    private Room? Here() =>
        _tracker.State is { Confidence: RoomConfidence.Confirmed, CurrentRoom: { } room } && !_graph.IsUnvisited(room.Key)
            ? room : null;

    private static int IntOf(JsonObject row, string field) =>
        row[field] is JsonValue v && v.TryGetValue(out int n) ? n : 0;
}
