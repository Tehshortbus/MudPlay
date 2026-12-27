using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using MudPlay.Models.Profile;

namespace MudPlay.Services;

// One-time, per-profile schema upgrades. Applied on load (ProfileService.Load)
// before ProfileLoaded fires, so per-character services see the migrated shape.
// Each step is gated on CharacterProfile.SchemaVersion and bumps it, so a
// profile migrates exactly once and re-running Apply is a no-op.
public static class ProfileMigrations
{
    // Bring profile up to CharacterProfile.CurrentSchemaVersion. Returns true
    // when anything changed, so the caller can persist the upgraded profile.
    // log hears of a step that throws saved figures away.
    public static bool Apply(CharacterProfile profile, LogService? log = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        bool changed = false;

        // v1 → v2: the default keybindings and toolbar layout were overhauled.
        // Reset every existing profile onto the new defaults by dropping its
        // stored keybind + toolbar-layout deltas. Auto-mode and all other
        // settings are deliberately left untouched.
        if (profile.SchemaVersion < 2)
        {
            if (profile.BuiltInKeybindings is not null)
                profile.BuiltInKeybindings = null;
            ResetToolbarLayout(profile);
            profile.SchemaVersion = 2;
            changed = true;
        }

        // v2 → v3: the self-bless slots and the "when HP/MA full" downtime buffs
        // moved off the Spells settings tab into the character's ONE unified buff
        // list (CharacterProfile.PartyBuffs), edited live in the Buff Watchdog.
        // Fold the stored config into that list as CastOnSelf slots and clear the
        // migrated fields so the engine reads them from a single place. (Mana-regen
        // and the room-light spell keep their own consumers for now and fold later.)
        if (profile.SchemaVersion < 3)
        {
            FoldSelfBlessIntoUnifiedList(profile);
            profile.SchemaVersion = 3;
            changed = true;
        }

        // v3 → v4: the mana-regen buff (+ its reroll config) and the room-light spell
        // also move off the Spells tab into the unified buff list — mana-regen as a
        // maintained CastOnSelf slot carrying its reroll threshold / cap, room-light as
        // a CastOnSelf slot flagged "only when dark" (its prior reactive behaviour).
        if (profile.SchemaVersion < 4)
        {
            FoldManaRegenAndLightIntoUnifiedList(profile);
            profile.SchemaVersion = 4;
            changed = true;
        }

        // v4 → v5: "bless if above", "bless self while resting" and "bless self
        // during combat" stopped being one setting for every buff and became three
        // conditions on each buff slot. Copy what the character had onto every slot
        // it already has, so nothing casts differently after the update.
        if (profile.SchemaVersion < 5)
        {
            CopyBlessGatesOntoBuffSlots(profile);
            profile.SchemaVersion = 5;
            changed = true;
        }

        // v5 → v6: "bless party while resting / during combat" went the same way.
        // A buff's own two switches now cover its casts on the party as well as on
        // the character, so the party pair is folded into the slots that cast there.
        if (profile.SchemaVersion < 6)
        {
            FoldPartyBlessGatesIntoBuffSlots(profile);
            profile.SchemaVersion = 6;
            changed = true;
        }

        // v6 → v7: the spell-type priority list gained Priority buffs and a new default
        // order. A list nobody had reordered moves to the new default; an edited one
        // keeps its order and gets Priority buffs at the end.
        if (profile.SchemaVersion < 7)
        {
            AdoptPriorityBuffsRank(profile);
            profile.SchemaVersion = 7;
            changed = true;
        }

        // v7 → v8: GOTO favourites and game-data triggers moved from the game-data
        // set to the character. A profile from before takes a copy of the shared
        // lists the first time it loads (FavoritesStore, TriggerEngine).
        if (profile.SchemaVersion < 8)
        {
            profile.PredatesOwnLists = true;
            profile.SchemaVersion = 8;
            changed = true;
        }

        // v8 → v9: the drafted quest checklists gained a line for each step that
        // happens on a monster's death. A step tick is kept as the number of its
        // checkbox, so ticks saved before would slide onto the wrong steps. Where the
        // new lines fall depends on the game data, which isn't here, so the profile
        // is only marked; QuestTickMigration moves the ticks when the Quest tab loads.
        if (profile.SchemaVersion < 9)
        {
            profile.QuestTicksPredateKillSteps =
                profile.QuestLog?.Any(p => p.CheckedSteps is { Count: > 0 }) == true;
            profile.SchemaVersion = 9;
            changed = true;
        }

        // v9 → v10: Monster Intel's observations counted every spell cast as a
        // missed weapon swing (the cast line has the shape of a miss), so a caster's
        // saved records read 0 landed of thousands of swings never made. The saved
        // swing counts can't be told apart from real ones, so they start over (user,
        // 2026-10-10).
        if (profile.SchemaVersion < 10)
        {
            int reset = ResetWeaponSwingTallies(profile);
            if (reset > 0)
                log?.Info("ProfileMigrations",
                    $"Monster observations: weapon swing counts reset on {reset} record(s); "
                    + "older versions counted spell casts as missed swings.");
            profile.SchemaVersion = 10;
            changed = true;
        }

        // v10 → v11: every healing setting moved off the Health, Spells and Party
        // sections into its own Healing section, edited in the Party & Healing window.
        // The values come across as they were; each combat profile's copies move when
        // CombatProfileManager next seeds (CombatProfileSettings.HealingSectionVersion).
        if (profile.SchemaVersion < 11)
        {
            MoveHealingIntoOwnSection(profile, log);
            profile.SchemaVersion = 11;
            changed = true;
        }

        return changed;
    }

