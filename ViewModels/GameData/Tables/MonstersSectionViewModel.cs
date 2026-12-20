using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game;
using MudPlay.Game.GameData;
using MudPlay.Game.Map;
using MudPlay.Models.GameData;
using MudPlay.Models.Settings;
using MudPlay.Services;
using MudPlay.ViewModels.GameData.Batch;
using MudPlay.ViewModels.GameData.Edit;

namespace MudPlay.ViewModels.GameData.Tables;

// Game Data Browser → Monsters tab. Renders the imported MajorMUD Monsters table — the static
// MDB table that drives Auto-Lair respawn timers (via RegenTime), CombatManager's per-monster
// behaviour gating, and the damage projections in the Workshop's Calculators tab and
// Monster Intel.
//
// Column names mirror the MajorMUD MDB schema verbatim (per data-v1.11p.mdb). EXP is the
// experience reward, MagicRes is the magic-resist score, AvgDmg is the average per-round
// outgoing damage, RegenTime is the respawn time in hours. Type and Align render via
// LookupEnums ("Solo" / "Lawful Good" / etc.). Undead is a byte-boolean from the MDB
// (0 = no, non-zero = yes — the MDB stores Boolean True as -1, which arrives as 255).
public sealed class MonstersSectionViewModel : JsonTableSectionViewModel, IEditableTableSectionViewModel
{
    private readonly GameDataCache _cache;
    private readonly DialogService? _dialogs;
    private readonly SettingsResolver? _resolverRef;
    private readonly MonsterOverlaySeedStore? _overlaySeed;
    private readonly RoomGraphManager? _roomGraph;
    private readonly LocationFilters _location = new();

    public override string Id => "monsters";
    public override string Title => "Monsters";

    protected override string TableName => "Monsters";

    // A monster the game marks out of play (In Game = 0), or one that can never spawn
    // (StrayMonsterRule), is listed in the Unobtainable table rather than here.
    protected override bool IncludeRow(GameRow element)
        => !StrayMonsterRule.IsOutOfPlay(element, _roomGraph is null ? null : _roomGraph.GetRoom);

    // Wide record table — the user arranges its columns by dragging the headers.
    public override bool AllowColumnReorder => true;

    // The monster table's columns, in display order. Several are synthesised in
    // ComputeRowCells (AcDr, Dodge, Mag, Damage, Efficiency, Accuracy, EXP, Lairs)
    // rather than being raw MDB fields — see there for how each is derived.
    public override IReadOnlyList<string> Columns { get; } = new[]
    {
        "Number",
        "Name",
        "Landmass",      // where it lives: Landmass → Region → Area (4-tier overlay-resolved; blank = not set)
        "Region",
        "Area",
        "Relationship",  // our set Enemy/Neutral/Friend/… for this monster (4-tier overlay-resolved)
        "OurPriority",   // our set attack priority (First/High/Normal/Low/Last), overlay-resolved
        "KillOnSight",   // our kill-on-sight flag (✓ when set)
        "DontBackstab",  // our don't-backstab flag (✓ when set)
        "RegenTime",     // the monster's own regen wait, in hours (a boss's timer; not the lair clock)
        "EXP",           // "65000 (20x)" — base reward with its multiplier (see ComputeRowCells)
        "HP",
        "AcDr",          // synthesised "AC/DR"
        "Dodge",         // synthesised from ability code 34
        "MagicRes",      // "MR"
        "BSDefense",     // "BS Def" — what a backstab's to-hit meets on top of AC/4
        "Accuracy",      // synthesised majority/max attack accuracy
        "Damage",        // rounded AvgDmg
        "Efficiency",    // synthesised "Exp/(Dmg+HP)" exp-per-effort metric
        "AvgLairExp",    // "Lair Exp"
        "Lairs",         // synthesised: Σ TotalLairs across the monster's lair groups
        "AvgLairSize",   // synthesised: lair-count-weighted average mobs per lair
        "BiggestLair",   // synthesised: largest mob count across the monster's lair groups
        "LairRespawn",   // synthesised: its lair rooms' respawn clocks from their Delay, by realm
        "Mag",           // synthesised hitmag level from ability code 28
        "Undead",        // raw MDB flag (0 = living), rendered + filterable
        "Discovered",    // ✓ for a monster found in play that the game data lacked
    };

