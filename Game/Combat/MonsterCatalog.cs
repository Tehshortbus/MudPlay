using System.Collections.Generic;
using System.Text.Json;
using MudPlay.Game.GameData;
using MudPlay.Game.Spells;
using MudPlay.Services;

namespace MudPlay.Game.Combat;

// One AttType-N/Att%-N/... physical, spell, or rob attack slot off a Monsters
// row. AttType: 1 Normal, 2 Spell, 3 Rob (0 = unused slot). For a spell slot
// (Type == 2), Accuracy actually holds the spell's Number, MaxDamage holds its
// cast level, and MinDamage holds its success % — the same field-reuse the real
// game data carries (see MonsterMdbInfoBuilder.ResolveSpellEffect for the
// existing decode of this). TruePercent is the per-round chance after the
// engine's own normalization; Percent is the raw stored value.
//
// SpellDmgMin/Max are the resolved single-cast damage range for a spell slot
// (Type == 2): the linked spell's formula scaled to this monster's cast level,
// WITHOUT the player per-round energy multiplier (the monster casts once when the
// attack lands; how often it fires rides the monster's own attack energy). Both 0
// for a physical slot, a non-damaging spell, or an unresolved spell number.
//
// SpellMagicRes says how the target's resists bear on the linked spell; null
// for a physical slot or an unresolved spell number.
public sealed record MonsterAttackSlot(
    string Name, int Type, int Percent, double TruePercent,
    int MinDamage, int MaxDamage, int Accuracy, int Energy, int HitSpell,
    int SpellDmgMin = 0, int SpellDmgMax = 0, MonsterSpellMagicRes? SpellMagicRes = null);

// How a target's resists bear on one monster spell: CutsDamage when it is a
// Damage(-MR) spell (the magic-resist partial cut applies), the spell's
// TypeOfResists (0 never resisted outright, 1 only by an AntiMagic target, 2 by
// anyone), and the damage type an elemental resist cuts.
public readonly record struct MonsterSpellMagicRes(bool CutsDamage, int TypeOfResists, SpellDamageElement Element);

// One MidSpell-N ("between rounds") slot. Percent is stored as a cumulative
// threshold across the 5 slots on the raw row — MonsterCatalog resolves this to
// the per-slot delta chance (see MonsterMdbInfoBuilder's existing identical
// decode) so callers never have to re-derive it. DmgMin/Max are the resolved
// single-cast damage range (same model as MonsterAttackSlot's), 0 for a
// non-damaging or unresolved spell.
public sealed record MonsterMidSpellSlot(int SpellId, int Percent, int Level,
    int DmgMin = 0, int DmgMax = 0, MonsterSpellMagicRes? SpellMagicRes = null);

// One DropItem-N slot.
public sealed record MonsterDropSlot(int ItemId, int Percent);

// One Abil-N/AbilVal-N slot, generic — decode via AbilityNames.GetName(Code) for
// a friendly label. Kept raw (not pre-decoded into named properties) so a new
// consumer can read any ability code without the catalog special-casing it.
public sealed record MonsterAbilitySlot(int Code, int Value);

