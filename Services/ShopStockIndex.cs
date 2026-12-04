using System.Collections.Generic;
using System.Text.Json;

namespace MudPlay.Services;

// In-memory reverse index of Shops.json for the active game-data set: item id →
// the set of shop Numbers that stock it. Backs the item record's "Auto-obtain
// for path" flag — when the walker plans a route through an (Item: N) /
// (Ticket: N) gate whose item we don't carry, PathItemShopRouter asks this
// index which shops sell it, joins those against the live room graph, and
// detours to the nearest one.
//
// A shop "sells" an item when the id appears in any of its twenty
// Item-0..Item-19 stock slots. That is the authoritative stock list — reading
// it sidesteps the buy/sell-flag ambiguity of the Items.json Obtained From
// string.
//
// Level / class gates (MinLVL / MaxLVL / ClassRest) are deliberately NOT read:
// in the shipped 1.11p set they carry no meaningful buy restriction (only
// trainer shops gate, and those don't stock path items), and a genuinely
// refused buy is handled gracefully by the router's buy-timeout rather than
// pre-filtered here.
//
// Mirrors ItemNameStore: subscribes to GameDataCache.ActiveSetChanged, reads
// the table once, builds the index, and evicts it.
public sealed class ShopStockIndex
{
    private const int StockSlots = 20;
    private static readonly string[] ItemFields = NumberedFields.Of("Item-", StockSlots);
    private static readonly string[] MaxFields = NumberedFields.Of("Max-", StockSlots);
    private static readonly string[] TimeFields = NumberedFields.Of("Time-", StockSlots);
    private static readonly string[] AmountFields = NumberedFields.Of("Amount-", StockSlots);
    private static readonly string[] ChanceFields = NumberedFields.Of("%-", StockSlots);

    private readonly GameDataCache _cache;
    private readonly LogService? _log;
    private readonly Dictionary<int, HashSet<int>> _shopsByItem = new();
    private readonly Dictionary<int, HashSet<int>> _restockingByItem = new();
    private readonly Dictionary<int, string> _nameByShop = new();

    // Set the index was last built from, or null if empty.
    public string? ActiveSet { get; private set; }

    // The load of the set whose stock is in place; none while the index is being
    // rebuilt. The cache's load moves before the handler that rebuilds this runs, so
    // something asked in that moment that builds from the stock and keeps the result
    // for the cache's load checks this first. Written and read on the thread that
    // switches the set.
    public GameDataCache.Load LoadedFor { get; private set; }

    public ShopStockIndex(GameDataCache cache) : this(cache, log: null) { }

    public ShopStockIndex(GameDataCache cache, LogService? log)
    {
        ArgumentNullException.ThrowIfNull(cache);
        _cache = cache;
        _log = log;
    }

    // Shop Numbers that stock itemId, or an empty collection when nothing in the
    // active set sells it. The returned collection is a live view of the index —
    // callers read it, never mutate it.
    public IReadOnlyCollection<int> ShopsSelling(int itemId)
        => _shopsByItem.TryGetValue(itemId, out HashSet<int>? shops)
            ? shops
            : Array.Empty<int>();

    // Of those, the shops that restock itemId by themselves for certain: a slot with a
    // cap, a restock time and amount, and a chance of 100, in a shop the realm has in
    // play (GAME_MECHANICS "Shop stock & restock data"). A slot that trickles (a chance
    // under 100: the Blue Tower's darkwood ring comes back one in twelve tries, a try
    // every 163 minutes) or never restocks holds the item only now and then, or only
    // once a player has sold it one, so nothing that has to have the item counts on it.
    public IReadOnlyCollection<int> ShopsRestocking(int itemId)
        => _restockingByItem.TryGetValue(itemId, out HashSet<int>? shops)
            ? shops
            : Array.Empty<int>();

    // The shop's own name in the table, for a shop no room of the map names it by.
    public string? ShopName(int shop) => _nameByShop.GetValueOrDefault(shop);

    // True when at least one shop in the active set stocks the item.
    public bool AnyShopSells(int itemId) => _shopsByItem.ContainsKey(itemId);

    // Reload the index from setName's Shops.json. Pass null to clear. Wired by
    // AppServices to GameDataCache.ActiveSetChanged.
    public void OnActiveSetChanged(string? setName)
    {
        GameDataCache.Load load = _cache.ActiveLoad;
        LoadedFor = GameDataCache.Load.None;
        _shopsByItem.Clear();
        _restockingByItem.Clear();
        _nameByShop.Clear();
        ActiveSet = setName;

        if (string.IsNullOrWhiteSpace(setName))
        {
            LoadedFor = load;
            _log?.Info("ShopStockIndex", "No active set; cleared.");
            return;
        }

        GameTable? doc = _cache.GetTable("Shops");
        if (doc is null)
        {
            LoadedFor = load;
            _log?.Info("ShopStockIndex", $"Active set '{setName}' has no Shops.json; empty.");
            return;
        }

        int stockedShops = 0;
        foreach (GameRow row in doc.Rows)
        {
            if (!TryReadInt(row, "Number", out int shopNumber) || shopNumber <= 0)
                continue;
            if (row.TryGetProperty("Name", out GameValue name) && name.ValueKind == JsonValueKind.String
                && name.GetString() is { Length: > 0 } shopName)
                _nameByShop[shopNumber] = shopName;

            // A set with no In Game column has every shop in play.
            bool inPlay = !TryReadInt(row, "In Game", out int inGame) || inGame != 0;
            bool stockedAny = false;
            for (int slot = 0; slot < StockSlots; slot++)
            {
                if (!TryReadInt(row, ItemFields[slot], out int itemId) || itemId <= 0)
                    continue;
                if (!_shopsByItem.TryGetValue(itemId, out HashSet<int>? set))
                    _shopsByItem[itemId] = set = new HashSet<int>();
                set.Add(shopNumber);
                stockedAny = true;
                if (inPlay
                    && TryReadInt(row, MaxFields[slot], out int max) && max > 0
                    && TryReadInt(row, TimeFields[slot], out int time) && time > 0
                    && TryReadInt(row, AmountFields[slot], out int amount) && amount > 0
                    && TryReadInt(row, ChanceFields[slot], out int chance) && chance >= 100)
                {
                    if (!_restockingByItem.TryGetValue(itemId, out HashSet<int>? sure))
                        _restockingByItem[itemId] = sure = new HashSet<int>();
                    sure.Add(shopNumber);
                }
            }
            if (stockedAny) stockedShops++;
        }

        _cache.EvictTable("Shops");
        LoadedFor = load;

        _log?.Info("ShopStockIndex",
            $"Indexed {_shopsByItem.Count} stocked item(s) across {stockedShops} shop(s) from '{setName}'.");

    }

    private static bool TryReadInt(GameRow row, string property, out int value)
    {
        value = 0;
        return row.TryGetProperty(property, out GameValue el)
            && el.ValueKind == JsonValueKind.Number
            && el.TryGetInt32(out value);
    }
}
