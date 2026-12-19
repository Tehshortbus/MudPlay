using System.Text.Json.Nodes;
using MudPlay.Models.GameData;

namespace MudPlay.Services;

// Plans a MegaMUD install's item and monster settings as MudPlay game-data overrides.
// MegaMUD resolves character, then All, then BBS, then Default; MudPlay resolves
// character, then BBS, then "for all characters", then its installed defaults. So:
//   * Default and All go to "for all characters", All winning;
//   * a board's records go to "only for this BBS", less any record All changed,
//     which outranks the board in MegaMUD and must keep doing so;
//   * a character's records go to "only for this character".
// At each level only the fields that differ from what the level below gives are
// planned, so a level folder holding a full copy of the file plans the same as one
// holding only what was changed there, and nothing MudPlay already installs is
// copied into an override.
public static class MegaMudSettingsImport
{
    public const string ItemsTable = "Items";
    public const string MonstersTable = "Monsters";

    // The levels' files, read: null for a level with no file.
    public sealed record Levels<T>(
        IReadOnlyDictionary<int, T>? Default,
        IReadOnlyDictionary<int, T>? All,
        IReadOnlyDictionary<string, IReadOnlyDictionary<int, T>?> Bbs,
        IReadOnlyDictionary<string, IReadOnlyDictionary<int, T>?> Characters);

    // Where a level's records land in MudPlay. Bbs and Character scopes come from
    // the caller, which knows which MudPlay board and character each one became.
    public sealed record Target(SettingsTier Tier, string? Scope, string? CharacterBbs, string Where);

    // The MegaMUD character's board, by MegaMUD name, and where each lands.
    public sealed record Mapping(
        IReadOnlyDictionary<string, Target> Bbs,
        IReadOnlyDictionary<string, (string MegaMudBbs, Target Target)> Characters);

    public static IReadOnlyList<MegaMudOverride> PlanItems(
        Levels<MegaMudItemOptions> levels, Mapping mapping, Func<int, ItemOverlay> installed, Func<int, string?> nameInSet) =>
        Plan(levels, mapping, ItemsTable, i => i.Name, i => ItemFields(i),
            n => ItemFields(installed(n)), nameInSet, _ => false);

    public static IReadOnlyList<MegaMudOverride> PlanMonsters(
        Levels<MegaMudMonsterOptions> levels, Mapping mapping, Func<int, MonsterOverlay> installed, Func<int, string?> nameInSet) =>
        Plan(levels, mapping, MonstersTable, m => m.Name, m => MonsterFields(m),
            n => MonsterFields(installed(n)), nameInSet, m => m.Relationship == MegaMudRelationship.Unknown);

