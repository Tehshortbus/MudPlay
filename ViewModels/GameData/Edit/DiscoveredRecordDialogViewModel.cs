using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.GameData;
using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.ViewModels.GameData.Edit;

// One column of a discovered record, as the dialog edits it.
public sealed partial class DiscoveredFieldRow : ObservableObject
{
    public DiscoveredFieldRow(string column, string value, string? hint)
    {
        Column = column;
        _value = value;
        Hint = hint;
    }

    public string Column { get; }
    public string? Hint { get; }
    [ObservableProperty] private string _value;
}

// Edits the game-data columns of a record discovered in play (DiscoveredRecordStore):
// what the database would have said of it, had the sysop given it out. The client's
// own settings for the record (auto-collect, relationship, …) stay in the record's
// usual editor. A new record is made here too, from its name.
//
// The columns offered are the ones the engines read most, plus any the record
// already holds; a number typed is kept as a number, anything else as text, and a
// box left blank takes the column off. The result is the columns that changed, or
// null on Cancel.
public sealed partial class DiscoveredRecordDialogViewModel : ObservableObject,
    IDialogViewModel<IReadOnlyDictionary<string, JsonNode?>>
{
    private static readonly string[] ItemColumns =
        ["Name", "Encum", "ItemType", "Worn", "Price", "Currency", "Min", "Max", "Speed", "Accy",
         "ArmourClass", "DamageResist", "WeaponType", "ArmourType", "StrReq", "Gettable", "UseCount"];

    private static readonly string[] MonsterColumns =
        ["Name", "Align", "HP", "HPRegen", "EXP", "ExpMulti", "ArmourClass", "DamageResist", "MagicRes",
         "AvgDmg", "Type", "Undead", "Follow%", "BSDefense"];

    private static readonly string[] RoomColumns =
        ["Name", "Light", "Shop", "NPC", "CMD", "Lair", "N", "S", "E", "W", "NE", "NW", "SE", "SW", "U", "D"];

    // Kept as text, whatever is typed: an exit names a room as "map/room".
    private static readonly HashSet<string> TextColumns = new(StringComparer.OrdinalIgnoreCase)
        { "Name", "Lair", "N", "S", "E", "W", "NE", "NW", "SE", "SW", "U", "D" };

    // What names the record, which the dialog doesn't edit.
    private static readonly HashSet<string> KeyColumns = new(StringComparer.OrdinalIgnoreCase)
        { "Number", "Map Number", "Room Number", "Discovered", "EnteredBy" };

    private readonly Dictionary<string, string> _opened = new(StringComparer.OrdinalIgnoreCase);

    public event Action<IReadOnlyDictionary<string, JsonNode?>?>? CloseRequested;

    public string Title { get; }
    public string Note { get; }
    public ObservableCollection<DiscoveredFieldRow> Fields { get; } = new();

    [ObservableProperty] private string? _error;

    public DiscoveredRecordDialogViewModel(string table, JsonObject? record)
    {
        bool items = string.Equals(table, DiscoveredRecordStore.ItemsTable, StringComparison.OrdinalIgnoreCase);
        bool rooms = string.Equals(table, DiscoveredRecordStore.RoomsTable, StringComparison.OrdinalIgnoreCase);
        string kind = items ? "item" : rooms ? "room" : "monster";
        int? number = record is null ? null : DiscoveredRecordStore.NumberOf(record);
        if (rooms)
        {
            bool corrected = record?["Discovered"]?.ToString() == DiscoveredRecordStore.CorrectedRoom;
            static string? KindOf(JsonObject? r) => r is null ? null : DiscoveredRecordStore.KindOf(r);
            Title = record is not null && DiscoveredRecordStore.TryRoomKeyOf(record, out RoomKey key)
                ? $"{(corrected ? "Corrected" : "Discovered")} room {key}" : "Discovered room";
            Note = (corrected
                    ? "The game showed this room differently from the game data, and it was updated to match. "
                    : KindOf(record) == DiscoveredRecordStore.UnvisitedRoom
                    ? "A room an exit leads to that hasn't been walked into yet. "
                    : "Found in play: the game data has no such room. ")
                + "An exit names the room it leads to as map/room, and 0 is no exit; "
                + $"a room named '{DiscoveredRecordStore.UnvisitedName}' is one not walked into yet.";
        }
        else
        {
            Title = number is int n ? $"Discovered {kind} #{n}" : $"New discovered {kind}";
            Note = $"Found in play: the game data has no record of this {kind}. Fill in what you learn of it. "
                + "Its number is a placeholder until a game data import names it, which then takes its place."
                + (items ? "" : " Until it has an alignment it is only fought when it attacks.");
        }

        foreach ((string column, JsonNode? value) in record ?? new JsonObject())
            if (!KeyColumns.Contains(column))
                _opened[column] = Show(value);
        string[] offered = items ? ItemColumns : rooms ? RoomColumns : MonsterColumns;
        IEnumerable<string> columns = offered
            .Concat(_opened.Keys.Where(k => !offered.Contains(k, StringComparer.OrdinalIgnoreCase)));
        foreach (string column in columns)
            Fields.Add(new DiscoveredFieldRow(column, _opened.GetValueOrDefault(column, ""), HintFor(column)));
    }

    [RelayCommand]
    private void Save()
    {
        string name = Fields.First(f => f.Column == "Name").Value.Trim();
        if (name.Length == 0)
        {
            Error = "A name is needed.";
            return;
        }
        Dictionary<string, JsonNode?> changed = new(StringComparer.OrdinalIgnoreCase);
        foreach (DiscoveredFieldRow field in Fields)
        {
            string value = field.Value.Trim();
            if (value == _opened.GetValueOrDefault(field.Column, "")) continue;
            changed[field.Column] = value.Length == 0 ? null
                : TextColumns.Contains(field.Column) ? JsonValue.Create(value)
                : long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long whole) ? JsonValue.Create(whole)
                : double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double real) ? JsonValue.Create(real)
                : JsonValue.Create(value);
        }
        CloseRequested?.Invoke(changed);
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(null);

    private static string Show(JsonNode? value) => value switch
    {
        null => "",
        JsonValue v when v.TryGetValue(out string? s) => s ?? "",
        _ => value.ToJsonString(),
    };

    private static string? HintFor(string column) => column switch
    {
        "Align" => Codes(LookupEnums.FormatMonAlignment),
        "ItemType" => Codes(LookupEnums.FormatItemType),
        "Worn" => Codes(LookupEnums.FormatWornSlot),
        "Encum" => "weight",
        "EXP" => "per kill, before ExpMulti",
        _ => null,
    };

    // "0 Good, 1 Evil, …" from a code formatter, up to its first unnamed code.
    private static string Codes(Func<string?, string?> format)
    {
        List<string> named = new();
        for (int code = 0; code < 64 && format(code.ToString(CultureInfo.InvariantCulture)) is { } name
             && !name.StartsWith("Unknown(", StringComparison.Ordinal); code++)
            named.Add($"{code} {name}");
        return string.Join(", ", named);
    }
}
