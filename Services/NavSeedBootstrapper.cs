using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MudPlay.Services;

// Seeds a game-data set with the base navigation loops + GOTO favourites shipped
// (embedded) under Defaults/nav-seed/{realm}/. Runs on MDB import AND on every
// set-activate, so starter content added in a LATER app version reaches an
// already-imported set on the next launch.
//
// Rules:
//  - Additive: never overwrites an existing loop file or drops an existing favourite,
//    save where a correction below says so.
//  - Once-per-item (respects deletions): a per-set ledger records every item already
//    OFFERED (loop relative-path + favourite key + folder name). An item in the ledger
//    is never re-added — so a loop/GOTO the user deleted stays deleted — while a NEW
//    bundled item, absent from the ledger, is added.
//  - Migration: a set seeded under the old binary .nav-seeded marker (pre-ledger)
//    seeds its ledger with EVERYTHING currently bundled and adds nothing, so no
//    already-shipped item — including ones the user deleted — is resurrected. Only
//    genuinely-new future items land after that; corrections still apply.
//  - Revised loops replace the copy: a bundled loop we corrected carries a revision
//    number in the bundle's LoopRevisions.json. A set whose ledger holds an older
//    revision gets the new file over its copy (the old one kept beside it as .bak),
//    once per revision. A loop the user deleted or moved is left alone.
//  - Corrected favourites are moved, not added: a starter GOTO that shipped at the
//    wrong room is listed in the bundle's FavoriteCorrections.json. Once per set,
//    the set's copy is moved to the right room (or dropped, when the set already
//    has one there) and its ledger key with it, so the fixed bundle entry isn't
//    offered as new beside the stale one and a deleted one stays deleted. Runs
//    before the additive pass for that reason.
//  - Realm-matched (stock vs paradigm via Info.json Legit); best-effort (a failure
//    logs and leaves the set as-is rather than blocking).
//
// Favourites are each character's own now (FavoritesStore), so the set's
// Favorites.json this keeps up is no longer anyone's live list: it is what a
// character from before that change copies the first time it loads. A character
// made since reads the bundle's favourites directly.
public static class NavSeedBootstrapper
{
    public static void SeedIfNeeded(string setName, LogService? log = null)
    {
        if (string.IsNullOrWhiteSpace(setName)) return;
        string realm = GameDataRealm.Resolve(setName);
        Apply(realm,
              AppPaths.BundledNavSeedDir(realm),
              AppPaths.GameDataSetLoopsFolder(setName),
              AppPaths.GameDataSetFavoritesFile(setName),
              AppPaths.NavSeedLedgerFile(setName),
              AppPaths.NavSeedMarkerFile(setName),
              setName, log);
    }

    // The path-resolved core. bundle = the realm's unzipped nav-seed dir.
    public static void Apply(string realm, string bundle, string loopsDest, string favDest,
                             string ledgerPath, string legacyMarker, string setName, LogService? log = null)
    {
        if (!Directory.Exists(bundle))
        {
            // Dev build or no bundle for this realm: skip WITHOUT recording, so a
            // later build that ships the bundle can still seed this set.
            log?.Log(LogSeverity.Info, "NavSeed",
                $"No seed bundle for realm '{realm}' at '{bundle}'; set '{setName}' left unseeded.");
            return;
        }

        NavSeedLedger? ledger = LoadLedger(ledgerPath);

        // Pre-ledger set (old binary marker): treat everything currently bundled as
        // already-offered so nothing shipped before this feature — including the
        // user's deletions — is re-added. Only future-new items land afterwards. The
        // pass below then adds nothing, but still makes the corrections.
        if (ledger is null && File.Exists(legacyMarker))
        {
            ledger = BuildLedgerFromBundle(bundle);
            SaveLedger(ledgerPath, ledger);
            try { File.Delete(legacyMarker); } catch { /* best-effort */ }
            log?.Log(LogSeverity.Info, "NavSeed",
                $"Migrated set '{setName}' ({realm}) to nav-seed ledger — " +
                $"{ledger.Loops.Count} loop(s) + {ledger.Favorites.Count} favourite(s) " +
                "marked already-applied (no re-adds).");
        }

        ledger ??= new NavSeedLedger();

        try
        {
            // Idempotent — runs on every activate, so only touch disk when the ledger
            // actually grew (a new bundled item was offered this pass) or moved.
            int before = ledger.Loops.Count + ledger.Favorites.Count + ledger.Folders.Count;
            bool corrected = ApplyFavouriteCorrections(bundle, favDest, ledger, setName, log);
            int loops = ApplyLoops(Path.Combine(bundle, "Loops"), loopsDest, ledger);
            int favs = ApplyFavourites(Path.Combine(bundle, "Favorites.json"), favDest, ledger);
            (int replaced, bool revisionsMoved) = ApplyLoopRevisions(bundle, loopsDest, ledger);
            bool grew = ledger.Loops.Count + ledger.Favorites.Count + ledger.Folders.Count != before;
            if (grew || revisionsMoved || corrected) SaveLedger(ledgerPath, ledger);
            if (loops > 0 || favs > 0)
                log?.Log(LogSeverity.Info, "NavSeed",
                    $"Seeded set '{setName}' ({realm}): +{loops} loop(s), +{favs} favourite(s).");
            if (replaced > 0)
                log?.Log(LogSeverity.Info, "NavSeed",
                    $"Set '{setName}' ({realm}): {replaced} packaged loop(s) replaced with their corrected version (previous copies kept as .bak).");
        }
        catch (Exception ex)
        {
            log?.Log(LogSeverity.Warn, "NavSeed",
                $"Failed to seed set '{setName}' from realm '{realm}': {ex.Message}");
        }
    }

