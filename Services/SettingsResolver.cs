using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using MudPlay.Models.Profile;
using MudPlay.Models.Settings;

namespace MudPlay.Services;

// Single read / write API for the 4-tier settings + game-data override
// hierarchy. Resolution order at read time: Character → BBS → Global → Defaults
// (first hit wins, per property). Writes target a specific tier; clears remove
// an override at a tier so the next-lower tier shows through.
//
// Storage model:
//   - Settings live inline as a tab-keyed dictionary on each tier's primary
//     JSON (GlobalSettings.Settings / BbsProfile.Settings /
//     CharacterProfile.Settings). The resolver overlays them onto a base DTO
//     produced from new T() for the Defaults tier.
//   - Game-data record overrides live in per-set side-files inside the tier's
//     folder — {table}_overrides.{set}.json, one file per (table × game-data
//     set) pair. Avoids monolithic blobs and lets users compare overrides
//     between realms (e.g. monster_overrides.v1.11p.json vs
//     monster_overrides.paradigm.json) side-by-side.
public sealed class SettingsResolver
{
    private readonly SettingsService _settings;
    private readonly BbsProfileStore _bbsStore;
    private readonly ProfileService _profile;
    private readonly Func<string?>? _activeSetProvider;
    private BbsProfile? _activeBbs;

    // Set post-construction by AppServices (same pattern as GameData.Log /
    // Profile.Log). Every tier write / clear logs an Info line so a bug report's
    // program log shows what the user actually changed — the effective-settings
    // dump is only a point-in-time snapshot, this is the audit trail of edits.
    public LogService? Log { get; set; }

    // Per-path cache of override side-files. Keyed by the absolute path returned
    // from AppPaths.OverrideFile; value is null when the file is absent or empty
    // so we can distinguish "checked, missing" from "not yet checked." Without
    // this cache the Game Data Browser triggered ~N rows × 3 tiers disk reads
    // per table on open — 10s of thousands of stat() calls. Invalidated by
    // WriteGameDataAt / ClearGameDataAt, which mutate the same path.
    private readonly Dictionary<string, Dictionary<string, JsonElement>?> _overrideCache =
        new(StringComparer.Ordinal);

    // Guards _overrideCache. The Game Data Browser now runs each tab's row-build
    // on Task.Run, so two activations in quick succession can hit the resolver
    // concurrently from different threads. Plain Dictionary isn't safe under
    // concurrent read+write, so reads and writes lock on this object.
    private readonly object _overrideCacheLock = new();

    public SettingsResolver(
        SettingsService settings,
        BbsProfileStore bbsStore,
        ProfileService profile,
        Func<string?>? activeSetProvider = null)
    {
        _settings = settings;
        _bbsStore = bbsStore;
        _profile = profile;
        _activeSetProvider = activeSetProvider;

        _profile.ProfileLoaded += OnProfileLoaded;
        _profile.ProfileClosed += OnProfileClosed;
        // A draft pinning a BBS (Settings → BBS Apply) doesn't reload the
        // profile, so refresh the active BBS off the pin signal too.
        _profile.BbsPinApplied += _ => RefreshActiveBbs();

        // Pick up the active BBS now in case a profile was auto-loaded before
        // this resolver was constructed (AppServices wires Settings/Profile/Bbs
        // first, then the resolver).
        if (_profile.Current is not null)
        {
            RefreshActiveBbs();
        }
    }

    // ----- Settings (typed DTOs, tab-keyed) ------------------------------

    // Resolve the merged DTO for tabName across all four tiers. Starts from
    // new T() (Defaults) and overlays Global, BBS, and Character deltas in
    // order. Returns a fresh instance — callers may mutate without affecting
    // cached state.
    public T Resolve<T>(string tabName) where T : class, new()
    {
        JsonObject merged = ToJsonObject(new T());

        Overlay(merged, _settings.Current.Settings, tabName);
        Overlay(merged, _activeBbs?.Settings,        tabName);
        Overlay(merged, _profile.Current?.Settings,  tabName);

        return SettingsSection.Read<T>(merged, tabName);
    }