    // Friendly grid headers — the columns above keep their raw MDB keys (so binding / search /
    // formatters work) but render compact labels.
    public override IReadOnlyDictionary<string, string> ColumnHeaders { get; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Number"]       = "ID",
            ["OurPriority"]  = "Priority",
            ["KillOnSight"]  = "Kill-on-sight",
            ["DontBackstab"] = "No Backstab",
            ["RegenTime"]  = "Regen (hours)",
            ["EXP"]        = "Exp",
            ["AcDr"]       = "AC/DR",
            ["MagicRes"]   = "Magic Res",
            ["BSDefense"]  = "BS Def",
            ["Accuracy"]   = "Acc (typ/max)",
            ["Damage"]      = "Avg Damage",
            ["Mag"]         = "Mag-wpn req",
            ["Efficiency"]  = "Exp Eff",
            ["AvgLairExp"]  = "Lair Exp",
            ["Lairs"]       = "# Lairs",
            ["AvgLairSize"] = "Avg Lair Size",
            ["BiggestLair"] = "Biggest Lair",
            ["LairRespawn"] = "Lair Respawn",
            ["R"]           = "Runic",
            ["P"]           = "Platinum",
            ["G"]           = "Gold",
            ["S"]           = "Silver",
            ["C"]           = "Copper",
            ["Placed"]      = "Placed in",
        };

    // Carried on each row for filtering but not shown as grid columns: the raw
    // AC / DR fields (the grid shows them combined), Alignment + Type (their
    // dropdowns read the formatted value), the Monster-Intel facets synthesised
    // in ComputeRowCells (elemental resists, spell immunity, flag presences), the
    // record's raw coin fields for the Cash filter (R runic, P platinum, G gold, S silver,
    // C copper — the record's "Cash (up to)" line), and Placed (a room's NPC field names it).
    protected override IReadOnlyList<string> FilterOnlyColumns { get; } =
        new[]
        {
            "Align", "Type", "ArmourClass", "DamageResist",
            "ResCold", "ResFire", "ResStone", "ResLightning", "ResWater",
            "SpellImmu", "Animal", "NonLiving", "CastsSpells", "HasLoot",
            "R", "P", "G", "S", "C", "Placed",
        };

    public override IEnumerable<string> SearchableLabels => new[]
    {
        Title, "monster", "mob", "enemy", "creature", "lair", "regen", "respawn",
    };

    protected override IReadOnlyDictionary<string, Func<string?, string?>> ColumnFormatters { get; } =
        new Dictionary<string, Func<string?, string?>>(StringComparer.OrdinalIgnoreCase)
        {
            ["EXP"]        = FormatThousands,
            ["HP"]         = FormatThousands,
            ["AvgLairExp"] = FormatThousands,
            ["LairRespawn"] = FormatLairRespawn,
            ["Efficiency"] = FormatThousands,
            // Most monsters have none; blank reads better than a column of zeros.
            ["BSDefense"]  = static raw => raw is null or "" or "0" ? "" : raw,
            // Undead monsters render an "✗"; living monsters read blank.
            ["Undead"]     = static raw => raw is null or "" or "0" ? "" : "✗",
            ["Placed"]     = static raw => raw is null or "" ? "" : "✓",
            // Coins: most monsters carry none of a given coin, so 0 reads blank.
            ["R"]          = BlankZero,
            ["P"]          = BlankZero,
            ["G"]          = BlankZero,
            ["S"]          = BlankZero,
            ["C"]          = BlankZero,
            // Filter-only columns: format so the Alignment / Type dropdowns read
            // names, not codes.
            ["Align"]      = LookupEnums.FormatMonAlignment,
            ["Type"]       = LookupEnums.FormatMonType,
        };

    private static string? BlankZero(string? raw) => raw is "0" ? "" : raw;

    // "90" or "90-270" seconds → "1m 30s" or "1m 30s – 4m 30s".
    internal static string? FormatLairRespawn(string? raw)
    {
        if (string.IsNullOrEmpty(raw)) return raw;
        string[] parts = raw.Split('-');
        return string.Join(" – ", parts.Select(p => int.TryParse(p, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out int sec) ? Clock(sec) : p));

        static string Clock(int sec) => sec < 60 ? $"{sec}s" : sec % 60 == 0 ? $"{sec / 60}m" : $"{sec / 60}m {sec % 60}s";
    }