    private static void MoveHealingIntoOwnSection(CharacterProfile profile, LogService? log)
    {
        // Nothing stored to move: the healing section's own defaults are the old ones.
        if (profile.Settings is not { } stored || stored.ContainsKey("Healing")
            || !(stored.ContainsKey("Health") || stored.ContainsKey("Spells") || stored.ContainsKey("Party"))) return;
        HealingSettings healing = HealingMigration.FromSections(
            ReadStored<HealthSettings>(profile, "Health"),
            ReadStored<SpellsSettings>(profile, "Spells"),
            ReadStored<PartySettings>(profile, "Party"));
        if (SettingsSection.Write(profile, "Healing", healing, "the healing migration"))
            log?.Info("ProfileMigrations",
                "Healing settings moved from Settings → Health / Spells / Party into the Party & Healing window's own section.");
    }

    // Zero what the weapon hit rate is worked out from, hits and misses together:
    // old hits left beside zeroed misses would read as never missing. Everything
    // else on a record (the no-effect discoveries, when it was first and last seen)
    // was not derived from the miscounted line and stays. Returns how many records
    // had something to reset.
    private static int ResetWeaponSwingTallies(CharacterProfile profile)
    {
        if (profile.MonsterObservations is not { } records) return 0;
        int reset = 0;
        foreach (MonsterObservation o in records)
        {
            if (o.HitCount == 0 && o.MissCount == 0) continue;
            o.HitCount = 0;
            o.HitDamageMin = 0;
            o.HitDamageMax = 0;
            o.HitDamageSum = 0;
            o.MissCount = 0;
            reset++;
        }
        return reset;
    }

    // Place Priority buffs in the stored spell-type priority lists: the character's
    // own Spells section and each combat profile's copy. The section is read as raw
    // JSON because an older profile lacks some ranks altogether, and a rank missing
    // from the file must count as what it meant then (Emergency heal first,
    // Downed-ally heal fourth), not as today's default for a fresh profile.
    private static void AdoptPriorityBuffsRank(CharacterProfile profile)
    {
        if (profile.Settings is { } settings && settings.TryGetValue("Spells", out JsonElement json)
            && json.ValueKind == JsonValueKind.Object)
        {
            int Stored(string name, int thenDefault) =>
                json.TryGetProperty(name, out JsonElement v) && v.TryGetInt32(out int n) ? n : thenDefault;
            int[] nine =
            {
                Stored(nameof(SpellsSettings.PriorityEmergencyHeal), 1),
                Stored(nameof(SpellsSettings.PriorityMinorPartyHeal), 2),
                Stored(nameof(SpellsSettings.PriorityMajorPartyHeal), 3),
                Stored(nameof(SpellsSettings.PriorityDownedAllyHeal), 4),
                Stored(nameof(SpellsSettings.PriorityMinorSelfHeal), 5),
                Stored(nameof(SpellsSettings.PriorityMajorSelfHeal), 6),
                Stored(nameof(SpellsSettings.PriorityCuring), 7),
                Stored(nameof(SpellsSettings.PriorityBuffing), 8),
                Stored(nameof(SpellsSettings.PriorityDebuffing), 9),
            };
            SpellsSettings spells = ReadStored<SpellsSettings>(profile, "Spells");
            (int[] kept, int priorityBuffs) = SpellCategoryRanks.AdoptPriorityBuffs(nine);
            spells.PriorityEmergencyHeal = kept[0];
            spells.PriorityMinorPartyHeal = kept[1];
            spells.PriorityMajorPartyHeal = kept[2];
            spells.PriorityDownedAllyHeal = kept[3];
            spells.PriorityMinorSelfHeal = kept[4];
            spells.PriorityMajorSelfHeal = kept[5];
            spells.PriorityCuring = kept[6];
            spells.PriorityBuffing = kept[7];
            spells.PriorityDebuffing = kept[8];
            spells.PriorityPriorityBuffs = priorityBuffs;
            SettingsSection.Write(profile, "Spells", spells, Upgrade);
        }

        // A combat profile's copy has always been saved with all nine ranks.
        foreach (CombatSpellProfile combat in profile.CombatProfiles?.Profiles ?? new List<CombatSpellProfile>())
        {
            CombatProfileSpells s = combat.Spells;
            (int[] kept, int priorityBuffs) = SpellCategoryRanks.AdoptPriorityBuffs(new[]
            {
                s.PriorityEmergencyHeal, s.PriorityMinorPartyHeal, s.PriorityMajorPartyHeal,
                s.PriorityDownedAllyHeal, s.PriorityMinorSelfHeal, s.PriorityMajorSelfHeal,
                s.PriorityCuring, s.PriorityBuffing, s.PriorityDebuffing,
            });
            s.PriorityEmergencyHeal = kept[0];
            s.PriorityMinorPartyHeal = kept[1];
            s.PriorityMajorPartyHeal = kept[2];
            s.PriorityDownedAllyHeal = kept[3];
            s.PriorityMinorSelfHeal = kept[4];
            s.PriorityMajorSelfHeal = kept[5];
            s.PriorityCuring = kept[6];
            s.PriorityBuffing = kept[7];
            s.PriorityDebuffing = kept[8];
            s.PriorityPriorityBuffs = priorityBuffs;
        }
    }

