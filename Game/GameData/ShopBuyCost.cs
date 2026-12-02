using MudPlay.Game.Calculators;
using MudPlay.Services;

namespace MudPlay.Game.GameData;

// What one copy of an item costs at a shop that stocks it, in whole copper: the shop's
// slot priced with its markup and the buyer's charm, rounded up as the game charges.
// One figure for every place that prices a buy ahead of making it (a route card, a
// path item's affordability, a quest run's disclosed purchases).
public static class ShopBuyCost
{
    // Null when the set has no such shop, or the shop doesn't stock the item.
    public static long? Of(GameDataCache data, int shop, int itemId, int charm)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (shop <= 0 || ShopInventoryReader.Read(data, shop) is not { } def) return null;
        foreach (ShopStockEntry entry in def.Stock)
            if (entry.ItemId == itemId)
                return (long)Math.Ceiling(ShopPriceCalculator.BuyCopper(entry.BaseCopper, def.MarkupPercent, charm));
        return null;
    }
}