    // Thousands-separated display for big counts ("300,000"); 0 / blank render empty.
    // The raw value stays comma-free, so the leading-int threshold filters read it
    // directly while the grid shows the grouped form (the sort comparer parses either).
    internal static string? FormatThousands(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return raw;
        if (!long.TryParse(raw, System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out long n))
            return raw;
        return n == 0 ? "" : n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
    }

    public IRelayCommand<GameDataRow?> OpenEditAsyncCommand { get; }
    ICommand IEditableTableSectionViewModel.OpenEditCommand => OpenEditAsyncCommand;

    public IRelayCommand BatchEditAsyncCommand { get; }
    ICommand? IEditableTableSectionViewModel.BatchEditCommand => BatchEditAsyncCommand;
    string? IEditableTableSectionViewModel.BatchEditLabel => "Batch edit";

    // Add, edit and remove the monsters discovered in play (null in a bare section).
    private readonly DiscoveredRecordActions? _discovered;
    ICommand? IEditableTableSectionViewModel.AddCommand => _discovered?.AddCommand;
    ICommand? IEditableTableSectionViewModel.RemoveCommand => _discovered?.RemoveCommand;
    ICommand? IEditableTableSectionViewModel.DiscoveredCommand => _discovered?.EditCommand;

    public MonstersSectionViewModel(
        GameDataCache cache,
        SettingsResolver? resolver = null,
        DialogService? dialogs = null,
        MonsterOverlaySeedStore? overlaySeed = null,
        RoomGraphManager? roomGraph = null)
        : base(cache, resolver)
    {
        _cache = cache;
        _dialogs = dialogs;
        _resolverRef = resolver;
        _overlaySeed = overlaySeed;
        _roomGraph = roomGraph;
        OpenEditAsyncCommand = new AsyncRelayCommand<GameDataRow?>(OpenEditAsync);
        BatchEditAsyncCommand = new AsyncRelayCommand(BatchEditAsync);
        if (dialogs is not null) _discovered = new DiscoveredRecordActions(this, "Monsters", AppServices.Current);

        // Curation filter panel, grouped into legible sections. Every numeric facet
        // is a min/max range (either bound optional) so you can bracket — HP 500–2000,
        // or AC ≤ 50 to find easy kills. The value tested is the leading integer of the
        // cell's raw value (so "80/10" AC/DR reads 80). This absorbs Monster Intel's
        // filtering dimensions (elemental resists, spell immunity, magic-weapon
        // requirement, type/flags, loot). Edits apply when the panel's Apply is pressed.
        // Where it lives comes first: it is the cut a player makes before any stat bracket
        // ("what can I fight on this landmass / in this region / here?").
        FilterGroups.Add(new FilterGroup("Location", categories: _location.All));

        FilterGroups.Add(new FilterGroup("Combat",
            ranges: new[]
            {
                new RangeFilter("Exp", "EXP", "Experience per kill (base × multiplier)"),
                new RangeFilter("HP", "HP"),
                new RangeFilter("Avg damage", "Damage", "Average damage it deals per round"),
                new RangeFilter("Accuracy", "Accuracy", "Its attack accuracy — higher means it hits you more"),
                new RangeFilter("AC", "ArmourClass", "Armour Class — harder to hit as this rises"),
                new RangeFilter("DR", "DamageResist", "Damage Resist — flat reduction to physical damage it takes"),
                new RangeFilter("Dodge", "Dodge"),
                new RangeFilter("Magic Resist", "MagicRes", "Cuts spell damage once above 50; never fully immune"),
                new RangeFilter("BS Defense", "BSDefense", "Backstab defence — added to AC/4 against a backstab's to-hit"),
            }));

        FilterGroups.Add(new FilterGroup("Elemental defenses",
            ranges: new[]
            {
                new RangeFilter("Cold resist %", "ResCold", ResistHint),
                new RangeFilter("Fire resist %", "ResFire", ResistHint),
                new RangeFilter("Stone resist %", "ResStone", ResistHint),
                new RangeFilter("Lightning resist %", "ResLightning", ResistHint),
                new RangeFilter("Water resist %", "ResWater", ResistHint),
            }));

        FilterGroups.Add(new FilterGroup("Casting & immunity",
            ranges: new[]
            {
                new RangeFilter("Magic-weapon req", "Mag",
                    "Your weapon's HitMagic must be at least this to hit it physically (0 = any weapon)"),
                new RangeFilter("Spell immunity", "SpellImmu",
                    "Immune to spells whose ReqLevel is below this (0 = none)"),
            },
            bools: new[]
            {
                new BoolFilter("Casts spells", "CastsSpells", FlagPresent, "Has a between-rounds spell it casts"),
            }));

        FilterGroups.Add(new FilterGroup("Type & alignment",
            bools: new[]
            {
                new BoolFilter("Undead", "Undead", FlagPresent),
                new BoolFilter("Animal", "Animal", FlagPresent),
                new BoolFilter("Non-living", "NonLiving", FlagPresent, "Immune to life-drain"),
                new BoolFilter("Discovered", "Discovered", FlagPresent, "Found in play: the game data has no record of it"),
            },
            categories: new[]
            {
                new CategoryFilter("Type", "Type", WithAny(LookupEnums.MonTypeOptions)),
                new CategoryFilter("Alignment", "Align", WithAny(LookupEnums.MonAlignmentOptions)),
            }));

        FilterGroups.Add(new FilterGroup("Loot & lairs",
            ranges: new[]
            {
                new RangeFilter("Lair Exp", "AvgLairExp"),
                new RangeFilter("# Lairs", "Lairs"),
                new RangeFilter("Lair respawn (sec)", "LairRespawn",
                    "How soon its lairs fill again after a kill, from each lair room's delay; a monster in several lairs is tested by its fastest"),
                new RangeFilter("Avg monsters per lair", "AvgLairSize",
                    "The most monsters its lairs hold at once, averaged over its lair rooms"),
                new RangeFilter("Most monsters in a lair", "BiggestLair",
                    "The most monsters its biggest lair holds at once"),
                new RangeFilter("Regen time (hours)", "RegenTime",
                    "The monster's own wait before it can come back, in hours. Only a one-at-a-time monster (a boss) waits it out; it isn't the lair clock"),
            },
            bools: new[]
            {
                new BoolFilter("Drops an item", "HasLoot", FlagPresent),
                new BoolFilter("Placed in", "Placed", FlagPresent,
                    "Only monsters a room places as its fixed resident (the record's Placed In list)"),
            },
            presences: new[]
            {
                new PresenceFilter("Cash", "Drops cash", "No cash", "Currency",
                    new[]
                    {
                        new PresencePart("Runic", "R"),
                        new PresencePart("Platinum", "P"),
                        new PresencePart("Gold", "G"),
                        new PresencePart("Silver", "S"),
                        new PresencePart("Copper", "C"),
                    },
                    CarriesCoin,
                    "Coins the monster can carry. Drops cash keeps monsters carrying any of the ticked coins (none ticked = any coin)"),
            }));
    }

