using System.IO;
using System.Linq;
using System.Text.Json;
using MudPlay.Models.GameData;

namespace MudPlay.Services;

// What a set holds that Manage Game Data Sets can copy or move, item by item, and
// how each kind of item goes across.
public sealed partial class GameDataSetManager
{
    private const string FlavorPrefixesKey = "flavor";
    private const string WholeMessagesFileKey = "file";

    // Every item setName holds for the given parts, in the dialog's order.
    public static List<GameDataSetItem> ItemsOf(string setName, GameDataSetPart parts)
    {
        List<GameDataSetItem> items = new();
        if (string.IsNullOrWhiteSpace(setName) || PathGuard.Child(AppPaths.GameDataRoot, setName) is null) return items;
        if (parts.HasFlag(GameDataSetPart.Loops)) items.AddRange(LoopItems(setName));
        if (parts.HasFlag(GameDataSetPart.Messages)) items.AddRange(MessageItems(setName));
        if (parts.HasFlag(GameDataSetPart.RecordOverrides)) items.AddRange(OverrideItems(setName));
        if (parts.HasFlag(GameDataSetPart.Discovered)) items.AddRange(DiscoveredItems(setName));
        return items;
    }

    // Take one part's picked items across; null when none of them was there to take,
    // else how much went, for the result line.
    private static string? Transfer(string sourceSet, string destSet, GameDataSetPart part, List<GameDataSetItem> picked, bool move) =>
        part switch
        {
            GameDataSetPart.Loops           => TransferLoops(sourceSet, destSet, picked, move),
            GameDataSetPart.Messages        => TransferMessages(sourceSet, destSet, picked, move),
            GameDataSetPart.RecordOverrides => TransferOverrides(sourceSet, destSet, picked, move),
            GameDataSetPart.Discovered      => TransferDiscovered(sourceSet, destSet, picked, move),
            _ => null,
        };

