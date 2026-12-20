using System.Text.Json;
using MudPlay.Game.Calculators;
using MudPlay.Game.Inventory;
using MudPlay.Game.Quests;
using MudPlay.Game.Spells;
using MudPlay.Models.GameData;
using MudPlay.Models.Profile;
using MudPlay.Services;

namespace MudPlay.Game.Simulation;

// Assembles the SimCharacter a loop simulation plays from the character as the
// client knows them right now: the stat screen, worn gear, obtained spells, and
// the live Combat / Health / Spells settings. Offense and defense come from the
// same recipes Monster Intel uses (CharacterCalculator.BuildNormalAttackProfile,
// IncomingHitEstimator.BuildLiveDefense), so the simulation and the Intel window
// never disagree about a matchup.
public static class SimCharacterBuilder
{
    public static SimCharacter Build(
        PlayerStats stats,
        IReadOnlyList<EquippedItem> worn,
        EncumbranceReading encumbrance,
        IReadOnlyList<KnownSpell> obtainedSpells,
        GameDataCache gameData,
        int weaponHitMagic,
        CombatSettings combat,
        HealthSettings health,
        SpellsSettings spells,
        BuffSettings? buffs,
        IReadOnlyList<QuestBonus>? questBonuses,
        Func<int, MonsterOverlay> overlay,
        Func<int, string?> spellShortByNumber,
        int alignmentValue,
        int defaultMaxHp,
        int defaultMaxMana)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(worn);
        ArgumentNullException.ThrowIfNull(obtainedSpells);
        ArgumentNullException.ThrowIfNull(gameData);

        RealmType realm = gameData.ActiveRealm;
        PlayerMatchupProfile melee = CharacterCalculator.BuildNormalAttackProfile(stats, worn, encumbrance, gameData);
        PlayerDefenseProfile defense = IncomingHitEstimator.BuildLiveDefense(
            stats, worn, encumbrance, gameData, buffs, obtainedSpells, questBonuses);

