using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.Json;
using MudPlay.Models.Profile;
using MudPlay.Services;

namespace MudPlay.Game.GameData;

// A boss is a monster with GameLimit 1 (only one alive in the game at a time); its
// RegenTime is its respawn timer in HOURS (confirmed against the boss-timer sheet).
// Mirrors BankCatalog: the "what is a boss" rule lives in one place.
public static class BossCatalog
{
    // GameLimit 1 is what a boss has. A long RegenTime alone doesn't make one — a placed
    // GameLimit-5 barmaid with RegenTime 1 still respawns the moment you re-enter.
    private static bool IsGameLimited(int gameLimit) => gameLimit == 1;

    // A boss is a GameLimit 1 monster that isn't a shopkeeper (ShopMonsters).
    public static bool IsBoss(GameDataCache gameData, int number, int gameLimit)
        => IsGameLimited(gameLimit) && !ShopMonsters(gameData).Contains(number);

    // The monsters whose one room has a shop: not bosses, whatever their GameLimit
    // (user, 2026-12-03). A monster's rooms are its Summoned By rooms and any room that
    // holds it as its NPC; with more than one, a shop among them doesn't count (Mayor
    // Godfrey). Built once per load of the game data.
    public static IReadOnlySet<int> ShopMonsters(GameDataCache gameData)
    {
        ArgumentNullException.ThrowIfNull(gameData);
        ShopMonsterSet held = ShopSets.GetOrCreateValue(gameData);
        lock (held)
        {
            GameDataCache.Load load = gameData.ActiveLoad;
            if (held.Load != load || held.Numbers is null)
            {
                held.Numbers = BuildShopMonsters(gameData);
                held.Load = load;
            }
            return held.Numbers;
        }
    }

    private sealed class ShopMonsterSet
    {
        public GameDataCache.Load Load;
        public HashSet<int>? Numbers;
    }

    private static readonly ConditionalWeakTable<GameDataCache, ShopMonsterSet> ShopSets = new();

    private static HashSet<int> BuildShopMonsters(GameDataCache gameData)
    {
        var shops = new HashSet<int>();
        if (gameData.GetTable("Rooms") is not { } rooms || gameData.GetTable("Monsters") is not { } monsters)
            return shops;

        // Each shop room, and each NPC of one with its shop room ((0, 0) once a second
        // shop room holds the same NPC, which gives it two rooms).
        var shopRooms = new HashSet<(int, int)>();
        var npcOf = new Dictionary<int, (int, int)>();
        foreach (GameRow row in rooms.Rows)
        {
            if (GetInt(row, "Shop") == 0) continue;
            (int, int) key = (GetInt(row, "Map Number"), GetInt(row, "Room Number"));
            shopRooms.Add(key);
            if (GetInt(row, "NPC") is var npc and > 0)
                npcOf[npc] = npcOf.TryGetValue(npc, out (int, int) had) && had != key ? (0, 0) : key;
        }

        foreach (GameRow row in monsters.Rows)
        {
            int number = GetInt(row, "Number");
            (int, int)? only = npcOf.TryGetValue(number, out (int, int) shopRoom) ? shopRoom : null;
            bool several = false;
            string summonedBy = GetString(row, "Summoned By");
            int at = 0;
            while (!several && RoomTokens.TryNext(summonedBy, ref at, out int map, out int room))
            {
                if (only is null) only = (map, room);
                else if (only != (map, room)) several = true;
            }
            if (!several && only is { } one && shopRooms.Contains(one)) shops.Add(number);
        }
        return shops;
    }

    // Respawn hours for a boss by its (game-data) name, or null if the active set
    // has no such boss monster. This is the version-proof timer: the value comes
    // from whatever set is loaded, not the seed. Case-insensitive. Where several boss
    // records share the name this is the first of them, which is why a boss that
    // states its record is read by number instead (the overload below).
    public static int? ResolveRegenHours(GameDataCache gameData, string bossName)
    {
        ArgumentNullException.ThrowIfNull(gameData);
        if (string.IsNullOrWhiteSpace(bossName)) return null;
        GameTable? doc = gameData.GetTable("Monsters");
        if (doc is null) return null;
        foreach (GameRow el in doc.Rows)
        {
            if (!string.Equals(GetString(el, "Name"), bossName, StringComparison.OrdinalIgnoreCase)) continue;
            int regen = GetInt(el, "RegenTime");
            if (IsBoss(gameData, GetInt(el, "Number"), GetInt(el, "GameLimit"))) return Math.Max(0, regen);
        }
        return null;
    }

    // Respawn hours for a boss def from game data: its own record's when it names one
    // (MonsterNumber), else the first boss record of its name. The game has boss
    // records that share a name and not a timer (the Nahr in the throne room is 10
    // hours and the one in the pit is 4; a great green dragon is 1 hour in one place
    // and 15 in another), and by name alone every one of them read the first record's.
    // The numbered record counts only while it is a boss of this name, so a number
    // that means another monster in some other game data falls back to the name.
    public static int? ResolveRegenHours(GameDataCache gameData, BossDef def)
    {
        ArgumentNullException.ThrowIfNull(gameData);
        ArgumentNullException.ThrowIfNull(def);
        if (def.MonsterNumber is { } number && gameData.GetTable("Monsters") is { } doc)
        {
            foreach (GameRow el in doc.Rows)
            {
                if (GetInt(el, "Number") != number) continue;
                if (IsBoss(gameData, number, GetInt(el, "GameLimit"))
                    && string.Equals(GetString(el, "Name"), def.MatchName, StringComparison.OrdinalIgnoreCase))
                    return Math.Max(0, GetInt(el, "RegenTime"));
                break;
            }
        }
        return ResolveRegenHours(gameData, def.MatchName);
    }