    // Fold the stored Party rest / combat switches into the buff slots, which carry
    // the self pair from the step before. A slot cast only on party members takes the
    // party values. A slot cast both ways (on the character and on members, or a
    // whole-party spell also cast solo) keeps a switch on when either side had it on,
    // so no cast it used to make is lost. A slot cast only on the character is left.
    //
    // A whole-party spell can't be told from the slot alone (that needs the spell
    // record), so it is read off the targeting: nothing aimed, the Party toggle on.
    private static void FoldPartyBlessGatesIntoBuffSlots(CharacterProfile profile)
    {
        if (profile.PartyBuffs is not { Slots.Count: > 0 } buffs) return;
        PartySettings party = ReadStored<PartySettings>(profile, "Party");
        foreach (BuffSlot slot in buffs.Slots)
        {
            bool aimedAtMembers = slot.AllMembers || slot.Targets.Count > 0;
            bool wholeParty = !slot.CastOnSelf && !aimedAtMembers && slot.WholePartyOn;
            if (!aimedAtMembers && !wholeParty) continue;
            bool alsoOnSelf = wholeParty ? slot.CastSolo : slot.CastOnSelf;
            slot.BlessWhileResting = party.BlessWhileResting || (alsoOnSelf && slot.BlessWhileResting);
            slot.BlessDuringCombat = party.BlessDuringCombat || (alsoOnSelf && slot.BlessDuringCombat);
        }
    }

    // Stamp the Health "bless if above" and Spells rest / combat switches onto every
    // existing buff slot. They come from the character's own stored sections, the
    // same place the casting engine read them from (and the active combat profile
    // mirrors those sections, so its values are the ones copied). The stored values
    // stay where they are, unread.
    private static void CopyBlessGatesOntoBuffSlots(CharacterProfile profile)
    {
        if (profile.PartyBuffs is not { Slots.Count: > 0 } buffs) return;
        HealthSettings health = ReadStored<HealthSettings>(profile, "Health");
        SpellsSettings spells = ReadStored<SpellsSettings>(profile, "Spells");
        foreach (BuffSlot slot in buffs.Slots)
        {
            slot.BlessIfAboveMa = health.BlessIfAboveMa;
            slot.BlessWhileResting = spells.SelfBlessWhileResting;
            slot.BlessDuringCombat = spells.SelfBlessDuringCombat;
        }
    }

    // A stored settings section, or its defaults when the profile has none or it
    // doesn't parse.
    private static T ReadStored<T>(CharacterProfile profile, string key) where T : new() => SettingsSection.Read<T>(profile, key);

    // What a migration's section write is named in the log when the section it would
    // write over can't be read (and is left as stored).
    private const string Upgrade = "the profile upgrade";