    // "Restore defaults", asked for by hand: how many bundled loops the set has no
    // file for, and putting them back. The ledger's "a deleted loop stays deleted"
    // is for the pass that runs by itself on every activate; here the user is the
    // one asking. A loop that is there is left as it is, edited or not, and so is
    // one moved to another folder (told by its file name, at a path the bundle
    // doesn't use): putting the bundle's copy beside it would list the loop twice.
    public static int MissingLoopCount(string setName) =>
        string.IsNullOrWhiteSpace(setName) ? 0
            : MissingLoops(BundledLoops(setName), AppPaths.GameDataSetLoopsFolder(setName)).Count;

    public static int RestoreLoops(string setName, LogService? log = null)
    {
        if (string.IsNullOrWhiteSpace(setName)) return 0;
        int restored = RestoreLoops(BundledLoops(setName), AppPaths.GameDataSetLoopsFolder(setName));
        log?.Log(LogSeverity.Info, "NavSeed",
            $"Restore defaults on set '{setName}' ({GameDataRealm.Resolve(setName)}): {restored} packaged loop(s) put back.");
        return restored;
    }

    private static string BundledLoops(string setName) =>
        Path.Combine(AppPaths.BundledNavSeedDir(GameDataRealm.Resolve(setName)), "Loops");

    // The path-resolved core of the loop restore.
    public static int RestoreLoops(string srcLoops, string dstLoops)
    {
        List<string> missing = MissingLoops(srcLoops, dstLoops);
        foreach (string rel in missing)
        {
            string target = Path.Combine(dstLoops, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(Path.Combine(srcLoops, rel), target);
        }
        return missing.Count;
    }

    // Relative paths, in the bundle's own separators.
    public static List<string> MissingLoops(string srcLoops, string dstLoops)
    {
        List<string> missing = new();
        if (!Directory.Exists(srcLoops)) return missing;
        List<string> bundled = Directory.EnumerateFiles(srcLoops, "*.loop", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(srcLoops, file))
            .ToList();

        HashSet<string> movedNames = new(StringComparer.OrdinalIgnoreCase);
        if (Directory.Exists(dstLoops))
        {
            HashSet<string> bundledPaths = new(bundled, StringComparer.OrdinalIgnoreCase);
            foreach (string file in Directory.EnumerateFiles(dstLoops, "*.loop", SearchOption.AllDirectories))
                if (!bundledPaths.Contains(Path.GetRelativePath(dstLoops, file)))
                    movedNames.Add(Path.GetFileName(file));
        }

        foreach (string rel in bundled)
            if (!File.Exists(Path.Combine(dstLoops, rel)) && !movedNames.Contains(Path.GetFileName(rel)))
                missing.Add(rel);
        return missing;
    }

    // Copy each bundled *.loop whose relative path isn't already in the ledger into
    // dst (preserving the sub-folder tree, NEVER overwriting an existing file), and
    // record it as offered. A loop already in the ledger is skipped — deletions stay
    // deleted. Returns the count of files actually copied.
    private static int ApplyLoops(string srcLoops, string dstLoops, NavSeedLedger ledger)
    {
        if (!Directory.Exists(srcLoops)) return 0;
        var offered = new HashSet<string>(ledger.Loops, StringComparer.Ordinal);
        int copied = 0;
        foreach (string file in Directory.EnumerateFiles(srcLoops, "*.loop", SearchOption.AllDirectories))
        {
            string rel = LoopIdentity(srcLoops, file);
            if (!offered.Add(rel)) continue;    // already offered — a deleted loop stays gone
            ledger.Loops.Add(rel);
            string target = Path.Combine(dstLoops, Path.GetRelativePath(srcLoops, file));
            if (File.Exists(target)) continue;  // preserve a loop the user already has
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
            copied++;
        }
        return copied;
    }

    // Bring the set's copy of each revised bundled loop up to the bundle's revision.
    // Returns how many files were replaced, and whether the ledger changed.
    private static (int Replaced, bool LedgerChanged) ApplyLoopRevisions(
        string bundle, string dstLoops, NavSeedLedger ledger)
    {
        string manifest = Path.Combine(bundle, "LoopRevisions.json");
        if (!File.Exists(manifest)) return (0, false);
        Dictionary<string, int> revisions =
            JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(manifest)) ?? new();

        int replaced = 0;
        bool changed = false;
        foreach ((string rel, int revision) in revisions)
        {
            if (ledger.LoopRevisions.GetValueOrDefault(rel) >= revision) continue;
            ledger.LoopRevisions[rel] = revision;
            changed = true;

            string relNative = rel.Replace('/', Path.DirectorySeparatorChar);
            string source = Path.Combine(bundle, "Loops", relNative);
            string target = Path.Combine(dstLoops, relNative);
            if (!File.Exists(source) || !File.Exists(target)) continue;
            byte[] corrected = File.ReadAllBytes(source);
            if (corrected.AsSpan().SequenceEqual(File.ReadAllBytes(target))) continue;   // just seeded
            File.Copy(target, target + ".bak", overwrite: true);
            File.WriteAllBytes(target, corrected);
            replaced++;
        }
        return (replaced, changed);
    }