    // Write value into tier's file as the delta for tabName, then persist the
    // tier file to disk. SettingsTier.Defaults is read-only and throws. A character
    // section that can't be read is left as stored (SettingsSection.Write): the value
    // was resolved without it. False then, with nothing written.
    public bool WriteAt<T>(SettingsTier tier, string tabName, T value) where T : class, new()
    {
        if (value is null) throw new ArgumentNullException(nameof(value));
        JsonElement asJson = SettingsSection.ToElement(value);

        switch (tier)
        {
            case SettingsTier.Defaults:
                throw new InvalidOperationException("Defaults tier is read-only.");

            case SettingsTier.Global:
                _settings.Current.Settings ??= new();
                _settings.Current.Settings[tabName] = asJson;
                _settings.Save();
                break;

            case SettingsTier.Bbs:
                BbsProfile bbs = RequireActiveBbs();
                bbs.Settings ??= new();
                bbs.Settings[tabName] = asJson;
                _bbsStore.Save(bbs);
                break;

            case SettingsTier.Character:
                CharacterProfile chr = RequireLoadedProfile();
                if (!SettingsSection.Write(chr, tabName, value, $"a {tabName} edit")) return false;
                _profile.Save();
                break;
        }

        Log?.Info("Settings", $"write: '{tabName}' → {tier} tier");
        return true;
    }

    // ----- Game-data record overrides (per-set side-files) ---------------

    // Fired after a successful WriteGameDataAt or a ClearGameDataAt that
    // actually removed an override. Payload identifies the (table, recordId,
    // tier) that was mutated.
    //
    // Automation engines that cache typed model collections from a game-data
    // table — RoomGraphManager, MessageStore-style catalogues, per-monster
    // respawn maps, etc. — subscribe here and either reload the affected record
    // (via ResolveGameData) or invalidate their whole table cache when an edit
    // lands. Engines that re-resolve on every use don't need to subscribe — the
    // resolver's own per-file cache is already coherent with disk by the time
    // this fires.
    public event Action<GameDataChange>? GameDataChanged;

    // Resolve a single game-data record (e.g. a Spell or Item) across all four
    // tiers. The Defaults tier for game data is the imported MDB → JSON set
    // under game data/{set}/; resolver consumers supply that base via
    // defaultsRecord. Higher-tier overrides come from per-set side-files
    // ({table}_overrides.{set}.json).
    public T ResolveGameData<T>(string table, string recordId, T defaultsRecord) where T : class, new()
    {
        JsonObject merged = ToJsonObject(defaultsRecord);

        string? set = _activeSetProvider?.Invoke();
        if (set is null)
        {
            // No active set → no per-set override files to read.
            return merged.Deserialize<T>(JsonStore.Options)
                ?? throw new InvalidOperationException(
                    $"ResolveGameData<{typeof(T).Name}>('{table}', '{recordId}') produced null.");
        }

        Overlay(merged, ReadOverride(SettingsTier.Global,    null,                          table, set, recordId));
        Overlay(merged, ReadOverride(SettingsTier.Bbs,       ActiveRealmFolder(),           table, set, recordId));
        Overlay(merged, ReadOverride(SettingsTier.Character, _profile.CurrentProfileName,   table, set, recordId));

        return merged.Deserialize<T>(JsonStore.Options)
            ?? throw new InvalidOperationException(
                $"ResolveGameData<{typeof(T).Name}>('{table}', '{recordId}') produced null.");
    }

    // What the record resolves to from the tiers below `tier` alone: the defaults
    // record with every lower tier's override laid over it. What an override at
    // `tier` shadows, and what shows through once it is cleared.
    public JsonObject ResolveGameDataBelow<T>(string table, string recordId, T defaultsRecord, SettingsTier tier)
        where T : class
    {
        JsonObject merged = ToJsonObject(defaultsRecord);
        if (_activeSetProvider?.Invoke() is not { } set) return merged;
        if (tier > SettingsTier.Global)
            Overlay(merged, ReadOverrideForWrite(SettingsTier.Global, null, table, set, recordId));
        if (tier > SettingsTier.Bbs)
            Overlay(merged, ReadOverrideForWrite(SettingsTier.Bbs, ActiveRealmFolder(), table, set, recordId));
        return merged;
    }

    // The override `tier` itself holds for the record, field by field, or null
    // when it holds none.
    public JsonObject? ReadGameDataAt(SettingsTier tier, string table, string recordId)
    {
        if (_activeSetProvider?.Invoke() is not { } set) return null;
        string? scope = tier switch
        {
            SettingsTier.Global    => null,
            SettingsTier.Bbs       => ActiveRealmFolder(),
            SettingsTier.Character => _profile.CurrentProfileName,
            _                      => throw new InvalidOperationException("Defaults tier holds no override."),
        };
        return ReadOverrideForWrite(tier, scope, table, set, recordId) is { ValueKind: JsonValueKind.Object } delta
            ? JsonNode.Parse(delta.GetRawText())!.AsObject()
            : null;
    }