// A single typed monster record — every raw Monsters-table field this codebase
// reads somewhere, parsed once, plus a handful of pre-resolved lookups
// (elemental resists, Magical/SpellImmu, spell-cast elements) that several
// independent indexes (MonsterResistIndex, MonsterMagicIndex, ...) otherwise
// each re-derive from the same raw abilities.
public sealed record MonsterCatalogEntry(
    int Number,
    string Name,
    int Type,
    int Align,
    bool Undead,           // byte-boolean: raw value is 0/1/255 (MDB True = -1 = 255)
    int Exp,
    int ExpMulti,
    double RegenTime,
    int Hp,
    int HpRegen,
    int ArmourClass,
    int DamageResist,
    int MagicRes,
    int FollowPercent,
    int CharmLevel,
    int CashRunic,
    int CashPlatinum,
    int CashGold,
    int CashSilver,
    int CashCopper,
    int Weapon,
    int CreateSpell,
    int DeathSpell,
    int BsDefense,
    int Energy,
    double AvgDamage,
    IReadOnlyList<MonsterAttackSlot> Attacks,
    IReadOnlyList<MonsterMidSpellSlot> MidSpells,
    IReadOnlyList<MonsterDropSlot> Drops,
    IReadOnlyList<MonsterAbilitySlot> Abilities,
    // Pre-resolved from Abilities — see MonsterResistIndex / MonsterMagicIndex
    // for the exact codes and why only these two damage flavors are
    // deterministic enough to index (elemental resist codes: Cold 3, Fire 5,
    // Stone 65, Lightning 66, Water 147; signed — negative = vulnerability).
    IReadOnlyDictionary<int, int> ElementalResists,
    int Magical,            // Abil 28 — hit-magic level a weapon must meet
    int SpellImmunity,      // Abil 139 — spell ReqLevel a cast must meet
    int Dodge,              // Abil 34
    bool NonLiving,         // Abil 109 — gates life-drain eligibility with Undead
    // Distinct elements ("Fire", "Cold", ...) this monster can cast, resolved by
    // cross-referencing each spell-attack slot's Accuracy-as-spell-Number and
    // each mid-spell slot's SpellId against Spells.AttType.
    IReadOnlyList<string> CastsElements,
    int GameLimit = 0)
{
    // True experience awarded: the raw EXP field × its ExpMulti multiplier
    // (default 1) — the MDB stores a base and a multiplier, and the awarded value
    // is their product (e.g. aged earth dragon 65000 × 40 = 2.6M). Long-typed
    // because a big base × multiplier overflows int. The Game Data Monsters tab
    // shows this same product; consumers that display "exp" should read it, not
    // the raw Exp field.
    public long EffectiveExp => (long)Exp * (ExpMulti > 0 ? ExpMulti : 1);

    // The magic resist a spell is rolled against: the MagicRes field plus any
    // magic-resist ability (36), never below 1 (GAME_MECHANICS "Spell damage —
    // Stock vs Paradigm").
    public int SpellMagicResist
    {
        get
        {
            int mr = MagicRes;
            foreach (MonsterAbilitySlot a in Abilities) if (a.Code == 36) mr += a.Value;
            return Math.Max(1, mr);
        }
    }

    // AntiMagic (ability 51) raises the magic-resist cut's ceiling and lets a
    // TypeOfResists-1 spell be resisted outright.
    public bool AntiMagic => Abilities.Any(a => a.Code == 51);

    // SeeHidden (ability 57) spots a sneaking or hidden character, so no
    // surprise opener lands on it.
    public bool SeesHidden => Abilities.Any(a => a.Code == 57);

    // The level this monster casts spellNumber at, or 0 when it doesn't cast it.
    //
    // Only real SPELL slots (AttType 2) and between-rounds spells count. On a spell
    // slot Accuracy carries the spell's Number and MaxDamage its cast level; on a
    // PHYSICAL slot Accuracy is a to-hit value, so comparing it against a spell
    // number false-matches whenever the two happen to be equal — and then MaxDamage,
    // the attack's damage, gets used as a cast level. That is not hypothetical: 431
    // physical slots in the shipped Paradigm data have an Accuracy equal to some
    // ailment spell's number (AttAcc 60 vs `fear` being the common one), which is
    // what made witnessed-ailment chips expire at the wrong time.
    //
    // On-hit procs (AttHitSpell) are deliberately excluded: a proc is a physical
    // attack rather than a cast, so it has no cast level and doesn't drive spell
    // duration. Slots that can never land (Percent 0) are skipped for the same
    // reason they're skipped in the monster info panel — they can't have applied
    // anything.
    public int CastLevelFor(int spellNumber)
    {
        if (spellNumber <= 0) return 0;
        int best = 0;
        foreach (MonsterAttackSlot a in Attacks)
        {
            if (a.Type != 2 || a.Percent <= 0) continue;
            if (a.Accuracy == spellNumber && a.MaxDamage > best) best = a.MaxDamage;
        }
        foreach (MonsterMidSpellSlot m in MidSpells)
            if (m.SpellId == spellNumber && m.Level > best) best = m.Level;
        return best;
    }

    // Every spell the monster can put on someone: its attack spells, on-hit spells
    // and between-round spells, each from a slot that can fire.
    public IEnumerable<int> SpellsItCasts()
    {
        foreach (MonsterAttackSlot a in Attacks)
        {
            if (a.Percent <= 0) continue;
            if (a.Type == 2 && a.Accuracy > 0) yield return a.Accuracy;
            if (a.HitSpell > 0) yield return a.HitSpell;
        }
        foreach (MonsterMidSpellSlot m in MidSpells)
            if (m.Percent > 0 && m.SpellId > 0) yield return m.SpellId;
    }

    // Whether a physical attack that can land carries this spell as its on-hit
    // effect. Kept apart from CastLevelFor because a proc has no cast level.
    public bool HasHitSpell(int spellNumber)
    {
        if (spellNumber <= 0) return false;
        foreach (MonsterAttackSlot a in Attacks)
            if (a.HitSpell == spellNumber && a.Percent > 0) return true;
        return false;
    }

    // The physical-attack accuracy summary: (majority, max) across every
    // physical/rob slot (Type 1 or 3) with a positive Percent — "majority" is
    // the slot with the highest TruePercent chance, "max" the highest Accuracy
    // value of any such slot. Null when the monster has no physical attack at
    // all (spell-only). This is a typed equivalent of
    // MonstersSectionViewModel.ComputeAttackAccuracy's existing highest-single-
    // chance logic — deliberately NOT the true majority-threshold accuracy
    // formula, which is unconfirmed and not guessed at.
    public (int Majority, int Max)? PhysicalAccuracy
    {
        get
        {
            int maxAcc = 0;
            foreach (MonsterAttackSlot a in Attacks)
            {
                if (a.Type != 1 && a.Type != 3) continue;
                if (a.Percent <= 0) continue;
                if (a.Accuracy > maxAcc) maxAcc = a.Accuracy;
            }
            return PrimaryPhysicalSlot is { } p ? (p.Accuracy, maxAcc) : null;
        }
    }

    // Every physical/rob attack slot's accuracy paired with its use-weight —
    // TruePercent, the decoded probability that sums to ~100 across the physical
    // slots (falls back to the raw Percent when a decode isn't present). Empty for
    // a spell-only / attackless monster. Feeds Monster Intel's weighted "Hits You
    // %" (each attack's own hit chance blended by how often the monster throws it)
    // and the all-accuracies column.
    public IReadOnlyList<(int Accuracy, double Weight)> PhysicalAttacks
    {
        get
        {
            List<(int, double)> list = new();
            foreach (MonsterAttackSlot a in PhysicalAttackSlots)
                list.Add((a.Accuracy, UseWeight(a)));
            return list;
        }
    }

    // The slots behind PhysicalAttacks, for a per-attack breakdown of the blend.
    public IReadOnlyList<MonsterAttackSlot> PhysicalAttackSlots
    {
        get
        {
            List<MonsterAttackSlot> list = new();
            foreach (MonsterAttackSlot a in Attacks)
                if ((a.Type == 1 || a.Type == 3) && a.Percent > 0) list.Add(a);
            return list;
        }
    }

    public static double UseWeight(MonsterAttackSlot a) => a.TruePercent > 0 ? a.TruePercent : a.Percent;

    // The physical/rob slot (Type 1 or 3) with the highest TruePercent chance —
    // the same "majority" slot PhysicalAccuracy tracks — exposed on its own so
    // Monster Intel's rounds-to-kill estimate can also read its damage range,
    // not just its accuracy.
    private MonsterAttackSlot? PrimaryPhysicalSlot
    {
        get
        {
            MonsterAttackSlot? best = null;
            double bestChance = -1;
            foreach (MonsterAttackSlot a in Attacks)
            {
                if (a.Type != 1 && a.Type != 3) continue;
                if (a.Percent <= 0) continue;
                if (a.TruePercent > bestChance) { bestChance = a.TruePercent; best = a; }
            }
            return best;
        }
    }

    // Average damage of the primary physical slot, before the player's
    // damage resist — the other half (with PhysicalAccuracy) of what
    // MonsterMatchupCalculator needs to project a rounds-to-kill estimate.
    public int PrimaryPhysicalAvgDamage
        => PrimaryPhysicalSlot is { } s ? (s.MinDamage + s.MaxDamage) / 2 : 0;

    // Per-attack energy cost of the primary physical slot — Energy / this is the
    // monster's attacks/round with that slot (the same figure the Game-Data
    // readout shows). A slowness debuff raises the effective value; the matchup
    // sim reads it to project the monster's swing count.
    public int PrimaryPhysicalEnergy
        => PrimaryPhysicalSlot is { } s ? s.Energy : 0;
}