    private static List<MegaMudOverride> Plan<T>(
        Levels<T> levels, Mapping mapping, string table,
        Func<T, string> nameOf, Func<T, JsonObject> fieldsOf, Func<int, JsonObject> installed,
        Func<int, string?> nameInSet, Func<T, bool> wasUnknown)
    {
        List<MegaMudOverride> plan = new();
        Dictionary<int, JsonObject> defaults = Fields(levels.Default, fieldsOf);
        Dictionary<int, JsonObject> all = Fields(levels.All, fieldsOf);

        // What "for all characters" is to hold: All over Default. Below it lies
        // MudPlay's installed default.
        Dictionary<int, JsonObject> global = new(defaults);
        foreach ((int n, JsonObject f) in all) global[n] = f;
        // The records All changed from Default: these outrank a board in MegaMUD.
        HashSet<int> allChanged = all.Where(kv => !defaults.TryGetValue(kv.Key, out JsonObject? d) || !Same(d, kv.Value))
            .Select(kv => kv.Key).ToHashSet();

        Target globalTarget = new(SettingsTier.Global, null, null, "for all characters");
        foreach ((int n, JsonObject f) in global)
            Add(n, f, installed(n), globalTarget, Find(levels.All, n) ?? Find(levels.Default, n));

        Dictionary<string, Dictionary<int, JsonObject>> boardFields = new(StringComparer.OrdinalIgnoreCase);
        foreach ((string board, IReadOnlyDictionary<int, T>? records) in levels.Bbs)
        {
            Dictionary<int, JsonObject> fields = Fields(records, fieldsOf);
            foreach (int n in allChanged) fields.Remove(n);
            boardFields[board] = fields;
            if (!mapping.Bbs.TryGetValue(board, out Target? target)) continue;
            foreach ((int n, JsonObject f) in fields)
                Add(n, f, Below(n, global, installed), target, Find(records, n));
        }

        foreach ((string character, IReadOnlyDictionary<int, T>? records) in levels.Characters)
        {
            if (!mapping.Characters.TryGetValue(character, out (string MegaMudBbs, Target Target) to)) continue;
            boardFields.TryGetValue(to.MegaMudBbs, out Dictionary<int, JsonObject>? board);
            foreach ((int n, JsonObject f) in Fields(records, fieldsOf))
            {
                JsonObject below = all.TryGetValue(n, out JsonObject? a) && allChanged.Contains(n) ? a
                    : board is not null && board.TryGetValue(n, out JsonObject? b) ? b
                    : Below(n, global, installed);
                Add(n, f, below, to.Target, Find(records, n));
            }
        }
        return plan;

        void Add(int number, JsonObject wanted, JsonObject below, Target target, T? source)
        {
            JsonObject delta = new();
            foreach ((string field, JsonNode? value) in wanted)
                if (!JsonNode.DeepEquals(value, below[field])) delta[field] = value?.DeepClone();
            if (delta.Count == 0 || source is null) return;
            string name = nameOf(source);
            string? inSet = nameInSet(number);
            plan.Add(new MegaMudOverride(target, table, number, name, delta,
                NameDiffers: inSet is null || !string.Equals(inSet.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase),
                WasUnknown: wasUnknown(source)));
        }
    }

    private static JsonObject Below(int number, Dictionary<int, JsonObject> global, Func<int, JsonObject> installed) =>
        global.TryGetValue(number, out JsonObject? g) ? g : installed(number);

    private static T? Find<T>(IReadOnlyDictionary<int, T>? records, int number) =>
        records is not null && records.TryGetValue(number, out T? r) ? r : default;

    private static Dictionary<int, JsonObject> Fields<T>(IReadOnlyDictionary<int, T>? records, Func<T, JsonObject> fieldsOf) =>
        records?.ToDictionary(kv => kv.Key, kv => fieldsOf(kv.Value)) ?? new();

    private static bool Same(JsonObject a, JsonObject b) => JsonNode.DeepEquals(a, b);

    // ----- MudPlay's form of each field --------------------------------------

    // MegaMUD's MinToKeep 0 reads "None" and its MaxToGet 0 "All"; MudPlay stores
    // the same words.
    public static JsonObject ItemFields(MegaMudItemOptions i) => new()
    {
        [nameof(ItemOverlay.AutoCollect)]     = i.AutoCollect,
        [nameof(ItemOverlay.AutoDiscard)]     = i.AutoDiscard,
        [nameof(ItemOverlay.AutoFind)]        = i.AutoFind,
        [nameof(ItemOverlay.AutoOpen)]        = i.AutoOpen,
        [nameof(ItemOverlay.AutoBuy)]         = i.AutoBuy,
        [nameof(ItemOverlay.AutoSell)]        = i.AutoSell,
        [nameof(ItemOverlay.CannotBeTaken)]   = i.CannotBeTaken,
        [nameof(ItemOverlay.MustHaveMinimum)] = i.MustHaveMinimum,
        [nameof(ItemOverlay.LoyalItem)]       = i.LoyalItem,
        [nameof(ItemOverlay.MinToKeep)]       = Count(i.MinToKeep, "None"),
        [nameof(ItemOverlay.MaxToGet)]        = Count(i.MaxToGet, "All"),
    };

