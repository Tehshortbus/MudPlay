using System.Text;
using System.Text.Json;
using MudPlay.Game.GameData;
using MudPlay.Services;

namespace MudPlay.ViewModels.GameData.Edit;

// The hover tooltip of an item link: the item's name, what it is and where it's worn,
// then the stat rows its record shows (weight, weapon damage and speed, armour type, AC,
// required strength, the classes it's for, its ability bonuses and the spells it casts).
// Building a record means reading the whole item, so a link carries only this holder and
// the text is built the first time the tooltip opens: a shop list or a drop list never
// builds the records of the items nobody hovers. App.axaml's template draws it.
public sealed class ItemStatsTip
{
    private readonly int _itemNumber;
    private string? _text;

    private ItemStatsTip(int itemNumber) => _itemNumber = itemNumber;

    // Null for no item, so a binding shows no tooltip at all.
    public static ItemStatsTip? For(int itemNumber) => itemNumber > 0 ? new ItemStatsTip(itemNumber) : null;

    public string Text => _text ??= AppServices.Current.GameData is { } cache
        ? Build(cache, _itemNumber)
        : $"Item #{_itemNumber}";

    internal static string Build(GameDataCache cache, int itemNumber)
    {
        ArgumentNullException.ThrowIfNull(cache);
        if (cache.FindRowByNumber("Items", itemNumber) is not { } row) return $"Item #{itemNumber}";

        var text = new StringBuilder(cache.FindNameByNumber("Items", itemNumber) ?? $"Item #{itemNumber}");
        string? kind = LookupEnums.FormatItemType(ReadInt(row, "ItemType").ToString(System.Globalization.CultureInfo.InvariantCulture));
        int worn = ReadInt(row, "Worn");
        string? slot = worn > 0 ? LookupEnums.FormatWornSlot(worn) : null;
        string kindLine = string.Join(" · ", new[] { kind, slot }.Where(s => !string.IsNullOrEmpty(s)));
        if (kindLine.Length > 0) text.Append('\n').Append(kindLine);

        ItemMdbView view = new ItemMdbViewBuilder(cache, playerCharm: 0)
            .Build(itemNumber.ToString(System.Globalization.CultureInfo.InvariantCulture));
        foreach (KeyValuePair<string, string> stat in view.OtherInfo)
            if (stat.Key != "WCC No") text.Append('\n').Append(stat.Key).Append(": ").Append(stat.Value);
        foreach (CastsSpellRow cast in view.CastsSpells ?? Array.Empty<CastsSpellRow>())
        {
            text.Append('\n').Append(cast.Label).Append(": ").Append(cast.SpellName);
            if (!string.IsNullOrEmpty(cast.Effect)) text.Append(" (").Append(cast.Effect).Append(')');
        }
        return text.ToString();
    }

    private static int ReadInt(GameRow row, string field) =>
        row.TryGetProperty(field, out GameValue v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) ? n : 0;
}