    // ReadOverride for a write built from it: the file as it stands, not a copy
    // cached before another client changed it.
    private JsonElement? ReadOverrideForWrite(
        SettingsTier tier, string? scope, string table, string set, string recordId)
    {
        if (tier != SettingsTier.Global && string.IsNullOrEmpty(scope)) return null;
        DropIfChangedOutside(OverridePath(tier, scope, table, set));
        return ReadOverride(tier, scope, table, set, recordId);
    }

    // Write value as the override for record recordId in table at the specified
    // tier. Lands in the per-set side-file for the currently active game-data
    // set.
    public void WriteGameDataAt<T>(SettingsTier tier, string table, string recordId, T value) where T : class
    {
        if (value is null) throw new ArgumentNullException(nameof(value));
        string set = RequireActiveSet();
        string scope = ResolveScopeName(tier);
        JsonElement asJson = JsonSerializer.SerializeToElement(value, JsonStore.Options);

        Dictionary<string, JsonElement> records = LoadOverrideFile(tier, scope, table, set);
        records[recordId] = asJson;
        SaveOverrideFile(tier, scope, table, set, records);
        Log?.Info("Settings", $"game-data write: {table} #{recordId} → {tier} tier");
        GameDataChanged?.Invoke(new GameDataChange(table, recordId, tier));
    }

    // Remove the game-data override for recordId in table at the specified tier.
    // No-op when the side-file or record is absent.
    public void ClearGameDataAt(SettingsTier tier, string table, string recordId)
    {
        string? set = _activeSetProvider?.Invoke();
        if (set is null) return;
        string scope = ResolveScopeName(tier);

        Dictionary<string, JsonElement> records = LoadOverrideFile(tier, scope, table, set);
        if (records.Remove(recordId))
        {
            SaveOverrideFile(tier, scope, table, set, records);
            Log?.Info("Settings", $"game-data clear: {table} #{recordId} at {tier} tier");
            GameDataChanged?.Invoke(new GameDataChange(table, recordId, tier));
        }
    }

    // Reset a game-data record to its installed defaults: remove the override at
    // every writable tier (Character, BBS, Global) so the next Resolve falls all
    // the way through to the seeded Defaults value. The Game Data edit dialogs call
    // this when the user picks the "Installed defaults" tier (behind a confirm) —
    // it's the only way to clear a shadowing higher-tier override. Fires
    // GameDataChanged per tier actually cleared (via ClearGameDataAt).
    public void ResetGameDataRecord(string table, string recordId)
    {
        if (CanWriteAt(SettingsTier.Character)) ClearGameDataAt(SettingsTier.Character, table, recordId);
        if (CanWriteAt(SettingsTier.Bbs))       ClearGameDataAt(SettingsTier.Bbs,       table, recordId);
        ClearGameDataAt(SettingsTier.Global, table, recordId);
        Log?.Info("Settings", $"game-data reset to defaults: {table} #{recordId} (all tiers cleared)");
    }

    // Which tier owns the highest-priority override for the given record, or
    // SettingsTier.Defaults when no tier has an override — what a record's values
    // are labelled and edited at.
    public SettingsTier GetGameDataSourceTier(string table, string recordId)
    {
        string? set = _activeSetProvider?.Invoke();
        if (set is null) return SettingsTier.Defaults;

        if (ReadOverride(SettingsTier.Character, _profile.CurrentProfileName, table, set, recordId) is not null)
            return SettingsTier.Character;
        if (ReadOverride(SettingsTier.Bbs, ActiveRealmFolder(), table, set, recordId) is not null)
            return SettingsTier.Bbs;
        if (ReadOverride(SettingsTier.Global, null, table, set, recordId) is not null)
            return SettingsTier.Global;
        return SettingsTier.Defaults;
    }