// Typed, parsed-once view of the active game-data set's Monsters table (cross-
// referencing Spells for the attack/mid-spell → element resolution). Built
// lazily and dropped on GameDataCache.ActiveSetChanged, mirroring every
// existing per-concern monster index (MonsterResistIndex, MonsterMagicIndex,
// MonsterHpIndex, MonsterLifeIndex, MonsterDeathSummonIndex,
// MonsterSummonTargetsIndex, Services.MonsterSpawnIndex, Services.MonsterDropIndex).
//
// Not a replacement for those indexes: each carries its own edge-case handling
// (permissive vs strict Summoned-By token classification, MinBase-vs-AbilVal
// summon-target fallback, fail-open semantics for unknown monsters, etc.).
public sealed class MonsterCatalog
{
    // Elemental resist ability codes — mirrors MonsterResistIndex exactly (kept
    // in sync there rather than shared via a constants type, since the two
    // classes' Build() loops don't otherwise share code).
    private const int ResistCold = 3;
    private const int ResistFire = 5;
    private const int ResistStone = 65;
    private const int ResistLightning = 66;
    private const int ResistWater = 147;
    private const int MagicalAbilityCode = 28;
    private const int SpellImmuneAbilityCode = 139;
    private const int DodgeAbilityCode = 34;
    private const int NonLivingAbilityCode = 109;