    public static JsonObject ItemFields(ItemOverlay o) => new()
    {
        [nameof(ItemOverlay.AutoCollect)]     = o.AutoCollect ?? false,
        [nameof(ItemOverlay.AutoDiscard)]     = o.AutoDiscard ?? false,
        [nameof(ItemOverlay.AutoFind)]        = o.AutoFind ?? false,
        [nameof(ItemOverlay.AutoOpen)]        = o.AutoOpen ?? false,
        [nameof(ItemOverlay.AutoBuy)]         = o.AutoBuy ?? false,
        [nameof(ItemOverlay.AutoSell)]        = o.AutoSell ?? false,
        [nameof(ItemOverlay.CannotBeTaken)]   = o.CannotBeTaken ?? false,
        [nameof(ItemOverlay.MustHaveMinimum)] = o.MustHaveMinimum ?? false,
        [nameof(ItemOverlay.LoyalItem)]       = o.LoyalItem ?? false,
        [nameof(ItemOverlay.MinToKeep)]       = Count(ItemOverlay.ParseCount(o.MinToKeep, 0), "None"),
        [nameof(ItemOverlay.MaxToGet)]        = Count(ItemOverlay.ParseCount(o.MaxToGet, 0), "All"),
    };

    private static string Count(int value, string zero) =>
        value <= 0 ? zero : value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    // Unknown and Avoid both come across as Neutral: left alone unless it attacks
    // (user, 2026-12-19). MegaMUD's Find first, Not hostile, Check if alive and Stop
    // to kill if able have no MudPlay setting and are left out.
    public static JsonObject MonsterFields(MegaMudMonsterOptions m) => new()
    {
        [nameof(MonsterOverlay.Relationship)] = Relationship(m.Relationship).ToString(),
        [nameof(MonsterOverlay.Priority)]     = m.Priority.ToString(),
        [nameof(MonsterOverlay.DontBackstab)] = m.DontBackstab,
    };

    public static JsonObject MonsterFields(MonsterOverlay o) => new()
    {
        [nameof(MonsterOverlay.Relationship)] = (o.Relationship ?? MonsterRelationship.Enemy).ToString(),
        [nameof(MonsterOverlay.Priority)]     = (o.Priority ?? MonsterAttackPriority.Normal).ToString(),
        [nameof(MonsterOverlay.DontBackstab)] = o.DontBackstab ?? false,
    };

    public static MonsterRelationship Relationship(MegaMudRelationship r) => r switch
    {
        MegaMudRelationship.Friend => MonsterRelationship.Friend,
        MegaMudRelationship.Enemy  => MonsterRelationship.Enemy,
        MegaMudRelationship.Flee   => MonsterRelationship.Flee,
        MegaMudRelationship.Hangup => MonsterRelationship.Hangup,
        _                          => MonsterRelationship.Neutral,
    };

    // The same field in the form the import writes, for comparing what an override
    // already holds: a count stored as "0" or a number, or a relationship in any case.
    public static JsonNode? Normalized(string field, JsonNode? value)
    {
        if (value is null) return null;
        if (field == nameof(ItemOverlay.MinToKeep) || field == nameof(ItemOverlay.MaxToGet))
            return Count(ItemOverlay.ParseCount(value.ToString(), 0), field == nameof(ItemOverlay.MinToKeep) ? "None" : "All");
        if (field == nameof(MonsterOverlay.Relationship)
            && Enum.TryParse(value.ToString(), ignoreCase: true, out MonsterRelationship rel))
            return rel.ToString();
        if (field == nameof(MonsterOverlay.Priority)
            && Enum.TryParse(value.ToString(), ignoreCase: true, out MonsterAttackPriority pri))
            return pri.ToString();
        return value.DeepClone();
    }
}
