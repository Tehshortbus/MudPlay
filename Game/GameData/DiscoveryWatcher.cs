using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MudPlay.Game.Combat;
using MudPlay.Game.Inventory;
using MudPlay.Models.GameData;
using MudPlay.Services;
using MudPlay.Terminal;

namespace MudPlay.Game.GameData;

// Spots what the game data lacks as it is met, and files it with
// DiscoveredRecordStore:
//   * an item on the floor (the room's item list) or in the pack that no Items row
//     names;
//   * a monster the room lists that nothing places. A lower-case name is filed as soon
//     as it is listed; a capitalised one (a named monster's, or a player's) may
//     be a player the client has no record of yet (PlayerObservation.LooksLikePlayerName),
//     so it is filed only once a combat line has it fight us or us hit it.
// A discovered monster reads Neutral until it is described: fought back, never
// first. The first time one attacks us before we swung at it, markHostile is told,
// so it can be made an Enemy once (user, 2026-12-20: an evil monster attacks first).
// Each is filed once, under its bare name: an item without its count and article,
// a monster without a flavor word the set knows ("large giant rat" is filed as
// "giant rat", the name the room's other variants share).
//
// With no game data loaded at all, ensureSet makes the realm a set to hold what
// is found, so a realm with no database is filled in as it is played.
public sealed class DiscoveryWatcher
{
    private readonly DiscoveredRecordStore _store;
    private readonly GameDataCache _gameData;
    private readonly Func<string, int?> _findItem;
    private readonly Func<string, bool> _isFlavorPrefix;
    private readonly Func<string, bool> _isKnownPlayer;
    private readonly Func<bool> _enabled;
    private readonly Func<bool> _ensureSet;
    private readonly Action<string> _notice;
    private readonly Action<int> _markHostile;
    private readonly Action<Action> _defer;

    // The names the room listed that no Monsters row places, as last listed: the name
    // shown, and the name it would be filed under.
    private IReadOnlyList<(string Shown, string Name)> _unplaced = [];

    // The discovered monsters the room lists: the name shown, and its number.
    private IReadOnlyList<(string Shown, int Number)> _discoveredHere = [];

    // The names shown we have swung at while they were listed, so a monster answering
    // our attack isn't taken for one that attacked first.
    private readonly HashSet<string> _attackedByUs = new(StringComparer.OrdinalIgnoreCase);

    // defer runs filing after the room's observation has reached every reader: filing
    // makes the classifier look at the room again, which is an observation of its own.
    public DiscoveryWatcher(
        DiscoveredRecordStore store,
        GameDataCache gameData,
        Func<string, int?> findItem,
        Func<string, bool> isFlavorPrefix,
        Func<string, bool> isKnownPlayer,
        Func<bool> enabled,
        Func<bool> ensureSet,
        Action<string> notice,
        Action<int> markHostile,
        Action<Action> defer)
    {
        _store = store;
        _gameData = gameData;
        _findItem = findItem;
        _isFlavorPrefix = isFlavorPrefix;
        _isKnownPlayer = isKnownPlayer;
        _enabled = enabled;
        _ensureSet = ensureSet;
        _notice = notice;
        _markHostile = markHostile;
        _defer = defer;
    }

    // Items seen lying in the room, as the game lists them.
    public void NoteItems(IEnumerable<string> entries)
    {
        foreach (string entry in entries)
            if (!NoteItem(entry, NoFields)) return;
    }

    // What a full `i` shows the character holding. The listing says more than a
    // name: a worn piece's slot suffix ("padded helm (Head)") is the slot it is
    // worn on, a piece in the weapon hand is a weapon, and the game keeps keys on a
    // ring of their own ("You have the following keys: …"). A discovered record is
    // given those, and one discovered before gets any it lacks; a field already set
    // (by the user, say) is left alone.
    public void NoteHeld(InventorySnapshot held)
    {
        // A stack ("2 torches") may be listed under a plural no record holds, so only
        // single items are taken from the pack; the floor list names a stack singly.
        IEnumerable<(string Entry, Dictionary<string, JsonNode?> Fields)> seen = held.CarriedItems
            .Where(e => !char.IsAsciiDigit(e.TrimStart().FirstOrDefault()))
            .Select(e => (e, NoFields))
            .Concat(held.EquippedItems.Select(e => (e.Name, WornFields(e.Slot))))
            .Concat((held.Keys ?? []).Select(k => (k, new Dictionary<string, JsonNode?> { ["ItemType"] = InventoryManager.KeyItemType })));
        foreach ((string entry, Dictionary<string, JsonNode?> fields) in seen)
            if (!NoteItem(entry, fields)) return;
    }