    private const int AttackSlots = 5;
    private const int MidSpellSlots = 5;
    private const int DropSlots = 10;
    private const int AbilitySlots = 10;

    private static readonly string[] AttTypeFields = NumberedFields.Of("AttType-", AttackSlots);
    private static readonly string[] AttAccFields = NumberedFields.Of("AttAcc-", AttackSlots);
    private static readonly string[] AttMaxFields = NumberedFields.Of("AttMax-", AttackSlots);
    private static readonly string[] AttMinFields = NumberedFields.Of("AttMin-", AttackSlots);
    private static readonly string[] AttNameFields = NumberedFields.Of("AttName-", AttackSlots);
    private static readonly string[] AttPercentFields = NumberedFields.Of("Att%-", AttackSlots);
    private static readonly string[] AttTruePercentFields = NumberedFields.Of("AttTrue%-", AttackSlots);
    private static readonly string[] AttEnergyFields = NumberedFields.Of("AttEnergy-", AttackSlots);
    private static readonly string[] AttHitSpellFields = NumberedFields.Of("AttHitSpell-", AttackSlots);
    private static readonly string[] MidSpellFields = NumberedFields.Of("MidSpell-", MidSpellSlots);
    private static readonly string[] MidSpellPercentFields = NumberedFields.Of("MidSpell%-", MidSpellSlots);
    private static readonly string[] MidSpellLevelFields = NumberedFields.Of("MidSpellLVL-", MidSpellSlots);
    private static readonly string[] DropItemFields = NumberedFields.Of("DropItem-", DropSlots);
    private static readonly string[] DropPercentFields = NumberedFields.Of("DropItem%-", DropSlots);
    private static readonly string[] AbilFields = NumberedFields.Of("Abil-", AbilitySlots);
    private static readonly string[] AbilValFields = NumberedFields.Of("AbilVal-", AbilitySlots);

    private readonly GameDataCache _cache;
    private Dictionary<int, MonsterCatalogEntry>? _byNumber;
    // Spell Number → AttType (element), built alongside the catalog off the same
    // one-time Spells read. Exposed so Monster Intel's spell ranking reuses it
    // instead of re-reading Spells (which Build() has already evicted).
    private Dictionary<int, int>? _spellAttType;
    // Monsters out of play — "In Game" = 0, or a stray (StrayMonsterRule): the Game
    // Data Browser's Unobtainable list. Kept in the catalog so a lookup by number still
    // resolves, but left out of InPlay.
    private HashSet<int>? _outOfPlay;
    private readonly Func<Map.RoomKey, Map.Room?>? _getRoom;