    // Every record-id that has an override for `table` at any writable tier
    // (Global / BBS / Character) in the active set, unioned across tiers. Empty
    // when no set is active. Lets a caller enumerate the game-data records the
    // user has actually customized (e.g. per-monster attack overrides for the bug
    // report) without scanning the whole base table — the override side-files hold
    // deltas only, so their keys ARE the customized ids.
    public IReadOnlyCollection<string> GameDataOverrideIds(string table)
    {
        string? set = _activeSetProvider?.Invoke();
        if (set is null) return Array.Empty<string>();

        HashSet<string> ids = new(StringComparer.OrdinalIgnoreCase);
        CollectOverrideIds(ids, SettingsTier.Global,    string.Empty,                table, set);
        CollectOverrideIds(ids, SettingsTier.Bbs,       ActiveRealmFolder(),         table, set);
        CollectOverrideIds(ids, SettingsTier.Character, _profile.CurrentProfileName, table, set);
        return ids;
    }

    private void CollectOverrideIds(
        HashSet<string> ids, SettingsTier tier, string? scope, string table, string set)
    {
        // Mirror ReadOverride's guard: a tier with no usable scope (BBS unpinned,
        // no named profile) has no override file to read.
        if (tier != SettingsTier.Global && string.IsNullOrEmpty(scope)) return;
        foreach (string id in LoadOverrideFile(tier, scope ?? string.Empty, table, set).Keys)
            ids.Add(id);
    }

    // ----- Active-BBS tracking -------------------------------------------

    private void OnProfileLoaded(CharacterProfile profile) => RefreshActiveBbs();

    // Recompute the active BBS from ProfileService.CurrentBbsName (the folder
    // the loaded profile lives under, or a draft's pinned BBS). Wired to both
    // ProfileService.ProfileLoaded and BbsPinApplied so a freshly-pinned draft
    // resolves BBS-tier overrides immediately, not only after a reload.
    private void RefreshActiveBbs()
    {
        string? bbs = _profile.CurrentBbsName;
        _activeBbs = string.IsNullOrWhiteSpace(bbs) ? null : _bbsStore.Get(bbs);
    }

    private void OnProfileClosed() => _activeBbs = null;

    // The loaded character's realm folder on the active BBS — the scope of the
    // BBS tier's game-data overrides ("only for this realm"). null with no BBS, and
    // for a realm whose name can't be a folder (AppPaths.UsableRealmFolder): that
    // realm has no tier of its own, so nothing is read from or written to it.
    private string? ActiveRealmFolder() =>
        _activeBbs is { } bbs && bbs.RealmFor(_profile.Current?.Realm) is { } realm
            ? _realmFolders.GetOrAdd((bbs.Name, realm.Name), k => AppPaths.UsableRealmFolder(k.Bbs, k.Realm))
            : null;

    // The override files' paths, by what names them. A monster's game-data record is
    // resolved for every combat line, three tiers at a time, and rebuilding the
    // paths each time was a steady stream of throwaway strings.
    private readonly System.Collections.Concurrent.ConcurrentDictionary<(string Bbs, string Realm), string?> _realmFolders = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<
        (SettingsTier Tier, string? Scope, string Table, string Set, string? Bbs), string> _overridePaths = new();

    private string OverridePath(SettingsTier tier, string? scope, string table, string set) =>
        _overridePaths.GetOrAdd((tier, scope, table, set, CharacterBbs(tier)),
            k => AppPaths.OverrideFile(k.Tier, k.Scope, k.Table, k.Set, k.Bbs));

    private BbsProfile RequireActiveBbs() => _activeBbs
        ?? throw new InvalidOperationException(
            "Cannot write to BBS tier: no active BBS profile (load a character first).");

    private CharacterProfile RequireLoadedProfile() => _profile.Current
        ?? throw new InvalidOperationException(
            "Cannot write to Character tier: no profile loaded.");

    private string RequireActiveSet() => _activeSetProvider?.Invoke()
        ?? throw new InvalidOperationException(
            "Cannot write game-data override: no active game-data set.");

    // Whether an override can currently be written at tier without throwing.
    // SettingsTier.Defaults is always read-only (the MDB / seed is the source);
    // Global is always writable; Bbs needs a realm folder (an active BBS whose
    // realm name can be a folder); Character needs a named loaded profile. Lets
    // game-data edit dialogs offer only valid tiers instead of letting
    // WriteGameDataAt throw from the Save handler.
    public bool CanWriteAt(SettingsTier tier) => tier switch
    {
        SettingsTier.Global    => true,
        SettingsTier.Bbs       => ActiveRealmFolder() is not null,
        SettingsTier.Character => _profile.CurrentProfileName is not null,
        _                      => false,
    };

