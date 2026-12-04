using System.Text.Json;
using MudPlay.Services;

namespace MudPlay.Game.Inventory;

// Whether `get` will take an item off the floor, by its record (GAME_MECHANICS "`get`
// failure responses"): the engine passes over an item whose Gettable is 0 unless it is
// a gang-house deed (ability 181, GHouseDeed). Scenery, and quest items a script hands
// over, are marked so. A set with no Gettable column says nothing, and counts as
// gettable.
public static class ItemPickup
{
    private const int GHouseDeed = 181;
    private static readonly string[] AbilFields = NumberedFields.Of("Abil-", 20);

    public static bool GetRefuses(GameRow item)
    {
        if (!item.TryGetProperty("Gettable", out GameValue g) || g.ValueKind != JsonValueKind.Number
            || !g.TryGetInt32(out int gettable) || gettable != 0)
            return false;
        foreach (string field in AbilFields)
            if (item.TryGetProperty(field, out GameValue a) && a.ValueKind == JsonValueKind.Number
                && a.TryGetInt32(out int code) && code == GHouseDeed)
                return false;
        return true;
    }
}