    private static readonly Dictionary<string, JsonNode?> NoFields = [];

    private const int ArmourItemType = 0;
    private const int WeaponItemType = 1;

    private static Dictionary<string, JsonNode?> WornFields(string slot)
    {
        if (slot == EquippedItem.WeaponHand) return new() { ["ItemType"] = WeaponItemType };
        return EquipmentSlotMap.WornCodeForInventorySlot(slot) is int worn
            ? new() { ["ItemType"] = ArmourItemType, ["Worn"] = worn }
            : NoFields;
    }

    // An item a shop lists, with what its listing says of it: its number, the
    // record discovered for it if the data has none; null when it can't be filed.
    public int? FileItem(string entry, Dictionary<string, JsonNode?> fields)
    {
        if (!NoteItem(entry, fields)) return null;
        return _store.Find(DiscoveredRecordStore.ItemsTable, ItemName(entry)) is { } row
            ? DiscoveredRecordStore.NumberOf(row)
            : _findItem(entry);
    }

    // False when nothing more can be filed (no set to file it in).
    private bool NoteItem(string entry, Dictionary<string, JsonNode?> fields)
    {
        if (!_enabled()) return false;
        string name = ItemName(entry);
        if (name.Length == 0) return true;
        if (_store.Find(DiscoveredRecordStore.ItemsTable, name) is { } known)
        {
            Dictionary<string, JsonNode?> missing = fields.Where(f => known[f.Key] is null)
                .ToDictionary(f => f.Key, f => f.Value);
            if (missing.Count > 0 && DiscoveredRecordStore.NumberOf(known) is int number)
                _store.Update(DiscoveredRecordStore.ItemsTable, number, missing, "filled in from the inventory");
            return true;
        }
        if (_findItem(entry) is not null) return true;
        if (!_ensureSet()) return false;
        if (_store.Add(DiscoveredRecordStore.ItemsTable, name, DiscoveredRecordStore.TakenNumbers(_gameData, DiscoveredRecordStore.ItemsTable)) is not int added)
            return true;
        if (fields.Count > 0) _store.Update(DiscoveredRecordStore.ItemsTable, added, fields, "as the inventory shows it");
        _notice($"[NEW ITEM DISCOVERED: {name}{Shown(fields)}, edit item properties when able]");
        return true;
    }

    // What the notice can say of the item beyond its name.
    private static string Shown(Dictionary<string, JsonNode?> fields)
    {
        if (fields.TryGetValue("Worn", out JsonNode? worn) && worn is not null)
            return $" (worn: {LookupEnums.FormatWornSlot(worn.GetValue<int>())})";
        if (fields.TryGetValue("ItemType", out JsonNode? type) && type is not null)
            return $" ({LookupEnums.FormatItemType(type.GetValue<int>().ToString(System.Globalization.CultureInfo.InvariantCulture))?.ToLowerInvariant()})";
        return "";
    }