    // The tiers an override can currently be written at, most-specific first
    // (Character → BBS → Global). Excludes read-only Defaults and any tier whose
    // scope isn't active. Always contains at least Global.
    public IReadOnlyList<SettingsTier> WritableTiers()
    {
        List<SettingsTier> tiers = new(3);
        if (CanWriteAt(SettingsTier.Character)) tiers.Add(SettingsTier.Character);
        if (CanWriteAt(SettingsTier.Bbs))       tiers.Add(SettingsTier.Bbs);
        tiers.Add(SettingsTier.Global);
        return tiers;
    }

    private string ResolveScopeName(SettingsTier tier) => tier switch
    {
        SettingsTier.Defaults  => throw new InvalidOperationException("Defaults tier is read-only."),
        SettingsTier.Global    => string.Empty,
        SettingsTier.Bbs       => ActiveRealmFolder() ?? throw new InvalidOperationException(
                                       "Cannot write to the realm tier: no active BBS, or its realm name can't be a folder."),
        SettingsTier.Character => _profile.CurrentProfileName ?? throw new InvalidOperationException(
                                       "Cannot write to Character tier: no named profile loaded."),
        _ => throw new ArgumentOutOfRangeException(nameof(tier)),
    };

    // ----- Override file I/O ---------------------------------------------

    private JsonElement? ReadOverride(
        SettingsTier tier,
        string? scope,
        string table,
        string set,
        string recordId)
    {
        // Skip tiers that don't have a usable scope (e.g. BBS tier
        // when no BBS is pinned, Char tier when no named profile).
        if (tier != SettingsTier.Global && string.IsNullOrEmpty(scope)) return null;

        Dictionary<string, JsonElement>? records = GetCachedOverrideFile(OverridePath(tier, scope, table, set));
        if (records is null) return null;
        return records.TryGetValue(recordId, out JsonElement v) ? v : null;
    }

    // BBS the loaded profile lives under — required by AppPaths.OverrideFile for
    // the Character tier (profiles nest at BBS/{bbs}/profiles/{char}/), null for
    // any other tier.
    private string? CharacterBbs(SettingsTier tier)
        => tier == SettingsTier.Character ? _profile.CurrentBbsName : null;

    private Dictionary<string, JsonElement> LoadOverrideFile(
        SettingsTier tier, string scope, string table, string set) =>
        LoadOverrideFile(AppPaths.OverrideFile(tier, scope, table, set, CharacterBbs(tier)));

    private Dictionary<string, JsonElement> LoadOverrideFile(string path)
    {
        // Read for a write: make sure it is the file as it stands.
        DropIfChangedOutside(path);
        // A copy to change: a dictionary in the cache is never changed once there
        // (other threads read it without the lock); SaveOverrideFile puts the
        // changed copy in its place, under the lock, once the file is written.
        return GetCachedOverrideFile(path) is { } cached ? new(cached) : new();
    }

    // The overrides a tier holds for table, for a board or character that needn't be
    // the loaded one: scope is the realm folder for Bbs and the character's name for
    // Character, characterBbs its board. The MegaMUD import reads and writes every
    // board and character it brings in through these.
    public IReadOnlyDictionary<string, JsonElement> ReadGameDataFor(
        SettingsTier tier, string? scope, string? characterBbs, string table, string set) =>
        LoadOverrideFile(AppPaths.OverrideFile(tier, scope, table, set, characterBbs));

    public void WriteGameDataFor(
        SettingsTier tier, string? scope, string? characterBbs, string table, string set,
        IReadOnlyDictionary<string, JsonElement> records)
    {
        string path = AppPaths.OverrideFile(tier, scope, table, set, characterBbs);
        Dictionary<string, JsonElement> all = LoadOverrideFile(path);
        foreach ((string id, JsonElement record) in records) all[id] = record;
        SaveOverrideFile(path, all);
        Log?.Info("Settings", $"game-data write: {records.Count} {table} record(s) → {tier} tier ({scope ?? "global"})");
        foreach (string id in records.Keys) GameDataChanged?.Invoke(new GameDataChange(table, id, tier));
    }

    private void SaveOverrideFile(
        SettingsTier tier, string scope, string table, string set,
        Dictionary<string, JsonElement> records) =>
        SaveOverrideFile(AppPaths.OverrideFile(tier, scope, table, set, CharacterBbs(tier)), records);