    public MonsterCatalog(GameDataCache cache, Func<Map.RoomKey, Map.Room?>? getRoom = null)
    {
        ArgumentNullException.ThrowIfNull(cache);
        _cache = cache;
        _getRoom = getRoom;
        _cache.ActiveSetChanged += _ => { _byNumber = null; _spellAttType = null; _outOfPlay = null; };
        _cache.TableRecordsChanged += _ => { _byNumber = null; _spellAttType = null; _outOfPlay = null; };
    }

    // The monster record for Number, or null when unknown in the active set.
    public MonsterCatalogEntry? Get(int number)
        => Build().TryGetValue(number, out MonsterCatalogEntry? e) ? e : null;

    public IReadOnlyCollection<MonsterCatalogEntry> All => Build().Values;

    // The monsters actually placed in the realm — the same set the Game Data
    // Browser's Monsters tab lists.
    public IEnumerable<MonsterCatalogEntry> InPlay
    {
        get
        {
            Dictionary<int, MonsterCatalogEntry> map = Build();
            return map.Values.Where(e => !_outOfPlay!.Contains(e.Number));
        }
    }

    // Whether the monster is on the Game Data Browser's Unobtainable list. Room
    // tooltips leave these out, so a monster that can never appear isn't shown where
    // it can't be met.
    public bool IsOutOfPlay(int number)
    {
        Build();
        return _outOfPlay!.Contains(number);
    }

    // Spell Number → AttType across the active set, resolved once (the same map
    // the catalog uses internally to roll up each monster's cast elements).
    public IReadOnlyDictionary<int, int> SpellAttType { get { Build(); return _spellAttType!; } }

    private Dictionary<int, MonsterCatalogEntry> Build()
    {
        if (_byNumber is { } cached) return cached;

        // Spell Number → AttType (element) + full formula, resolved once and reused
        // for every monster's spell-attack/mid-spell slots — the AttType map feeds
        // the cast-elements rollup (as MonsterMdbInfoBuilder.ResolveSpellEffect and
        // MonsterSummonTargetsIndex each do independently); the formula map feeds the
        // per-slot single-cast damage. Both drop with the Spells eviction below.
        Dictionary<int, int> spellAttType = new();
        Dictionary<int, SpellFormulaInput> spellFormulas = new();
        GameTable? spells = _cache.GetTable("Spells");
        if (spells is not null)
            foreach (GameRow row in spells.Rows)
                if (TryInt(row, "Number", out int spellNum))
                {
                    spellAttType[spellNum] = TryInt(row, "AttType", out int at) ? at : -1;
                    spellFormulas[spellNum] = SpellFormulaReader.Read(row);
                }

        Dictionary<int, MonsterCatalogEntry> map = new();
        HashSet<int> outOfPlay = new();
        GameTable? doc = _cache.GetTable("Monsters");
        StringPool strings = _cache.Strings;
        if (doc is not null)
            foreach (GameRow row in doc.Rows)
                if (TryInt(row, "Number", out int number))
                {
                    map[number] = BuildEntry(row, number, spellAttType, spellFormulas, strings);
                    if (StrayMonsterRule.IsOutOfPlay(row, _getRoom)) outOfPlay.Add(number);
                }

        _cache.EvictTable("Monsters");
        _cache.EvictTable("Spells");
        _byNumber = map;
        _spellAttType = spellAttType;
        _outOfPlay = outOfPlay;
        return map;
    }