    // A coin field counts when it holds a positive amount, as the record's Cash line reads it.
    private static readonly Func<string?, bool> CarriesCoin =
        static raw => int.TryParse(raw, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out int n) && n > 0;

    // A flag facet stores "1" when present, blank otherwise.
    private static readonly Func<string?, bool> FlagPresent = static raw => !(raw is null or "" or "0");

    private const string ResistHint = "Negative = vulnerable (extra damage), 100 = immune, over 100 = healed";

    // Prepend "(any)" to a fixed option list for a category dropdown.
    private static IReadOnlyList<string> WithAny(IReadOnlyList<string> options)
    {
        var list = new List<string>(options.Count + 1) { CategoryFilter.AnyOption };
        list.AddRange(options);
        return list;
    }

    // Monster numbers some room places (its NPC field), from the room graph's placement
    // snapshot; captured each load beside the lair index.
    private IReadOnlyDictionary<int, IReadOnlyList<RoomKey>> _placedIndex
        = new Dictionary<int, IReadOnlyList<RoomKey>>();

    // Monster Number → lair stats from the room graph: Count (# rooms whose lair tag
    // names it = # Lairs), SumMax + MaxMax of those rooms' per-room "(Max N)" caps
    // (for the average / biggest lair size). Sourced from the immutable
    // RoomGraphManager.LairSizeByMonster snapshot so the per-room lair size matches
    // the monster record's Spawns-In list — the Lairs table's group-level "Mobs" field
    // is a different quantity and gave wrong "Biggest Lair" values. Captured each load.
    private System.Collections.Generic.IReadOnlyDictionary<int, (int Count, long SumMax, int MaxMax, int MinDelay, int MaxDelay)> _lairIndex
        = new Dictionary<int, (int, long, int, int, int)>();