    private static string Count(int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";

    // ----- Loops ---------------------------------------------------------

    // Each file under the set's Loops folder (loops, Auto-Lair setups), grouped by the
    // nav folder it sits in, and each empty nav folder, which a move would otherwise
    // leave behind. Keyed by its path under Loops, a folder's ending in '/'.
    private static IEnumerable<GameDataSetItem> LoopItems(string setName)
    {
        string root = AppPaths.GameDataSetLoopsFolder(setName);
        if (!Directory.Exists(root)) yield break;
        foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                     .Order(StringComparer.OrdinalIgnoreCase))
        {
            string rel = LoopPath(root, file);
            string label = Path.GetFileNameWithoutExtension(file)
                + (file.EndsWith(".lair", StringComparison.OrdinalIgnoreCase) ? " (lair setup)" : "");
            yield return new GameDataSetItem(GameDataSetPart.Loops, FolderOf(rel), label, rel);
        }
        foreach (string dir in Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories)
                     .Where(d => !Directory.EnumerateFileSystemEntries(d).Any())
                     .Order(StringComparer.OrdinalIgnoreCase))
        {
            string rel = LoopPath(root, dir);
            yield return new GameDataSetItem(GameDataSetPart.Loops, FolderOf(rel),
                Path.GetFileName(dir) + " (empty folder)", rel + "/");
        }
    }

    private static string LoopPath(string root, string path) => Path.GetRelativePath(root, path).Replace('\\', '/');

    private static string FolderOf(string rel) => rel.Contains('/') ? rel[..rel.LastIndexOf('/')] : string.Empty;

    // A file of the same name in the destination is replaced. A move then clears
    // the folders it emptied, the Loops folder itself included.
    private static string? TransferLoops(string sourceSet, string destSet, List<GameDataSetItem> picked, bool move)
    {
        string from = AppPaths.GameDataSetLoopsFolder(sourceSet), to = AppPaths.GameDataSetLoopsFolder(destSet);
        int files = 0;
        HashSet<string> emptied = new(StringComparer.OrdinalIgnoreCase);
        foreach (GameDataSetItem item in picked)
        {
            if (item.Key.EndsWith('/'))
            {
                string dir = Path.Combine(from, item.Key.TrimEnd('/'));
                if (!Directory.Exists(dir)) continue;
                Directory.CreateDirectory(Path.Combine(to, item.Key.TrimEnd('/')));
                if (move && !Directory.EnumerateFileSystemEntries(dir).Any())
                {
                    Directory.Delete(dir);
                    emptied.Add(Path.GetDirectoryName(dir)!);
                }
                files++;
                continue;
            }
            string source = Path.Combine(from, item.Key);
            if (!File.Exists(source)) continue;
            string target = Path.Combine(to, item.Key);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target, overwrite: true);
            if (move)
            {
                File.Delete(source);
                emptied.Add(Path.GetDirectoryName(source)!);
            }
            files++;
        }
        string rootFull = Path.GetFullPath(from).TrimEnd(Path.DirectorySeparatorChar);
        foreach (string dir in emptied)
        {
            for (string? d = dir; d is not null && Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any();
                 d = Path.GetDirectoryName(d))
            {
                bool isRoot = string.Equals(Path.GetFullPath(d).TrimEnd(Path.DirectorySeparatorChar), rootFull,
                    StringComparison.OrdinalIgnoreCase);
                Directory.Delete(d);
                if (isRoot) break;
            }
        }
        return files == 0 ? null : Count(files, "file", "files");
    }

    // ----- Message edits -------------------------------------------------

    // The flavor prefixes, and each edit in the set's message file: a message whose
    // flags or links changed, one edited or added, a shipped one removed. A message
    // file from before edits were kept that way (or one that can't be read) is one
    // item, taken whole.
    private static IEnumerable<GameDataSetItem> MessageItems(string setName)
    {
        if (File.Exists(AppPaths.FlavorPrefixesFile(setName)))
            yield return new GameDataSetItem(GameDataSetPart.Messages, string.Empty, "Flavor prefixes", FlavorPrefixesKey);
        string path = AppPaths.MessagesFile(setName);
        if (!File.Exists(path)) yield break;
        if (ReadDelta(path) is not { } delta)
        {
            yield return new GameDataSetItem(GameDataSetPart.Messages, string.Empty,
                "All message edits (a file from an older version, taken whole)", WholeMessagesFileKey);
            yield break;
        }
        foreach (SeedDelta<MessageRecord>.Entry entry in MessageStore.Delta.Entries(delta))
            yield return new GameDataSetItem(GameDataSetPart.Messages, string.Empty, MessageLabel(entry), entry.Key);
    }

    private static string MessageLabel(SeedDelta<MessageRecord>.Entry entry)
    {
        if (entry.Record is not { } record)
            return $"A shipped message you removed ({string.Join(", ", entry.Removed.Select(k => k[(k.IndexOf('|') + 1)..]))})";
        string links = record.Links is { Count: > 0 } l ? " [" + string.Join(", ", l.Select(x => $"{x.Table}#{x.Number}")) + "]" : "";
        string what = entry.Kind == SeedDelta<MessageRecord>.EntryKind.Override ? "flags or links changed"
            : entry.Removed.Count > 0 ? "edited"
            : "added";
        return $"{record.Name}{links} — {what}";
    }

    // The set's message file as edits; null for an older full list or a file that
    // can't be read, which go across whole.
    private static SeedDelta<MessageRecord>.DeltaFile? ReadDelta(string path)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            return doc.RootElement.ValueKind == JsonValueKind.Object
                ? doc.RootElement.Deserialize<SeedDelta<MessageRecord>.DeltaFile>(JsonStore.Options) ?? new()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // The picked edits join the destination's own, each replacing the destination's
    // edit of the same message; a move takes them out of the source's file.
    private static string? TransferMessages(string sourceSet, string destSet, List<GameDataSetItem> picked, bool move)
    {
        int taken = 0;
        HashSet<string> keys = picked.Select(i => i.Key).ToHashSet(StringComparer.Ordinal);
        if (keys.Contains(FlavorPrefixesKey) && TakeFile(AppPaths.FlavorPrefixesFile(sourceSet), AppPaths.FlavorPrefixesFile(destSet), move))
            taken++;

        string from = AppPaths.MessagesFile(sourceSet), to = AppPaths.MessagesFile(destSet);
        if (!File.Exists(from)) return taken == 0 ? null : Count(taken, "item", "items");
        if (keys.Contains(WholeMessagesFileKey))
        {
            if (TakeFile(from, to, move)) taken++;
            return taken == 0 ? null : Count(taken, "item", "items");
        }

        SeedDelta<MessageRecord>.DeltaFile source = ReadDelta(from)
            ?? throw new IOException($"'{from}' changed since it was listed; open Manage Sets again.");
        SeedDelta<MessageRecord>.DeltaFile dest = File.Exists(to)
            ? ReadDelta(to) ?? throw new IOException(
                $"'{destSet}' keeps its message edits the older way; load that set once so they are brought up to date, then try again.")
            : new();
        List<SeedDelta<MessageRecord>.Entry> entries = MessageStore.Delta.Entries(source).Where(e => keys.Contains(e.Key)).ToList();
        if (entries.Count == 0) return taken == 0 ? null : Count(taken, "item", "items");

        MessageStore.Delta.Take(source, dest, entries, move);
        JsonStore.Save(to, dest);
        if (move)
        {
            if (source.Overrides.Count + source.Records.Count + source.Removed.Count == 0) File.Delete(from);
            else JsonStore.Save(from, source);
        }
        taken += entries.Count;
        return Count(taken, "item", "items");
    }

    private static bool TakeFile(string from, string to, bool move)
    {
        if (!File.Exists(from)) return false;
        File.Copy(from, to, overwrite: true);
        if (move) File.Delete(from);
        return true;
    }

    // ----- Game Data Browser edits ----------------------------------------

    // Each record's edit, at each tier the set has edits for, grouped by table and
    // named by the record's name in the set's own table where it has one. Keyed by
    // its tier file and record.
    private static IEnumerable<GameDataSetItem> OverrideItems(string setName)
    {
        Dictionary<string, Dictionary<string, string>> names = new(StringComparer.OrdinalIgnoreCase);
        foreach (string file in OverrideFilesOf(setName).Order(StringComparer.OrdinalIgnoreCase))
        {
            if (ReadOverrides(file) is not { Count: > 0 } records) continue;
            string table = Path.GetFileName(file)[..^OverrideSuffix(setName).Length];
            if (!names.TryGetValue(table, out Dictionary<string, string>? tableNames))
                names[table] = tableNames = RecordNames(setName, table);
            string tier = TierOf(file);
            foreach (string id in records.Keys.OrderBy(k => int.TryParse(k, out int n) ? n : int.MaxValue).ThenBy(k => k, StringComparer.Ordinal))
            {
                string name = tableNames.TryGetValue(id, out string? n) ? " " + n : "";
                yield return new GameDataSetItem(GameDataSetPart.RecordOverrides, table, $"#{id}{name} — {tier}", file + "\n" + id);
            }
        }
    }

    private static Dictionary<string, JsonElement>? ReadOverrides(string path)
    {
        try
        {
            return File.Exists(path)
                ? JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(path), JsonStore.Options)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // Who an override file's edits are for, from where it sits: Global/ is all
    // characters, a realm's folder its realm, a profile's folder its character.
    private static string TierOf(string file)
    {
        string dir = Path.GetDirectoryName(file)!;
        if (string.Equals(Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar),
                Path.GetFullPath(Path.Combine(AppPaths.DataRoot, "Global")).TrimEnd(Path.DirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase))
            return "all characters";
        string[] parts = Path.GetRelativePath(AppPaths.BbsDir, dir).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (parts.Length >= 3 && string.Equals(parts[1], "profiles", StringComparison.OrdinalIgnoreCase))
            return $"character {parts[2]}";
        if (parts.Length >= 3 && string.Equals(parts[1], "Realms", StringComparison.OrdinalIgnoreCase))
            return $"realm {parts[0]}:{parts[2]}";
        return string.Join("/", parts);
    }

    // Record numbers to names in the set's own table file, for the labels. Empty when
    // the set has no such table or it can't be read.
    private static Dictionary<string, string> RecordNames(string setName, string table)
    {
        Dictionary<string, string> names = new(StringComparer.Ordinal);
        string dir = AppPaths.GameDataSetDir(setName);
        string? path = Directory.Exists(dir)
            ? Directory.EnumerateFiles(dir, "*.json").FirstOrDefault(p =>
                string.Equals(Path.GetFileName(p), table + ".json", StringComparison.OrdinalIgnoreCase))
            : null;
        if (path is null) return names;
        try
        {
            using FileStream stream = File.OpenRead(path);
            foreach (GameRow row in GameTableReader.Read(stream).Rows)
                if (row.TryGetProperty("Number", out GameValue number) && number.TryGetInt32(out int n)
                    && row.TryGetProperty("Name", out GameValue name) && name.GetString()?.Trim() is { Length: > 0 } text)
                    names.TryAdd(n.ToString(System.Globalization.CultureInfo.InvariantCulture), text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Labels only: a record is listed by its number without its name.
        }
        return names;
    }

    // Each picked record's edit goes into the destination's file for the same tier and
    // table, replacing the destination's edit of that record; a move takes it out of
    // the source's file, and a file left empty goes.
    private static string? TransferOverrides(string sourceSet, string destSet, List<GameDataSetItem> picked, bool move)
    {
        int taken = 0;
        foreach (IGrouping<string, GameDataSetItem> byFile in picked.GroupBy(i => i.Key[..i.Key.LastIndexOf('\n')], StringComparer.Ordinal))
        {
            string file = byFile.Key;
            if (ReadOverrides(file) is not { } source) continue;
            string target = OverrideFileFor(file, sourceSet, destSet);
            Dictionary<string, JsonElement> dest = File.Exists(target)
                ? ReadOverrides(target) ?? throw new IOException($"'{target}' can't be read; nothing was written into it.")
                : new();
            int before = taken;
            foreach (GameDataSetItem item in byFile)
            {
                string id = item.Key[(item.Key.LastIndexOf('\n') + 1)..];
                if (!source.Remove(id, out JsonElement record)) continue;
                dest[id] = record;
                taken++;
            }
            if (taken == before) continue;
            JsonStore.Save(target, dest);
            if (!move) continue;
            if (source.Count == 0) File.Delete(file);
            else JsonStore.Save(file, source);
        }
        return taken == 0 ? null : Count(taken, "record", "records");
    }

    // ----- Discovered ----------------------------------------------------

    // Each discovered item and monster by name; a set's discovered rooms (with its
    // corrections) and shops as one item each, since their records lead to each other.
    private static IEnumerable<GameDataSetItem> DiscoveredItems(string setName)
    {
        foreach ((string table, string? name, int count) in DiscoveredRecordStore.RecordsIn(AppPaths.GameDataSetDir(setName)))
            yield return name is not null
                ? new GameDataSetItem(GameDataSetPart.Discovered, table, name, table + "\n" + name)
                : new GameDataSetItem(GameDataSetPart.Discovered, table, WholeTableLabel(table, count), table + "\n");
    }

    private static string WholeTableLabel(string table, int count) =>
        string.Equals(table, DiscoveredRecordStore.ShopsTable, StringComparison.OrdinalIgnoreCase)
            ? $"All discovered shops and trainers ({count})"
            : $"All discovered rooms and corrections ({count})";

    // Merged record by record (DiscoveredRecordStore.Merge): one the destination
    // already has is skipped.
    private static string? TransferDiscovered(string sourceSet, string destSet, List<GameDataSetItem> picked, bool move)
    {
        HashSet<string> keys = picked.Select(i => i.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Pick(string table, string? name) => keys.Contains(table + "\n" + (name ?? string.Empty));
        string from = AppPaths.GameDataSetDir(sourceSet);
        (int added, int skipped) = DiscoveredRecordStore.Merge(from, AppPaths.GameDataSetDir(destSet), Pick);
        if (move) DiscoveredRecordStore.RemoveFrom(from, Pick);
        return added + skipped == 0 ? null : $"{added} added, {skipped} already there";
    }
}