    // Apply each bundled favourite correction this set's ledger hasn't recorded:
    // the set's copy of the shipped favourite moves to the corrected room (dropped
    // when the set already has a favourite there), and the ledger's key for it
    // follows, whatever folder it was offered under. Returns whether the ledger
    // changed.
    private static bool ApplyFavouriteCorrections(string bundle, string favDest, NavSeedLedger ledger,
                                                  string setName, LogService? log)
    {
        IReadOnlyList<FavoriteCorrection> corrections = FavoriteCorrection.Load(bundle);
        HashSet<string> done = new(ledger.FavoriteCorrections, StringComparer.Ordinal);
        List<FavoriteCorrection> pending = corrections.Where(c => !done.Contains(c.Id)).ToList();
        if (pending.Count == 0) return false;

        JsonObject? cur = File.Exists(favDest) ? JsonNode.Parse(File.ReadAllText(favDest))?.AsObject() : null;
        JsonArray? favs = cur?["Favorites"] as JsonArray;
        bool fileChanged = false;
        foreach (FavoriteCorrection c in pending)
        {
            ledger.FavoriteCorrections.Add(c.Id);
            string fromKey = $"{c.FromMap}/{c.FromRoom}|{c.Label}|";
            for (int i = 0; i < ledger.Favorites.Count; i++)
                if (ledger.Favorites[i].StartsWith(fromKey, StringComparison.Ordinal))
                    ledger.Favorites[i] = $"{c.ToMap}/{c.ToRoom}|{c.NewLabel}|" + ledger.Favorites[i][fromKey.Length..];
            ledger.Favorites = ledger.Favorites.Distinct(StringComparer.Ordinal).ToList();

            if (favs is null) continue;
            FavoriteCorrection.Outcome outcome = c.ApplyTo(favs,
                f => new FavoriteCorrection.Entry(NodeInt(f?["Map"]), NodeInt(f?["Room"]), f?["Label"]?.ToString(),
                                                  bool.TryParse(f?["Starred"]?.ToString(), out bool starred) && starred),
                (f, map, room, label) => { f!["Map"] = map; f["Room"] = room; f["Label"] = label; },
                f => f!["Starred"] = true, pending);
            if (outcome == FavoriteCorrection.Outcome.None) continue;
            fileChanged = true;
            log?.Log(LogSeverity.Info, "NavSeed", outcome == FavoriteCorrection.Outcome.Dropped
                ? $"Set '{setName}': dropped starter GOTO {c.Describe} from the set's favourites, which have the corrected room."
                : $"Set '{setName}': corrected starter GOTO {c.Describe} in the set's favourites.");
        }
        if (fileChanged) JsonStore.Save(favDest, cur!);
        return true;
    }

    // A favourite's map or room as written, a number or (in older files) a string.
    private static int NodeInt(JsonNode? n) =>
        int.TryParse(n?.ToString(), out int v) ? v : -1;

    // Union the bundle's Favorites/FavoriteFolders into the set's — but only entries
    // whose identity isn't already in the ledger (so a deleted favourite/folder is
    // never re-added). Records every offered identity. Returns favourites added.
    private static int ApplyFavourites(string src, string dst, NavSeedLedger ledger)
    {
        if (!File.Exists(src)) return 0;
        JsonObject seed = JsonNode.Parse(File.ReadAllText(src))?.AsObject() ?? new JsonObject();

        JsonObject cur;
        if (File.Exists(dst))
            cur = JsonNode.Parse(File.ReadAllText(dst))?.AsObject() ?? new JsonObject();
        else
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            cur = new JsonObject();
        }