    private void SaveOverrideFile(string path, Dictionary<string, JsonElement> records)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        JsonStore.Save(path, records);
        // Stash the freshly-written contents so subsequent reads don't
        // hit disk and so the in-memory cache stays in sync with the
        // file we just produced.
        lock (_overrideCacheLock)
        {
            _overrideCache[path] = records.Count == 0 ? null : records;
            _overrideSeen[path] = WriteTime(path);
        }
    }

    // Forget every override file read so far. For when the files changed under us:
    // Manage Game Data Sets copying or moving a set's overrides.
    public void DropOverrideCache()
    {
        lock (_overrideCacheLock)
        {
            _overrideCache.Clear();
            _overrideSeen.Clear();
        }
    }

    // The write time of each cached override file when it was read or written here.
    // An edit made "for all characters" or "only for this realm" lands in a file
    // every client on it shares, so a file another client has written since is
    // dropped from the cache: this client then reads their edit, and its own next
    // edit goes on top of theirs instead of over them. Guarded by _overrideCacheLock.
    private readonly Dictionary<string, DateTime> _overrideSeen = new(StringComparer.Ordinal);

    // Drop cached override files another client has written. Called on the
    // heartbeat. True when any was dropped.
    public bool TakeInOutsideOverrideChanges()
    {
        lock (_overrideCacheLock)
        {
            List<string>? stale = null;
            foreach ((string path, DateTime seen) in _overrideSeen)
                if (WriteTime(path) != seen) (stale ??= new List<string>()).Add(path);
            if (stale is null) return false;
            foreach (string path in stale)
            {
                _overrideCache.Remove(path);
                _overrideSeen.Remove(path);
            }
            Log?.Debug("Settings", $"game-data overrides re-read: {stale.Count} file(s) changed in another client");
            return true;
        }
    }

    private void DropIfChangedOutside(string path)
    {
        lock (_overrideCacheLock)
        {
            if (!_overrideSeen.TryGetValue(path, out DateTime seen) || WriteTime(path) == seen) return;
            _overrideCache.Remove(path);
            _overrideSeen.Remove(path);
        }
    }

    private static DateTime WriteTime(string path) =>
        File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;

    private Dictionary<string, JsonElement>? GetCachedOverrideFile(string path)
    {
        lock (_overrideCacheLock)
        {
            if (_overrideCache.TryGetValue(path, out Dictionary<string, JsonElement>? cached))
                return cached;
        }
        // Load outside the lock so a slow disk read doesn't block other
        // threads checking unrelated paths. A race where two threads load
        // the same file is benign — same bytes either way.
        DateTime written = WriteTime(path);
        Dictionary<string, JsonElement>? loaded = JsonStore.Load<Dictionary<string, JsonElement>>(path);
        lock (_overrideCacheLock)
        {
            _overrideCache[path] = loaded;
            _overrideSeen[path] = written;
        }
        return loaded;
    }

    // ----- Merge plumbing ------------------------------------------------

    private static JsonObject ToJsonObject<T>(T value) where T : class
        => JsonSerializer.SerializeToNode(value, JsonStore.Options)!.AsObject();

    private static void Overlay(JsonObject merged, Dictionary<string, JsonElement>? deltas, string tabName)
    {
        if (deltas is null || !deltas.TryGetValue(tabName, out JsonElement delta)) return;
        Overlay(merged, delta);
    }

    private static void Overlay(JsonObject merged, JsonElement? delta)
    {
        if (delta is null) return;
        // Defensive: only object-shaped deltas can be merged property-by-property.
        // Arrays / primitives at the top level make no sense for a tab DTO.
        if (delta.Value.ValueKind != JsonValueKind.Object) return;

        foreach (JsonProperty prop in delta.Value.EnumerateObject())
        {
            merged[prop.Name] = JsonNode.Parse(prop.Value.GetRawText());
        }
    }
}

// Payload for SettingsResolver.GameDataChanged. Identifies the table + record +
// tier whose override was just written or cleared so subscribers can decide
// between a targeted reload (one record) or a full table cache invalidation.
// Table is the game-data table name (e.g. "Monsters", "Items"), RecordId the
// primary-key string of the affected record, Tier the tier the override was
// written at / cleared from.
public readonly record struct GameDataChange(string Table, string RecordId, SettingsTier Tier);