    // A name nothing recognises is unplaced, and so is a monster the server's roster
    // names under a number no Monsters row holds. A flavor word is dropped from the
    // name filed. An unplaced lower-case name is filed now.
    public void NoteRoom(RoomEntitiesObservation observation)
    {
        _unplaced = observation.Entities
            .Where(e => e.Kind == EntityKind.Unknown || (e.Kind == EntityKind.Monster && e.MonsterNumber is null))
            .Select(e => (Shown: e.RawName.Trim(), Name: e.Kind == EntityKind.Monster ? e.ResolvedName.Trim() : MonsterName(e.RawName.Trim())))
            .Where(n => n.Shown.Length > 0 && n.Name.Length > 0)
            .ToList();
        _discoveredHere = observation.Entities
            .Where(e => e.Kind == EntityKind.Monster && e.MonsterNumber is int n
                && _store.IsDiscovered(DiscoveredRecordStore.MonstersTable, n))
            .Select(e => (Shown: e.RawName.Trim(), Number: e.MonsterNumber!.Value))
            .ToList();
        HashSet<string> listed = observation.Entities.Select(e => e.RawName.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _attackedByUs.RemoveWhere(shown => !listed.Contains(shown));

        if (!_enabled()) return;
        List<(string Shown, string Name)> onSight = _unplaced
            .Where(u => !PlayerObservation.LooksLikePlayerName(u.Shown) && !IsKnownPlayer(u.Shown))
            .ToList();
        if (onSight.Count > 0)
            _defer(() =>
            {
                foreach ((_, string name) in onSight)
                    if (_store.Find(DiscoveredRecordStore.MonstersTable, name) is null && FileMonster(name) is null) return;
            });
    }

    // A line the game sent. Only a combat line naming a name the room listed unplaced,
    // or a discovered monster, is looked at further.
    public void NoteLine(LineExtractor.EmittedLine line)
    {
        if ((_unplaced.Count == 0 && _discoveredHere.Count == 0) || !_enabled()) return;
        CombatLineKind kind = CombatLineClassifier.ClassifyAsCombat(line);
        if (kind is not (CombatLineKind.MonsterHitYou or CombatLineKind.MonsterMissYou or CombatLineKind.PlayerHit
            or CombatLineKind.PlayerMiss or CombatLineKind.DodgeYou or CombatLineKind.ArmorBlockYou))
            return;
        bool theirs = kind is not (CombatLineKind.PlayerHit or CombatLineKind.PlayerMiss);
        string text = line.Text.Trim();
        foreach ((string shown, int number) in _discoveredHere)
        {
            if (!(theirs ? Leads(text, shown) : Names(text, shown))) continue;
            Attacked(shown, number, theirs);
            return;
        }
        foreach ((string shown, string name) in _unplaced)
        {
            if (!(theirs ? Leads(text, shown) : Names(text, shown))) continue;
            if (IsKnownPlayer(shown)) return;
            int? number = _store.Find(DiscoveredRecordStore.MonstersTable, name) is { } row
                && row["Number"] is JsonValue v && v.TryGetValue(out int held)
                ? held
                : FileMonster(name);
            if (number is int n) Attacked(shown, n, theirs);
            return;
        }
    }

    // A swing between us and a discovered monster: ours is remembered, and theirs at
    // us before any of ours marks it hostile.
    private void Attacked(string shown, int number, bool theirs)
    {
        if (!theirs) { _attackedByUs.Add(shown); return; }
        if (!_attackedByUs.Contains(shown)) _markHostile(number);
    }

    private bool IsKnownPlayer(string shown) => _isKnownPlayer(shown) || _isKnownPlayer(shown.Split(' ')[0]);

    // Files a monster under name, with its notice; its number, or null when nothing
    // was filed.
    private int? FileMonster(string name)
    {
        if (!_ensureSet()) return null;
        int? number = _store.Add(DiscoveredRecordStore.MonstersTable, name, DiscoveredRecordStore.TakenNumbers(_gameData, DiscoveredRecordStore.MonstersTable));
        if (number is not null) _notice($"[NEW MONSTER DISCOVERED: {name}, edit monster properties when able]");
        return number;
    }

    // The item's bare name: no count or article, lower case as the game lists it.
    internal static string ItemName(string entry) => ItemNameStore.Normalize(entry);

    private string MonsterName(string shown)
    {
        int space = shown.IndexOf(' ');
        return space > 0 && _isFlavorPrefix(shown[..space]) ? shown[(space + 1)..] : shown;
    }

    // The line opens with the name: "The cave bear claws at you…".
    private static bool Leads(string text, string name) =>
        Regex.IsMatch(text, @"^(?:(?:the|an?)\s+)?" + Regex.Escape(name) + @"\b", RegexOptions.IgnoreCase);

    // The line names it anywhere: "You slash at the cave bear for 7 damage!".
    private static bool Names(string text, string name) =>
        Regex.IsMatch(text, @"\b" + Regex.Escape(name) + @"\b", RegexOptions.IgnoreCase);
}