    // An attack's name ("hits", "bites") repeats across thousands of monsters: kept
    // through the load's string pool, one copy each.
    private static MonsterCatalogEntry BuildEntry(
        GameRow row, int number, IReadOnlyDictionary<int, int> spellAttType,
        IReadOnlyDictionary<int, SpellFormulaInput> spellFormulas, StringPool strings)
    {
        // A spell slot / mid-spell casts once when it lands, so its damage is the
        // linked spell's single-cast range (no player per-round energy fold),
        // scaled to the monster's assigned cast level. EndCast chains resolve
        // through the same formula map.
        Func<int, SpellFormulaInput?> resolveFormula =
            n => spellFormulas.TryGetValue(n, out SpellFormulaInput f) ? f : null;

        List<MonsterAttackSlot> attacks = new();
        for (int i = 0; i < AttackSlots; i++)
        {
            int type = ReadInt(row, AttTypeFields[i]);
            if (type is < 1 or > 3) continue;
            int accuracy = ReadInt(row, AttAccFields[i]);
            int castLevel = ReadInt(row, AttMaxFields[i]);   // Type 2: AttMax holds the cast level
            (int dmgMin, int dmgMax) = type == 2
                ? ResolveSpellDamage(accuracy, castLevel, resolveFormula)
                : (0, 0);
            attacks.Add(new MonsterAttackSlot(
                Name: strings.Get(ReadString(row, AttNameFields[i])),
                Type: type,
                Percent: ReadInt(row, AttPercentFields[i]),
                TruePercent: ReadDouble(row, AttTruePercentFields[i]),
                MinDamage: ReadInt(row, AttMinFields[i]),
                MaxDamage: ReadInt(row, AttMaxFields[i]),
                Accuracy: accuracy,
                Energy: ReadInt(row, AttEnergyFields[i]),
                HitSpell: ReadInt(row, AttHitSpellFields[i]),
                SpellDmgMin: dmgMin,
                SpellDmgMax: dmgMax,
                SpellMagicRes: type == 2 ? ResolveSpellMagicRes(accuracy, resolveFormula) : null));
        }

        // MidSpell%-N is a cumulative threshold across the 5 slots; resolve to
        // the per-slot delta once here (mirrors MonsterMdbInfoBuilder's existing
        // identical decode) so every consumer reads the real per-slot chance.
        List<MonsterMidSpellSlot> midSpells = new();
        int cumulative = 0;
        for (int i = 0; i < MidSpellSlots; i++)
        {
            int spellId = ReadInt(row, MidSpellFields[i]);
            if (spellId == 0) continue;
            int threshold = ReadInt(row, MidSpellPercentFields[i]);
            int delta = threshold - cumulative;
            cumulative = threshold;
            int level = ReadInt(row, MidSpellLevelFields[i]);
            (int mdMin, int mdMax) = ResolveSpellDamage(spellId, level, resolveFormula);
            midSpells.Add(new MonsterMidSpellSlot(spellId, delta, level, mdMin, mdMax,
                ResolveSpellMagicRes(spellId, resolveFormula)));
        }

        List<MonsterDropSlot> drops = new();
        for (int i = 0; i < DropSlots; i++)
        {
            int itemId = ReadInt(row, DropItemFields[i]);
            if (itemId == 0) continue;
            drops.Add(new MonsterDropSlot(itemId, ReadInt(row, DropPercentFields[i])));
        }

        List<MonsterAbilitySlot> abilities = new();
        Dictionary<int, int> resists = new();
        int magical = 0, spellImmune = 0, dodge = 0;
        bool nonLiving = false;
        for (int i = 0; i < AbilitySlots; i++)
        {
            int code = ReadInt(row, AbilFields[i]);
            if (code == 0) continue;
            int val = ReadInt(row, AbilValFields[i]);
            abilities.Add(new MonsterAbilitySlot(code, val));

            if (IsElementalResistCode(code) && val != 0) resists[code] = val;
            else if (code == MagicalAbilityCode) magical = val;
            else if (code == SpellImmuneAbilityCode) spellImmune = val;
            else if (code == DodgeAbilityCode) dodge = val;
            else if (code == NonLivingAbilityCode) nonLiving = true;
        }

        // Spell-cast elemental rollup: every spell-attack slot's Accuracy field
        // (which holds a spell Number for Type == 2) and every mid-spell slot's
        // SpellId, resolved through the AttType table built once in Build().
        // Excludes AttType 4 (Normal/Magic-Resist-gated, not an "element" in the
        // deterministic-resist sense) and unresolved (-1) spells; a Poison
        // (6) cast is still surfaced, matching LookupEnums.FormatSpellAttackType's
        // own naming.
        HashSet<string> castsElements = new(StringComparer.Ordinal);
        foreach (MonsterAttackSlot a in attacks)
            if (a.Type == 2 && spellAttType.TryGetValue(a.Accuracy, out int at))
                AddElement(castsElements, at);
        foreach (MonsterMidSpellSlot m in midSpells)
            if (spellAttType.TryGetValue(m.SpellId, out int at))
                AddElement(castsElements, at);

        return new MonsterCatalogEntry(
            Number: number,
            Name: ReadString(row, "Name"),
            Type: ReadInt(row, "Type"),
            Align: ReadInt(row, "Align"),
            Undead: ReadInt(row, "Undead") != 0,   // MDB stores True as -1 (255) — never == 1
            Exp: ReadInt(row, "EXP"),
            ExpMulti: ReadInt(row, "ExpMulti"),
            RegenTime: ReadDouble(row, "RegenTime"),
            Hp: ReadInt(row, "HP"),
            HpRegen: ReadInt(row, "HPRegen"),
            ArmourClass: ReadInt(row, "ArmourClass"),
            DamageResist: ReadInt(row, "DamageResist"),
            MagicRes: ReadInt(row, "MagicRes"),
            FollowPercent: ReadInt(row, "Follow%"),
            CharmLevel: ReadInt(row, "CharmLVL"),
            CashRunic: ReadInt(row, "R"),
            CashPlatinum: ReadInt(row, "P"),
            CashGold: ReadInt(row, "G"),
            CashSilver: ReadInt(row, "S"),
            CashCopper: ReadInt(row, "C"),
            Weapon: ReadInt(row, "Weapon"),
            CreateSpell: ReadInt(row, "CreateSpell"),
            DeathSpell: ReadInt(row, "DeathSpell"),
            BsDefense: ReadInt(row, "BSDefense"),
            Energy: ReadInt(row, "Energy"),
            AvgDamage: ReadDouble(row, "AvgDmg"),
            Attacks: attacks,
            MidSpells: midSpells,
            Drops: drops,
            Abilities: abilities,
            ElementalResists: resists,
            Magical: magical,
            SpellImmunity: spellImmune,
            Dodge: dodge,
            NonLiving: nonLiving,
            CastsElements: new List<string>(castsElements),
            GameLimit: ReadInt(row, "GameLimit"));
    }

