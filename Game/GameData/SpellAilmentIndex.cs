using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using MudPlay.Models.GameData;
using MudPlay.Services;

namespace MudPlay.Game.GameData;

// Maps a Spells-table row to the ailment keyword(s) it applies, read from its
// ability codes (following the EndCast cast-chain, e.g. poison bolt -> poison
// bite). Mirrors GAME_MECHANICS "Condition Effects flags derive from the linked
// spell's ability codes": a spell APPLIES an ailment when its effective codes
// include the ailment's code.
//
// Backs the Spells tab's ailment-keyword filter (type "poison" / "confuse" /
// "blind" / "hold" to surface every spell that applies it). Built lazily off the
// active set's raw Spells table and rebuilt when the active set changes.
public sealed class SpellAilmentIndex
{
    // ailment keyword -> the Abil code that applies it. "hold" is HoldPerson (74,
    // MovementPrevented); confuse/poison/blind mirror the Effects-flag mapping.
    public static readonly IReadOnlyDictionary<string, int> AilmentCodes =
        new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase)
        {
            ["poison"]  = 19,
            ["confuse"] = 71,
            ["blind"]   = 107,
            ["hold"]    = 74,
        };

    // Only EndCast (151) is followed — a damage spell that EndCasts the real DoT
    // (poison bolt -> poison bite). GiveTempSpell (160) GRANTS a castable spell to
    // the caster, so its code would confuse only when the player later casts it —
    // never followed (GAME_MECHANICS "Condition Effects flags derive from the
    // linked spell's ability codes").
    private const int EndCastCode = 151;

    private const int ConfusionCode = 71;

    private readonly GameDataCache _cache;
    private Dictionary<int, HashSet<string>>? _byNumber;
    private HashSet<int> _failEveryCommand = new();
    // The load of the set _byNumber came from, read before the build: a set imported
    // again over itself keeps its name, so the name alone is no test.
    private GameDataCache.Load _builtFor;

    public SpellAilmentIndex(GameDataCache cache)
    {
        System.ArgumentNullException.ThrowIfNull(cache);
        _cache = cache;
    }

    // True when the spell applies the named ailment (case-insensitive keyword).
    public bool Applies(int spellNumber, string ailment)
        => Map().TryGetValue(spellNumber, out HashSet<string>? set) && set.Contains(ailment);

    // The message-record flags the spell's codes prove. Confused is left off a hold:
    // sleep, stun and paralyze share the Confusion code, and a record that holds is a
    // hold, not a confusion.
    public MessageFlags ConditionFlags(int spellNumber)
    {
        if (!Map().TryGetValue(spellNumber, out HashSet<string>? set)) return MessageFlags.None;
        MessageFlags flags = MessageFlags.None;
        if (set.Contains("poison")) flags |= MessageFlags.Poisoned;
        if (set.Contains("blind"))  flags |= MessageFlags.Blinded;
        if (set.Contains("hold"))   flags |= MessageFlags.MovementPrevented;
        else if (set.Contains("confuse")) flags |= MessageFlags.Confused;
        return flags;
    }

    // True when every command fails under the spell: its Confusion can't come out
    // below 100, the value at which the fumble roll always loses (GAME_MECHANICS
    // "Confusion fumbles — actions fail and must be re-sent"). A Confusion of 0 is the
    // cast's rolled value, so the spell's lowest roll decides. Only the spell's own
    // codes count: an EndCast target prints its own applied line and is its own record.
    public bool FailsEveryCommand(int spellNumber)
    {
        Map();
        return _failEveryCommand.Contains(spellNumber);
    }

    private Dictionary<int, HashSet<string>> Map()
    {
        GameDataCache.Load load = _cache.ActiveLoad;
        if (_byNumber is not null && _builtFor == load) return _byNumber;
        (_byNumber, _failEveryCommand) = Build(_cache);
        _builtFor = load;
        return _byNumber;
    }

    private static (Dictionary<int, HashSet<string>> Tokens, HashSet<int> FailEveryCommand) Build(GameDataCache cache)
    {
        var result = new Dictionary<int, HashSet<string>>();
        var failEveryCommand = new HashSet<int>();
        GameTable? doc = cache.GetTable("Spells");
        if (doc is null) return (result, failEveryCommand);

        // number -> (own codes, EndCast targets) — one pass, then resolve chains.
        var codes = new Dictionary<int, HashSet<int>>();
        var endcasts = new Dictionary<int, List<int>>();
        foreach (GameRow row in doc.Rows)
        {
            int num = ReadInt(row, "Number");
            if (num <= 0) continue;
            var own = new HashSet<int>();
            var refs = new List<int>();
            for (int i = 0; i < 10; i++)
            {
                int c = ReadInt(row, $"Abil-{i}");
                if (c == 0) continue;
                own.Add(c);
                if (c == ConfusionCode)
                {
                    int v = ReadInt(row, $"AbilVal-{i}");
                    if (v >= 100 || (v == 0 && ReadInt(row, "MinBase") >= 100)) failEveryCommand.Add(num);
                }
                if (c == EndCastCode)
                {
                    int v = ReadInt(row, $"AbilVal-{i}");
                    if (v > 0) refs.Add(v);
                }
            }
            codes[num] = own;
            if (refs.Count > 0) endcasts[num] = refs;
        }

        foreach (int num in codes.Keys)
        {
            HashSet<int> effective = EffectiveCodes(num, codes, endcasts, new HashSet<int>(), 0);
            var tokens = AilmentTokens(effective);
            if (tokens.Count > 0) result[num] = tokens;
        }
        return (result, failEveryCommand);
    }

    // Union of a spell's own codes plus every EndCast target's codes (bounded
    // depth, cycle-guarded).
    private static HashSet<int> EffectiveCodes(
        int num, Dictionary<int, HashSet<int>> codes, Dictionary<int, List<int>> endcasts,
        HashSet<int> seen, int depth)
    {
        var acc = new HashSet<int>();
        if (depth > 5 || !seen.Add(num) || !codes.TryGetValue(num, out HashSet<int>? own)) return acc;
        acc.UnionWith(own);
        if (endcasts.TryGetValue(num, out List<int>? refs))
            foreach (int r in refs)
                acc.UnionWith(EffectiveCodes(r, codes, endcasts, seen, depth + 1));
        return acc;
    }

    // Pure map from a set of ability codes to the ailment keywords they imply —
    // the testable core of the index.
    public static HashSet<string> AilmentTokens(IEnumerable<int> effectiveCodes)
    {
        var present = new HashSet<int>(effectiveCodes);
        var tokens = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach ((string keyword, int code) in AilmentCodes)
            if (present.Contains(code)) tokens.Add(keyword);
        return tokens;
    }

    private static int ReadInt(GameRow row, string prop)
        => row.TryGetProperty(prop, out GameValue e)
           && e.ValueKind == JsonValueKind.Number
           && e.TryGetInt32(out int n) ? n : 0;
}