    protected override void PopulateRows(System.Collections.Generic.IList<GameDataRow> rows)
    {
        CaptureRoomIndexes();
        base.PopulateRows(rows);
    }

    // The Location dropdowns offer the places the loaded monsters actually carry (seed plus
    // the user's overrides), so a label typed into a record appears here after its reload.
    protected override void OnRowsLoaded()
        => _location.Load(AllRows.Select(r =>
            (r.Get("Landmass") ?? string.Empty, r.Get("Region") ?? string.Empty, r.Get("Area") ?? string.Empty)));

    // Capture the room graph's immutable per-monster lair-size and placement snapshots
    // (built once per graph load from each room's lair tag and NPC field). Empty when no
    // graph is wired — the lair columns then render blank and no monster reads as placed.
    private void CaptureRoomIndexes()
    {
        _lairIndex = _roomGraph?.LairSizeByMonster
            ?? new Dictionary<int, (int, long, int, int, int)>();
        _placedIndex = _roomGraph?.PlacedRoomsByMonster
            ?? new Dictionary<int, IReadOnlyList<RoomKey>>();
    }

    private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

    protected override IReadOnlyDictionary<string, string?>? ComputeRowCells(GameRow element)
    {
        int baseExp = ReadInt(element, "EXP");
        int mult = ReadInt(element, "ExpMulti");
        if (mult <= 0) mult = 1;
        long effExp = (long)baseExp * mult;
        int hp = ReadInt(element, "HP");
        int ac = ReadInt(element, "ArmourClass");
        int dr = ReadInt(element, "DamageResist");
        int damage = (int)Math.Round(ReadDouble(element, "AvgDmg"), MidpointRounding.AwayFromZero);
        int dodge = ReadAbilValue(element, 34);   // ability code 34 = Dodge
        int mag = ReadAbilValue(element, 28);     // ability code 28 = Magical (hitmag level)

        // Resolve our 4-tier overlay once — it drives both the Relationship label and
        // the Toggles summary below (the same merge the combat engine reads).
        MonsterOverlay overlay = ResolveMonsterOverlay(element);

        var cells = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            // Exp = the actual experience earned per kill = base × multiplier. Stored
            // comma-free (the formatter groups it) so the threshold filter's leading-int
            // read lands on the full value.
            ["EXP"]        = effExp.ToString(Inv),
            ["AcDr"]       = $"{ac}/{dr}",
            ["Dodge"]      = dodge > 0 ? dodge.ToString(Inv) : null,
            ["Mag"]        = mag > 0 ? mag.ToString(Inv) : null,
            ["Damage"]     = damage > 0 ? damage.ToString(Inv) : null,
            ["Accuracy"]   = ComputeAttackAccuracy(element),
            ["Efficiency"] = ComputeEfficiency(effExp, damage, hp),
            // Filter-only facets absorbed from Monster Intel. Elemental resists are
            // the signed % (0 = none, negative = vulnerable) stored ALWAYS so a
            // "resist ≤ 0" query can find non-resistant monsters; spell immunity
            // likewise. The flag facets store "1" when present, else blank.
            ["ResCold"]      = ReadAbilValue(element, 3).ToString(Inv),
            ["ResFire"]      = ReadAbilValue(element, 5).ToString(Inv),
            ["ResStone"]     = ReadAbilValue(element, 65).ToString(Inv),
            ["ResLightning"] = ReadAbilValue(element, 66).ToString(Inv),
            ["ResWater"]     = ReadAbilValue(element, 147).ToString(Inv),
            ["SpellImmu"]    = ReadAbilValue(element, 139).ToString(Inv),
            ["Animal"]       = HasAbil(element, 78) ? "1" : null,
            ["NonLiving"]    = HasAbil(element, 109) ? "1" : null,
            ["CastsSpells"]  = HasMidSpell(element) ? "1" : null,
            ["HasLoot"]      = HasDrop(element) ? "1" : null,
            ["Placed"]       = _placedIndex.ContainsKey(ReadInt(element, "Number")) ? "1" : null,
            // Our configured combat treatment for this monster — the same 4-tier overlay
            // the combat engine reads, so the columns show exactly how the engine treats it.
            // Each is its own column (like Relationship) rather than a merged blob.
            // Location labels from the same overlay (seed → Global → BBS → Character); blank
            // when nobody has set them, which is what the record's boxes are there to fix.
            ["Landmass"]     = overlay.Landmass,
            ["Region"]       = overlay.Region,
            ["Area"]         = overlay.Area,
            ["Relationship"] = (overlay.Relationship ?? MonsterRelationship.Enemy).ToString(),
            ["OurPriority"]  = (overlay.Priority ?? MonsterAttackPriority.Normal).ToString(),
            ["KillOnSight"]  = overlay.KillOnSight  == true ? "✓" : null,
            ["DontBackstab"] = overlay.DontBackstab == true ? "✓" : null,
        };
        cells["Discovered"] = _discovered?.CellFor(ReadInt(element, "Number"));
        if (_lairIndex.TryGetValue(ReadInt(element, "Number"), out (int Count, long SumMax, int MaxMax, int MinDelay, int MaxDelay) lair)
            && lair.Count > 0)
        {
            cells["Lairs"]       = lair.Count.ToString(Inv);
            cells["AvgLairSize"] = ((double)lair.SumMax / lair.Count).ToString("0.#", Inv);
            cells["BiggestLair"] = lair.MaxMax.ToString(Inv);
            if (lair.MinDelay > 0)
            {
                RealmType realm = _cache.ActiveRealm;
                int fastest = LairTimerStore.RespawnSecondsForDelay(lair.MinDelay, realm);
                int slowest = LairTimerStore.RespawnSecondsForDelay(lair.MaxDelay, realm);
                // Seconds, the fastest first: the range filter reads the leading number.
                cells["LairRespawn"] = fastest == slowest
                    ? fastest.ToString(Inv)
                    : $"{fastest.ToString(Inv)}-{slowest.ToString(Inv)}";
            }
        }
        return cells;
    }

    // Our overlay for this monster: the MonsterOverlay merged across all four tiers
    // (Char → BBS → Global → realm seed) — the exact resolution OpenEditAsync and the
    // combat engine use — so the Relationship + Toggles columns reflect how the runtime
    // actually treats it. The seed's Defaults tier already carries the relationship a
    // monster the seed doesn't know takes from its alignment; one with none resolves
    // to no Relationship, read as Enemy per MonsterEngagement's engage-by-default rule.
    private MonsterOverlay ResolveMonsterOverlay(GameRow element)
    {
        string wcc = ReadInt(element, "Number").ToString(Inv);
        MonsterOverlay seedDefaults =
            (_overlaySeed is not null && int.TryParse(wcc, out int seedNum))
                ? _overlaySeed.GetOverlay(seedNum)
                : new MonsterOverlay();
        return _resolverRef?.ResolveGameData<MonsterOverlay>("Monsters", wcc, seedDefaults) ?? seedDefaults;
    }

    // The "Exp/(Dmg+HP)" exp-per-effort metric — effective exp per (two rounds of the
    // monster's damage + its HP), ×100. Higher = better exp for the risk.
    private static string? ComputeEfficiency(long effExp, int damage, int hp)
    {
        int denom = 2 * damage + hp;
        if (denom <= 0 || effExp <= 0) return null;
        long eff = (long)Math.Round(effExp * 100.0 / denom, MidpointRounding.AwayFromZero);
        return eff.ToString(Inv);
    }

    // Value of an ability code in the monster's Abil-0..9 slots (0 if absent). Monster
    // Dodge (code 34) and hitmag level (code 28 "Magical") are stored as abilities, not
    // base columns, so both surface through here.
    // The numbered slot columns' names, built once: these are read for every monster
    // on each load, and formatting the name per read was a tenth of the table's
    // allocation.
    private static readonly string[] AbilSlots = SlotNames("Abil-", 10);
    private static readonly string[] AbilValSlots = SlotNames("AbilVal-", 10);
    private static readonly string[] MidSpellSlots = SlotNames("MidSpell-", 5);
    private static readonly string[] DropItemSlots = SlotNames("DropItem-", 10);

    private static string[] SlotNames(string prefix, int count) =>
        Enumerable.Range(0, count).Select(i => prefix + i.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();

    private static int ReadAbilValue(GameRow el, int code)
    {
        for (int i = 0; i < AbilSlots.Length; i++)
            if (ReadInt(el, AbilSlots[i]) == code)
                return ReadInt(el, AbilValSlots[i]);
        return 0;
    }

    // Presence of an ability code in the monster's Abil-0..9 slots — for the flag
    // facets (Animal 78, NonLiving 109) whose value carries no meaning, only
    // presence.
    private static bool HasAbil(GameRow el, int code)
    {
        for (int i = 0; i < AbilSlots.Length; i++)
            if (ReadInt(el, AbilSlots[i]) == code) return true;
        return false;
    }

    // True when the monster casts a between-rounds spell (any MidSpell-0..4 slot set).
    private static bool HasMidSpell(GameRow el)
    {
        for (int i = 0; i < MidSpellSlots.Length; i++)
            if (ReadInt(el, MidSpellSlots[i]) > 0) return true;
        return false;
    }

    // True when the monster drops at least one item (any DropItem-0..9 slot set).
    private static bool HasDrop(GameRow el)
    {
        for (int i = 0; i < DropItemSlots.Length; i++)
            if (ReadInt(el, DropItemSlots[i]) > 0) return true;
        return false;
    }

    // "Acc (Maj/Mx)" — the accuracy of the monster's majority (most-frequent) physical
    // attack, then its highest accuracy across all physical attacks. Collapses to one
    // number when they match. Only physical attacks count (AttType 1/3 with a non-zero
    // chance). A spell-only monster has no physical accuracy, so it renders blank — the
    // AttAcc-0 slot of a spell attack holds a spell id, not an accuracy, so it must not
    // be shown here.
    internal static string? ComputeAttackAccuracy(GameRow el)
    {
        int majAcc = 0, maxAcc = 0;
        double bestChance = -1;
        for (int i = 0; i < 6; i++)
        {
            int attType = ReadInt(el, $"AttType-{i}");
            if (attType != 1 && attType != 3) continue;
            if (ReadInt(el, $"Att%-{i}") <= 0) continue;
            int acc = ReadInt(el, $"AttAcc-{i}");
            double chance = ReadDouble(el, $"AttTrue%-{i}");
            if (chance > bestChance) { bestChance = chance; majAcc = acc; }
            if (acc > maxAcc) maxAcc = acc;
        }
        if (bestChance < 0) return null;   // no physical attack → blank
        return majAcc == maxAcc ? majAcc.ToString(Inv) : $"{majAcc}/{maxAcc}";
    }

    private async Task OpenEditAsync(GameDataRow? row)
    {
        if (row is null || _dialogs is null) return;
        string? wcc = row.Get("Number");
        if (string.IsNullOrEmpty(wcc)) return;

        // Pull the MDB row for the right-pane "Other Info" pane.
        IReadOnlyList<MdbInfoRow> mdbInfo = BuildMdbInfo(wcc);

        // Existing overlay — always merged across all 4 tiers (Char →
        // BBS → Global → Defaults). The Defaults-tier baseline comes
        // from the realm-flavored MonsterOverlaySeedStore: for stock
        // realms the seed encodes the relationship + priority + flag
        // values from the decoded stock Monsters.md; for Paradigm realms
        // the seed comes from the Paradigm-build Monsters.md. ResolveGameData
        // then overlays each higher tier's
        // delta in priority order so the dialog opens showing exactly
        // what the runtime engines will see for this monster.
        MonsterOverlay seedDefaults =
            (_overlaySeed is not null && int.TryParse(wcc, out int seedNum))
                ? _overlaySeed.GetOverlay(seedNum)
                : new MonsterOverlay();
        MonsterOverlay existing = _resolverRef?.ResolveGameData<MonsterOverlay>(
            "Monsters", wcc, seedDefaults)
            ?? seedDefaults;

        MonsterEditDialogViewModel vm = new(
            wccNoStr:         wcc,
            mdbName:          row.Get("Name") ?? string.Empty,
            existing:         existing,
            currentTier:      row.SourceTier,
            mdbInfo:          mdbInfo,
            writableTiers:    _resolverRef?.WritableTiers(),
            installedDefaults: seedDefaults,
            // Lets the spell boxes take the cast-code a player would type
            // (e.g. "turn") rather than an internal spell number — see
            // MonsterEditDialogViewModel.ResolveSpellOverride.
            resolveSpellShort: AppServices.Current.SpellShort.NumberByShort,
            // Inverse — shows the cast-code again on reopen instead of the
            // internal Spells.Number it resolved to.
            resolveSpellNumber: AppServices.Current.SpellShort.ShortByNumber,
            // Typeahead for the override spell pickers — the character's castable
            // spells, same source the Settings → Combat spell slots use.
            spellSuggestions:   AppServices.Current.Spellbook.AvailablePicks,
            findSpell:          AppServices.Current.Spellbook.FindByCastCode,
            // Min-mana control parity with Settings → Combat (mode caps the box + drives
            // the %↔value label; live max mana snapshot for the conversion).
            manaModePercentage: AppServices.Current.CombatSpellManaModeIsPercentage,
            liveMaxMa:          AppServices.Current.PlayerState.MaxMa,
            locationSuggestions: _overlaySeed?.LocationSuggestions);

        MonsterEditResult? result = await _dialogs.OpenWindowAsync<MonsterEditDialogViewModel, MonsterEditResult>(vm);
        if (result is null) return;

        // Installed-defaults reset (confirm + wipe all tiers), redundant-override
        // cleanup (edit == seed → clear the tier), or a normal write — one shared path.
        if (_resolverRef is { } resolver)
            await GameDataOverrideApplier.ApplyAsync(
                resolver, AppServices.Current.Confirm, "Monsters", result.WccNoStr,
                result.Tier, result.Overlay, result.EqualsInstalledDefaults);

        Reload();
    }

    // Batch edit every selected monster: fold the chosen fields onto each record's
    // existing overlay at the chosen tier (or reset them all at the Defaults tier).
    private async Task BatchEditAsync()
    {
        if (_dialogs is null || _resolverRef is not { } resolver) return;
        List<GameDataRow> rows = SelectedRows
            .Where(r => !string.IsNullOrEmpty(r.Get("Number")))
            .ToList();
        if (rows.Count < 2) return;

        MonsterBatchEditDialogViewModel vm = new(
            rows.Count,
            resolver.WritableTiers(),
            AppServices.Current.SpellShort.NumberByShort);

        MonsterBatchResult? result = await _dialogs.OpenWindowAsync<MonsterBatchEditDialogViewModel, MonsterBatchResult>(vm);
        if (result is null) return;

        if (result.Tier == SettingsTier.Defaults)
        {
            bool ok = await AppServices.Current.Confirm.ConfirmAsync(
                "Reset to installed defaults",
                $"Clear every override on {rows.Count} selected monsters and restore the installed defaults?");
            if (!ok) return;
            foreach (GameDataRow row in rows)
                resolver.ResetGameDataRecord("Monsters", row.Get("Number")!);
            Reload();
            return;
        }

        if (!result.Changes.AnyFieldChosen) return;

        foreach (GameDataRow row in rows)
        {
            string wcc = row.Get("Number")!;
            MonsterOverlay seedDefaults =
                (_overlaySeed is not null && int.TryParse(wcc, out int seedNum))
                    ? _overlaySeed.GetOverlay(seedNum)
                    : new MonsterOverlay();
            MonsterOverlay existing = resolver.ResolveGameData<MonsterOverlay>("Monsters", wcc, seedDefaults);
            MonsterOverlay updated = result.Changes.ApplyTo(existing);
            await GameDataOverrideApplier.ApplyAsync(
                resolver, AppServices.Current.Confirm, "Monsters", wcc,
                result.Tier, updated, updated.Equals(seedDefaults));
        }
        Reload();
    }

    // The right-pane "Other Info" assembly lives in the shared MonsterMdbInfoBuilder now, so
    // the same record opens by Number from outside the browser (the Navigation Room Info panel
    // → MonsterRecordDialogService) as well as from a browser row here.
    private IReadOnlyList<MdbInfoRow> BuildMdbInfo(string wccNoStr)
        => new MonsterMdbInfoBuilder(_cache, _roomGraph, AppServices.Current.TBInfo, _dialogs).Build(wccNoStr);

    // Grid-cell JSON readers for the synthesised columns (the builder carries its own copies).
    private static int ReadInt(GameRow el, string field)
    {
        if (!el.TryGetProperty(field, out GameValue v)) return 0;
        return v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) ? n : 0;
    }

    private static double ReadDouble(GameRow el, string field)
    {
        if (!el.TryGetProperty(field, out GameValue v)) return 0d;
        return v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out double d) ? d : 0d;
    }


}