    // The single-cast damage range for a monster's assigned spell: the linked
    // spell's formula scaled to the monster's cast level, WITHOUT the player
    // per-round energy multiplier (the monster casts it once when the attack
    // lands; the spell's own EnergyCost is a player-cadence field — the monster
    // has its own attack-energy budget). (0, 0) for an unresolved spell or one
    // that deals no damage (a pure ailment/summon/flavor spell). The stored range
    // can be inverted (min > max) or negative in the raw data, so it's ordered
    // low→high and non-positive maxima are dropped.
    private static (int Min, int Max) ResolveSpellDamage(
        int spellNumber, int castLevel, Func<int, SpellFormulaInput?> resolveFormula)
    {
        if (resolveFormula(spellNumber) is not { } f) return (0, 0);
        long a = SpellCalculator.SingleCastMinDamage(f, castLevel, resolveFormula);
        long b = SpellCalculator.SingleCastMaxDamage(f, castLevel, resolveFormula);
        long lo = System.Math.Min(a, b), hi = System.Math.Max(a, b);
        if (hi <= 0) return (0, 0);
        if (lo < 0) lo = 0;
        return ((int)lo, (int)hi);
    }

    private static MonsterSpellMagicRes? ResolveSpellMagicRes(
        int spellNumber, Func<int, SpellFormulaInput?> resolveFormula) =>
        resolveFormula(spellNumber) is { } f
            ? new MonsterSpellMagicRes(SpellDamageCalculator.UsesMagicResist(f), f.TypeOfResists,
                SpellDamageCalculator.Element(f))
            : null;

    private static void AddElement(HashSet<string> into, int attType)
    {
        if (attType is < 0 or 4) return;   // unresolved, or Normal/Magic-Resist — not an elemental cast
        if (LookupEnums.FormatSpellAttackType(attType.ToString(Inv)) is { } name
            && !name.StartsWith("Unknown(", StringComparison.Ordinal))
            into.Add(name);
    }

    private static bool IsElementalResistCode(int code) =>
        code is ResistCold or ResistFire or ResistStone or ResistLightning or ResistWater;

    private static readonly System.Globalization.CultureInfo Inv =
        System.Globalization.CultureInfo.InvariantCulture;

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

    private static string ReadString(GameRow el, string field)
    {
        if (!el.TryGetProperty(field, out GameValue v)) return string.Empty;
        return v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : string.Empty;
    }

    private static bool TryInt(GameRow row, string prop, out int value)
    {
        value = 0;
        return row.TryGetProperty(prop, out GameValue el)
            && el.ValueKind == JsonValueKind.Number
            && el.TryGetInt32(out value);
    }
}