        JsonArray curFavs = cur["Favorites"] as JsonArray ?? new JsonArray();
        var present = new HashSet<string>(curFavs.Select(FavKey), StringComparer.Ordinal);
        var offered = new HashSet<string>(ledger.Favorites, StringComparer.Ordinal);
        int added = 0;
        foreach (JsonNode? f in (seed["Favorites"] as JsonArray) ?? new JsonArray())
        {
            if (f is null) continue;
            string key = FavKey(f);
            if (!offered.Add(key)) continue;        // already offered — deletion stays
            ledger.Favorites.Add(key);
            if (!present.Add(key)) continue;        // user already has an equivalent
            curFavs.Add(f.DeepClone());
            added++;
        }
        cur["Favorites"] = curFavs;

        JsonArray curFolders = cur["FavoriteFolders"] as JsonArray ?? new JsonArray();
        var haveFolders = new HashSet<string>(curFolders.Select(x => x?.ToString() ?? ""), StringComparer.Ordinal);
        var offeredFolders = new HashSet<string>(ledger.Folders, StringComparer.Ordinal);
        bool foldersChanged = false;
        foreach (JsonNode? fld in (seed["FavoriteFolders"] as JsonArray) ?? new JsonArray())
        {
            string name = fld?.ToString() ?? "";
            if (name.Length == 0) continue;
            if (!offeredFolders.Add(name)) continue;
            ledger.Folders.Add(name);
            if (haveFolders.Add(name)) { curFolders.Add(name); foldersChanged = true; }
        }
        cur["FavoriteFolders"] = curFolders;

        // Only rewrite the set's file when we actually added something — this runs on
        // every activate, and an unchanged rewrite would churn the file needlessly.
        // Written atomically: this runs off the UI thread while a character's first
        // load may be reading the file, and a half-written one reads as no list.
        if (added > 0 || foldersChanged) JsonStore.Save(dst, cur);
        return added;
    }

    // Record every currently-bundled item as offered without copying anything — the
    // migration path for a set seeded under the old binary marker.
    private static NavSeedLedger BuildLedgerFromBundle(string bundle)
    {
        var ledger = new NavSeedLedger();
        string loops = Path.Combine(bundle, "Loops");
        if (Directory.Exists(loops))
            foreach (string file in Directory.EnumerateFiles(loops, "*.loop", SearchOption.AllDirectories))
                ledger.Loops.Add(LoopIdentity(loops, file));

        string favFile = Path.Combine(bundle, "Favorites.json");
        if (File.Exists(favFile))
        {
            JsonObject o = JsonNode.Parse(File.ReadAllText(favFile))?.AsObject() ?? new JsonObject();
            foreach (JsonNode? f in (o["Favorites"] as JsonArray) ?? new JsonArray())
                if (f is not null) ledger.Favorites.Add(FavKey(f));
            foreach (JsonNode? fld in (o["FavoriteFolders"] as JsonArray) ?? new JsonArray())
            {
                string name = fld?.ToString() ?? "";
                if (name.Length > 0) ledger.Folders.Add(name);
            }
        }
        return ledger;
    }

    // Loop identity = its path relative to the Loops/ root, separators normalised to
    // '/' so the ledger is identical across Linux/Windows/macOS and matches the zip.
    private static string LoopIdentity(string loopsRoot, string file) =>
        Path.GetRelativePath(loopsRoot, file).Replace('\\', '/');

    private static string FavKey(JsonNode? f) =>
        $"{f?["Map"]}/{f?["Room"]}|{f?["Label"]}|{f?["Folder"]}";

    private static NavSeedLedger? LoadLedger(string path)
    {
        if (!File.Exists(path)) return null;
        try { return JsonSerializer.Deserialize<NavSeedLedger>(File.ReadAllText(path)); }
        catch { return null; }   // corrupt ledger → treat as absent (re-derives safely)
    }

    private static void SaveLedger(string path, NavSeedLedger ledger)
    {
        try { JsonStore.Save(path, ledger); }
        catch { /* best-effort */ }
    }

    // Per-set record of nav-seed items already offered. Anything listed here is never
    // re-added, so user deletions stick; a bundled item absent from all three lists is
    // new and gets added on the next apply.
    private sealed class NavSeedLedger
    {
        public List<string> Loops { get; set; } = new();
        public List<string> Favorites { get; set; } = new();
        public List<string> Folders { get; set; } = new();
        // Bundled loop → the revision of it this set holds (absent = as first shipped).
        public Dictionary<string, int> LoopRevisions { get; set; } = new();
        // Ids of the bundled favourite corrections already applied to this set.
        public List<string> FavoriteCorrections { get; set; } = new();
    }
}