    // Move MaRegenSpell (with ManaRegenRerollThreshold / Cap) + RoomLightSpell out of
    // the stored "Spells" section and into CharacterProfile.PartyBuffs as CastOnSelf
    // slots, appended after the already-folded self-bless slots. Clears the migrated
    // fields.
    private static void FoldManaRegenAndLightIntoUnifiedList(CharacterProfile profile)
    {
        if (profile.Settings?.ContainsKey("Spells") != true) return;

        SpellsSettings spells = ReadStored<SpellsSettings>(profile, "Spells");

        List<BuffSlot> folded = new();
        if (!string.IsNullOrWhiteSpace(spells.MaRegenSpell))
            folded.Add(new BuffSlot
            {
                Spell = spells.MaRegenSpell!.Trim(),
                CastOnSelf = true,
                // Old behaviour: maintained downtime buff (recast on expiry), not
                // pre-rest-only. Reroll config rides along on the slot.
                RerollThreshold = spells.ManaRegenRerollThreshold,
                RerollCount = spells.ManaRegenRerollCap,
            });
        if (!string.IsNullOrWhiteSpace(spells.RoomLightSpell))
            folded.Add(new BuffSlot
            {
                Spell = spells.RoomLightSpell!.Trim(),
                CastOnSelf = true,
                OnlyWhenDark = true,   // keep the reactive "cast when the room is dark" behaviour
            });

        if (folded.Count > 0)
        {
            profile.PartyBuffs ??= new BuffSettings();
            profile.PartyBuffs.Slots.AddRange(folded);
        }

        // Always clear the migrated fields, even when nothing was configured, so the
        // (now removed) Spells-tab pickers can't leave stale values behind.
        spells.MaRegenSpell = null;
        spells.RoomLightSpell = null;
        spells.ManaRegenRerollThreshold = null;
        SettingsSection.Write(profile, "Spells", spells, Upgrade);
    }

    // Move BlessSlots (in slot order) + WhenHpFull / WhenMaFull out of the profile's
    // stored "Spells" section and into CharacterProfile.PartyBuffs as CastOnSelf
    // slots — bless slots keep their per-slot recast lead; the when-full buffs carry
    // the matching OnlyWhenHpFull / OnlyWhenMaFull condition. Prepended so the old
    // "self buffs before party buffs" priority survives. Clears the migrated fields.
    private static void FoldSelfBlessIntoUnifiedList(CharacterProfile profile)
    {
        if (profile.Settings?.ContainsKey("Spells") != true) return;

        SpellsSettings spells = ReadStored<SpellsSettings>(profile, "Spells");

        List<BuffSlot> folded = new();
        foreach (KeyValuePair<int, string> kv in spells.BlessSlots.OrderBy(k => k.Key))
        {
            if (string.IsNullOrWhiteSpace(kv.Value)) continue;
            int margin = spells.BlessSlotRecastMargins.TryGetValue(kv.Key, out int m)
                ? m : SpellsSettings.DefaultBlessRecastMarginSec;
            folded.Add(new BuffSlot { Spell = kv.Value.Trim(), CastOnSelf = true, RecastMarginSec = margin });
        }
        if (!string.IsNullOrWhiteSpace(spells.WhenHpFullSpell))
            folded.Add(new BuffSlot { Spell = spells.WhenHpFullSpell!.Trim(), CastOnSelf = true, OnlyWhenHpFull = true });
        if (!string.IsNullOrWhiteSpace(spells.WhenMaFullSpell))
            folded.Add(new BuffSlot { Spell = spells.WhenMaFullSpell!.Trim(), CastOnSelf = true, OnlyWhenMaFull = true });

        if (folded.Count == 0) return;

        profile.PartyBuffs ??= new BuffSettings();
        profile.PartyBuffs.Slots.InsertRange(0, folded);

        spells.BlessSlots = new();
        spells.BlessSlotRecastMargins = new();
        spells.WhenHpFullSpell = null;
        spells.WhenMaFullSpell = null;
        SettingsSection.Write(profile, "Spells", spells, Upgrade);
    }

    // Null out the Layout inside the profile's stored "Toolbar" settings section
    // so it falls back to ToolbarDefaults, while preserving the user's Visible /
    // Position choices. No-op when the profile has no Toolbar section (already
    // on defaults).
    private static void ResetToolbarLayout(CharacterProfile profile)
    {
        if (profile.Settings?.ContainsKey("Toolbar") != true) return;

        ToolbarSettings dto = ReadStored<ToolbarSettings>(profile, "Toolbar");
        if (dto.Layout is null) return;

        dto.Layout = null;
        SettingsSection.Write(profile, "Toolbar", dto, Upgrade);
    }
}
