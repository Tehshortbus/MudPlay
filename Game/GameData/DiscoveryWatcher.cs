using System.Text.RegularExpressions;
using MudPlay.Game.Combat;
using MudPlay.Services;
using MudPlay.Terminal;

namespace MudPlay.Game.GameData;

// Spots what the game data lacks as it is met, and files it with
// DiscoveredRecordStore:
//   * an item on the floor (the room's item list) or in the pack that no Items row
//     names;
//   * a monster the room lists that nothing places, once a combat line has it
//     fight us or us hit it. A name that is only listed may be a player the client
//     has no record of yet, so being listed alone is not enough.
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

    // The names the room listed that nothing placed, as last listed.
    private IReadOnlyList<string> _unplaced = [];

    public DiscoveryWatcher(
        DiscoveredRecordStore store,
        GameDataCache gameData,
        Func<string, int?> findItem,
        Func<string, bool> isFlavorPrefix,
        Func<string, bool> isKnownPlayer,
        Func<bool> enabled,
        Func<bool> ensureSet,
        Action<string> notice)
    {
        _store = store;
        _gameData = gameData;
        _findItem = findItem;
        _isFlavorPrefix = isFlavorPrefix;
        _isKnownPlayer = isKnownPlayer;
        _enabled = enabled;
        _ensureSet = ensureSet;
        _notice = notice;
    }

    // Items seen lying in the room or carried, as the game lists them.
    public void NoteItems(IEnumerable<string> entries)
    {
        if (!_enabled()) return;
        foreach (string entry in entries)
        {
            if (_findItem(entry) is not null) continue;
            string name = ItemName(entry);
            if (name.Length == 0 || _store.Find(DiscoveredRecordStore.ItemsTable, name) is not null) continue;
            if (!_ensureSet()) return;
            if (_store.Add(DiscoveredRecordStore.ItemsTable, name, DiscoveredRecordStore.TakenNumbers(_gameData, DiscoveredRecordStore.ItemsTable)) is not null)
                _notice($"[NEW ITEM DISCOVERED: {name}, edit item properties when able]");
        }
    }

    public void NoteRoom(RoomEntitiesObservation observation) =>
        _unplaced = observation.Entities
            .Where(e => e.Kind == EntityKind.Unknown)
            .Select(e => e.RawName.Trim())
            .Where(n => n.Length > 0)
            .ToList();

    // A line the game sent. Only a combat line naming a name the room listed
    // unplaced is looked at further.
    public void NoteLine(LineExtractor.EmittedLine line)
    {
        if (_unplaced.Count == 0 || !_enabled()) return;
        CombatLineKind kind = CombatLineClassifier.ClassifyAsCombat(line);
        if (kind is not (CombatLineKind.MonsterHitYou or CombatLineKind.MonsterMissYou or CombatLineKind.PlayerHit
            or CombatLineKind.PlayerMiss or CombatLineKind.DodgeYou or CombatLineKind.ArmorBlockYou))
            return;
        bool theirs = kind is not (CombatLineKind.PlayerHit or CombatLineKind.PlayerMiss);
        string text = line.Text.Trim();
        foreach (string shown in _unplaced)
        {
            if (!(theirs ? Leads(text, shown) : Names(text, shown))) continue;
            if (_isKnownPlayer(shown) || _isKnownPlayer(shown.Split(' ')[0])) return;
            string name = MonsterName(shown);
            if (_store.Find(DiscoveredRecordStore.MonstersTable, name) is not null) return;
            if (!_ensureSet()) return;
            if (_store.Add(DiscoveredRecordStore.MonstersTable, name, DiscoveredRecordStore.TakenNumbers(_gameData, DiscoveredRecordStore.MonstersTable)) is not null)
                _notice($"[NEW MONSTER DISCOVERED: {name}, edit monster properties when able]");
            return;
        }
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