        IReadOnlyDictionary<string, SimSpell> spellMap = BuildSpells(stats, worn, obtainedSpells, gameData, realm);
        return new SimCharacter(
            realm, stats.Level, stats.MaxHits, stats.MaxMana,
            melee, weaponHitMagic, defense,
            BuildRegen(stats, worn, gameData, questBonuses, realm),
            spellMap,
            combat, health, spells, overlay,
            number => number > 0 ? spellShortByNumber(number) : null,
            alignmentValue,
            BuildBuffs(buffs, obtainedSpells, spellMap, realm),
            DefaultMaxHp: defaultMaxHp, DefaultMaxMana: defaultMaxMana,
            SpellDefense: PlayerSpellDefense.From(stats, worn, gameData));
    }

    // The solo self-buffs of the Buffs list, in the order the casting engine walks
    // them (BuffPriorityOrder): a self-cast slot (CastOnSelf), or a whole-party spell
    // that's on and allowed solo (WholePartyOn + CastSolo) — a lone character is a
    // party of one. Item-cast tokens and dark-only light spells are left out. A roll
    // threshold counts only once it's in rolled-percent units (always on Paradigm,
    // which reads the roll off `abil 145`).
    private static IReadOnlyList<SimBuff> BuildBuffs(
        BuffSettings? buffs, IReadOnlyList<KnownSpell> obtained,
        IReadOnlyDictionary<string, SimSpell> spellMap, RealmType realm)
    {
        if (buffs is null) return Array.Empty<SimBuff>();
        var targets = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (KnownSpell k in obtained) targets.TryAdd(k.Short, k.Targets);
        bool WholeParty(string? code) => code is not null && targets.TryGetValue(code, out int t) && BuffClassifier.IsWholeParty(t);

        var list = new List<SimBuff>();
        foreach (BuffSlot slot in BuffPriorityOrder.InPriorityOrder(buffs.Slots, buffs.PriorityTopDown, buffs.ManualOrder,
                     s => BuffPriorityOrder.Category(ItemCastToken.IsToken(s.Spell), WholeParty(s.Spell))))
        {
            if (string.IsNullOrWhiteSpace(slot.Spell) || slot.OnlyWhenDark || ItemCastToken.IsToken(slot.Spell)) continue;
            if (!spellMap.ContainsKey(slot.Spell)) continue;
            bool selfCast = WholeParty(slot.Spell) ? slot.WholePartyOn && slot.CastSolo : slot.CastOnSelf;
            if (!selfCast) continue;
            int? rerollBelow = slot.RerollThresholdIsRoll || realm == RealmType.ParaMud ? slot.RerollThreshold : null;
            list.Add(new SimBuff(slot.Spell, slot.RecastMarginSec, slot.OnlyWhenHpFull, slot.OnlyWhenMaFull,
                slot.CastBeforeRestingForMana, rerollBelow, slot.RerollCount, slot.RerollInfinite,
                slot.BlessIfAboveMa, slot.BlessWhileResting, slot.BlessDuringCombat));
        }
        return list;
    }

    // The character's alignment number: the exact evil points when Paradigm's `pro`
    // has shown them, else the value of the who title's band (Stock never shows the
    // points), else Neutral.
    public static int AlignmentValue(double? evilPoints, string? alignmentTitle) =>
        evilPoints is { } ep ? (int)ep : AlignmentBands.ValueOf(alignmentTitle) ?? 0;

    // Per-tick regen from the stat formulas (CharacterCalculator.CalcHpRegen /
    // CalcManaRegen) with gear, race, class and quest regen percents folded in.
    //
    // Stock pays the idle HP amount and the mana amount every 30 s and adds a
    // separate rest tick of three times the idle amount.
    //
    // Paradigm, as measured (GAME_MECHANICS "Rest and meditate tick timing"): mana
    // whole every 30 s; standing HP a third of the idle amount, fraction dropped,
    // every 10 s; resting a gain every 5 s, three of that third and then three of the
    // whole idle amount. The third is of the amount before the regen percent, and
    // what the percent adds comes on the last gain of each three. A third is kept to
    // at least 1, as the idle amount itself is: no capture has shown a character
    // whose idle amount is under 3.
    internal static SimRegen BuildRegen(
        PlayerStats stats, IReadOnlyList<EquippedItem> worn, GameDataCache gameData,
        IReadOnlyList<QuestBonus>? questBonuses, RealmType realm)
    {
        int mageryType = 0, mageryLevel = 0;
        if (gameData.FindRowByName("Classes", stats.Class) is GameRow cls)
        {
            mageryType = ReadInt(cls, "MageryType");
            mageryLevel = ReadInt(cls, "MageryLVL");
        }
        EquipmentStatSummary t = CharacterCalculator.CharacterTotals(stats, worn, gameData, questBonuses);

        int hpPct = t.HpRegenPercent, mpPct = t.MpRegenPercent;
        int level = stats.Level, health = stats.Health, intel = stats.Intellect, wil = stats.Willpower, cha = stats.Charm;
        bool paradigm = realm == RealmType.ParaMud;
        double Idle(int extra) => CharacterCalculator.CalcHpRegen(level, health, hpPct + extra, false, realm);
        int idleBase = CharacterCalculator.CalcHpRegen(level, health, 0, false, realm);
        double IdleThird(int extra) => CharacterCalculator.ParadigmHpRegenThird(idleBase);
        double PercentExtra(int extra) => Idle(extra) - idleBase;
        double Mana(int extra) => CharacterCalculator.CalcManaRegen(level, intel, wil, cha,
            mageryType, mageryLevel, mpPct + extra, false, realm);
        double meditating = CharacterCalculator.CalcManaRegen(level, intel, wil, cha,
            mageryType, mageryLevel, mpPct, true, realm);
        return paradigm
            ? new SimRegen(
                HpStanding: IdleThird, HpResting: Idle, MaStanding: Mana, MaMeditating: meditating,
                RealmRegenProfile.ParaMud, RestReplacesStanding: true,
                HpRestingLow: IdleThird, RestRun: 3, HpLowExtra: PercentExtra)
            : new SimRegen(
                HpStanding: Idle,
                HpResting: extra => CharacterCalculator.CalcHpRegen(level, health, hpPct + extra, true, realm),
                MaStanding: Mana, MaMeditating: meditating,
                RealmRegenProfile.Stock, RestReplacesStanding: false);
    }

    private static IReadOnlyDictionary<string, SimSpell> BuildSpells(
        PlayerStats stats, IReadOnlyList<EquippedItem> worn, IReadOnlyList<KnownSpell> obtained,
        GameDataCache gameData, RealmType realm)
    {
        int bonus = CharacterCalculator.SpellDamageBonus(stats, worn, gameData);
        var map = new Dictionary<string, SimSpell>(StringComparer.OrdinalIgnoreCase);
        foreach (KnownSpell known in obtained)
        {
            if (string.IsNullOrWhiteSpace(known.Short)) continue;
            SpellFormulaInput f = known.Formula;
            // Fires per round = floor(1000 / EnergyCost) for an in-round spell
            // (GAME_MECHANICS "Combat spells: engaged once, auto-repeat per round").
            int fires = f.EnergyCost is > 0 and <= 1000 ? Math.Max(1, 1000 / f.EnergyCost) : 1;
            map.TryAdd(known.Short, new SimSpell(
                known.Short, known.Number, f.ManaCost, fires,
                SpellCastChance.Compute(stats.Spellcasting, f.Diff, known.Magery == SpellCastChance.KaiMagery,
                    realm == RealmType.ParaMud),
                SpellCalculator.MinDamage(f, stats.Level, spellDamageBonus: bonus, realm: realm),
                SpellCalculator.MaxDamage(f, stats.Level, spellDamageBonus: bonus, realm: realm),
                SpellDamageCalculator.UsesMagicResist(f), f.TypeOfResists, f.AttType,
                SpellCalculator.SingleCastMinHeal(f, stats.Level),
                SpellCalculator.SingleCastMaxHeal(f, stats.Level),
                DurationSeconds: SpellCalculator.Duration(f, stats.Level) * SpellCalculator.SpellRoundSecondsWallClock,
                ManaRegenMin: RegenRange(f, stats.Level, RegenSpellClassifier.ManaRegenCode).Min,
                ManaRegenMax: RegenRange(f, stats.Level, RegenSpellClassifier.ManaRegenCode).Max,
                HpRegenMin: RegenRange(f, stats.Level, RegenSpellClassifier.HpRegenCode).Min,
                HpRegenMax: RegenRange(f, stats.Level, RegenSpellClassifier.HpRegenCode).Max,
                Debuff: MonsterDebuffCalculator.AffectsMonsterStats(known)
                    ? MonsterDebuffCalculator.Fold(new[] { known }, stats.Level) : default));
        }
        return map;
    }

    // The regen percent a spell adds while it's up: a stored value is fixed, a 0 is
    // rolled from the spell's level-scaled range each cast (GAME_MECHANICS "Mana
    // regeneration & the ManaRgn breakpoints"). A negative stored HP-regen value is
    // left out rather than guessed at, so the HP side only ever adds regen.
    private static (int Min, int Max) RegenRange(in SpellFormulaInput f, int level, int code)
    {
        foreach (SpellAbility a in f.Abilities)
        {
            if (a.Code != code) continue;
            if (a.Value != 0) return code == RegenSpellClassifier.HpRegenCode && a.Value < 0 ? (0, 0) : (a.Value, a.Value);
            (long lo, long hi) = SpellCalculator.AffectMagnitude(f, level);
            return ((int)lo, (int)hi);
        }
        return (0, 0);
    }

    private static int ReadInt(GameRow row, string name) =>
        row.TryGetProperty(name, out GameValue v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int i) ? i : 0;
}