    // Effective respawn hours for a boss def: the user's manual override when set,
    // otherwise the game-data timer. Centralizes the "override wins" rule so the
    // tab, the timer store, and @timer all agree.
    public static int? EffectiveRegenHours(GameDataCache gameData, BossDef def)
    {
        ArgumentNullException.ThrowIfNull(def);
        return def.RespawnHoursOverride ?? ResolveRegenHours(gameData, def);
    }

    // Every boss monster in the loaded set that tracked doesn't cover, in table order.
    // A boss that names its record covers that record only, since records that share a
    // name are separate bosses with their own timers (the two Nahrs); one that names
    // none covers every record of its name, as kill detection matches it by name.
    // Monsters the set marks out of play are left out.
    public static IReadOnlyList<BossCandidate> FindUntracked(GameDataCache gameData, IEnumerable<BossDef> tracked)
    {
        ArgumentNullException.ThrowIfNull(gameData);
        ArgumentNullException.ThrowIfNull(tracked);
        var numbers = new HashSet<int>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (BossDef def in tracked)
        {
            if (def.MonsterNumber is { } n) numbers.Add(n);
            else if (!string.IsNullOrWhiteSpace(def.MatchName)) names.Add(def.MatchName.Trim());
        }

        return AllBosses(gameData).Where(c => !numbers.Contains(c.Number) && !names.Contains(c.Name)).ToList();
    }

    // Every boss monster in the loaded set, in table order, less those the set marks out
    // of play.
    public static IReadOnlyList<BossCandidate> AllBosses(GameDataCache gameData)
    {
        ArgumentNullException.ThrowIfNull(gameData);
        var found = new List<BossCandidate>();
        if (gameData.GetTable("Monsters") is not { } doc) return found;
        foreach (GameRow row in doc.Rows)
        {
            int number = GetInt(row, "Number");
            if (!IsBoss(gameData, number, GetInt(row, "GameLimit")) || InGameFlag.IsOutOfPlay(row)) continue;
            if (Candidate(row) is { } boss) found.Add(boss);
        }
        return found;
    }

    // The bosses the Debuff Watchdog lists: every boss monster in the set (AllBosses),
    // and each boss of the boss list that isn't one of them, such as a monster the list
    // tracks whatever its GameLimit (user, 2026-12-27). A listed boss counts only with a
    // Monsters record, its own or the first of its name, since a debuff needs a monster
    // to land on; its rooms are the list's.
    public static IReadOnlyList<BossCandidate> DebuffTargets(GameDataCache gameData, IEnumerable<BossDef> tracked)
    {
        ArgumentNullException.ThrowIfNull(gameData);
        ArgumentNullException.ThrowIfNull(tracked);
        List<BossCandidate> found = AllBosses(gameData).ToList();
        if (gameData.GetTable("Monsters") is not { } doc) return found;
        HashSet<int> numbers = found.Select(b => b.Number).ToHashSet();
        HashSet<string> names = new(found.Select(b => b.Name), StringComparer.OrdinalIgnoreCase);
        foreach (BossDef def in tracked)
        {
            string name = def.MatchName.Trim();
            if (def.MonsterNumber is { } n ? numbers.Contains(n) : names.Contains(name)) continue;
            BossCandidate? boss = null;
            foreach (GameRow r in doc.Rows)
            {
                if (def.MonsterNumber is { } num
                        ? GetInt(r, "Number") != num
                        : !string.Equals(GetString(r, "Name").Trim(), name, StringComparison.OrdinalIgnoreCase))
                    continue;
                boss = Candidate(r);
                break;
            }
            if (boss is null || !numbers.Add(boss.Number)) continue;
            names.Add(boss.Name);
            found.Add(def.Rooms.Count > 0 ? boss with { Rooms = def.Rooms.ToList() } : boss);
        }
        return found;
    }

    private static BossCandidate? Candidate(GameRow row)
    {
        string name = GetString(row, "Name").Trim();
        if (name.Length == 0) return null;
        string summonedBy = GetString(row, "Summoned By").Trim();
        int multi = GetInt(row, "ExpMulti");
        long exp = (long)GetInt(row, "EXP") * (multi > 0 ? multi : 1);
        return new BossCandidate(GetInt(row, "Number"), name, Math.Max(0, GetInt(row, "RegenTime")), exp,
            SpawnRooms(summonedBy), summonedBy);
    }

    // The rooms a boss is placed in ("Room m/r") or lairs in ("Group(lair): m/r"), the
    // ones a walk to it should aim at; failing those, the rooms it's assigned to roam
    // ("Group: m/r").
    private static List<string> SpawnRooms(string summonedBy)
    {
        var fixedRooms = new List<string>();
        var assigned = new List<string>();
        foreach (string part in summonedBy.Split(','))
        {
            int at = 0;
            if (!RoomTokens.TryNext(part, ref at, out int map, out int room) || map <= 0 || room <= 0) continue;
            string key = $"{map}/{room}";
            bool roams = part.Contains("Group", StringComparison.OrdinalIgnoreCase)
                         && !part.Contains("(lair)", StringComparison.OrdinalIgnoreCase);
            List<string> into = roams ? assigned : fixedRooms;
            if (!into.Contains(key)) into.Add(key);
        }
        return fixedRooms.Count > 0 ? fixedRooms : assigned;
    }

    private static int GetInt(GameRow el, string prop)
        => el.TryGetProperty(prop, out GameValue v) && v.TryGetInt32(out int i) ? i : 0;

    private static string GetString(GameRow el, string prop)
        => el.TryGetProperty(prop, out GameValue v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() ?? string.Empty : string.Empty;
}
