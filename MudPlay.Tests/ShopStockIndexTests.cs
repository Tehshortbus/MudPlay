using System.IO;
using System.Linq;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

public sealed class ShopStockIndexTests : IDisposable
{
    private readonly string _root;

    public ShopStockIndexTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "mudplay-shopstock-tests-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* best-effort */ }
    }

    // Shop 3 stocks items 175 & 176; shop 5 stocks 176 & 64 (176 is sold by
    // two shops). Shop 8 has only empty (0) slots — proves 0 is skipped and a
    // stock-less shop is never indexed. Extra Item-N columns beyond those set
    // are simply absent (mirrors the real MDB export's sparse tail).
    private const string ShopsJson = """
        [
          { "Number": 3, "Name": "General Store", "Item-0": 175, "Item-1": 176, "Item-2": 0 },
          { "Number": 5, "Name": "Sword Shop",    "Item-0": 176, "Item-1": 64,  "Item-2": 0 },
          { "Number": 8, "Name": "Empty Stall",   "Item-0": 0,   "Item-1": 0 }
        ]
        """;

    private ShopStockIndex NewIndex(string set = "alpha", string json = ShopsJson)
    {
        Directory.CreateDirectory(Path.Combine(_root, set));
        File.WriteAllText(Path.Combine(_root, set, "Shops.json"), json);
        GameDataCache cache = new(_root);
        cache.SwitchSet(set);
        ShopStockIndex index = new(cache);
        index.OnActiveSetChanged(set);
        return index;
    }

    // The Blue Tower's bracer shop lists the darkwood ring with a restock chance of 8: one
    // comes back in about twelve tries, a try every 163 minutes. A slot at 100 always
    // restocks; one with no cap, time or amount holds only what a player sold the shop.
    [Fact]
    public void ShopsRestocking_IsOnlyTheShopsWhoseSlotAlwaysRestocks_InARealmThatHasThem()
    {
        const string shops = """
            [
              { "Number": 171, "Name": "Bracers", "In Game": 1, "Item-0": 474, "Max-0": 10, "Time-0": 163, "Amount-0": 1, "%-0": 8 },
              { "Number": 3, "Name": "General Store", "In Game": 1,
                "Item-0": 191, "Max-0": 5, "Time-0": 60, "Amount-0": 1, "%-0": 100,
                "Item-1": 474, "Max-1": 0, "Time-1": 0, "Amount-1": 0, "%-1": 0 },
              { "Number": 9, "Name": "Closed Stall", "In Game": 0, "Item-0": 191, "Max-0": 5, "Time-0": 60, "Amount-0": 1, "%-0": 100 }
            ]
            """;
        ShopStockIndex s = NewIndex(json: shops);

        Assert.Equal(new[] { 3, 171 }, s.ShopsSelling(474).OrderBy(n => n).ToArray());
        Assert.Empty(s.ShopsRestocking(474));
        Assert.Equal(new[] { 3 }, s.ShopsRestocking(191));
    }

    [Fact]
    public void ShopsSelling_SingleShopItem_ReturnsThatShop()
    {
        ShopStockIndex s = NewIndex();
        Assert.Equal(new[] { 3 }, s.ShopsSelling(175));
        Assert.Equal(new[] { 5 }, s.ShopsSelling(64));
    }

    [Fact]
    public void ShopsSelling_ItemInTwoShops_ReturnsBoth()
    {
        ShopStockIndex s = NewIndex();
        Assert.Equal(new[] { 3, 5 }, s.ShopsSelling(176).OrderBy(n => n).ToArray());
    }

    [Fact]
    public void ShopsSelling_UnstockedItem_ReturnsEmpty()
    {
        ShopStockIndex s = NewIndex();
        Assert.Empty(s.ShopsSelling(9999));
        Assert.False(s.AnyShopSells(9999));
    }

    [Fact]
    public void AnyShopSells_StockedItem_True()
    {
        ShopStockIndex s = NewIndex();
        Assert.True(s.AnyShopSells(176));
    }

    [Fact]
    public void ZeroSlot_IsNotIndexedAsItem()
    {
        ShopStockIndex s = NewIndex();
        // The 0 sentinel must never become a stocked "item 0".
        Assert.False(s.AnyShopSells(0));
    }

    [Fact]
    public void ActiveSetChanged_ToNull_ClearsIndex()
    {
        ShopStockIndex s = NewIndex();
        Assert.True(s.AnyShopSells(176));

        s.OnActiveSetChanged(null);

        Assert.False(s.AnyShopSells(176));
        Assert.Empty(s.ShopsSelling(176));
    }

    // Chest Offload names a shop by its own name in the table: one no room of the map
    // names (report paradigm-20261101-080712, the data's shop 321 in no room) was a
    // bare "Shop #321".
    [Fact]
    public void ShopName_IsTheTablesName_AndGoesWithTheSet()
    {
        ShopStockIndex s = NewIndex();
        Assert.Equal("Sword Shop", s.ShopName(5));
        Assert.Null(s.ShopName(99));

        s.OnActiveSetChanged(null);

        Assert.Null(s.ShopName(5));
    }
}
