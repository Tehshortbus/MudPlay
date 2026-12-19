using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MudPlay.Game.Map;
using MudPlay.Game.Map.MpFile;
using MudPlay.Models.GameData;
using MudPlay.Models.Profile;
using MudPlay.Models.Settings;

namespace MudPlay.Services;

// The one-button import of a whole MegaMUD install (Game Data → Import MegaMUD
// install…): its BBSes, characters, item and monster settings, GOTOs and avoided
// rooms. Its loops go through MpBatchImportFlow beside this. Scan reads what the
// install holds and how it meets what MudPlay has; ImportAsync brings across what
// the user ticked, asking about each clash.
//
// A MegaMUD BBS already in MudPlay (the same name, else the same address and port)
// isn't added again, nor is a second one at an address this import already added
// (MegaMUD keeps one board per game on a host; MudPlay one per host, with a realm
// per game, which the user sets up): its characters go to the board that's there.
public sealed class MegaMudInstallImporter(
    ProfileService profile, BbsProfileStore bbs, SettingsResolver resolver, FavoritesStore favorites,
    MovementFilter movement, RoomGraphManager graph, PasswordProtector passwords,
    Func<int, ItemOverlay> installedItem, Func<int, MonsterOverlay> installedMonster,
    Func<int, string?> itemName, Func<int, string?> monsterName,
    Func<ProfileRef, string?> setOf, string activeSet, string? defaultSet,
    LogService? log, Action<string> notice)
{
    private const string LogCategory = "MegaMudImport";

    // ----- Scan ----------------------------------------------------------

    public sealed class Board(string megaMudName, MegaMudBbsRead read)
    {
        public string MegaMudName { get; } = megaMudName;
        public MegaMudBbsRead Read { get; } = read;
        public string MudPlayName { get; set; } = megaMudName;
        public bool Adds { get; set; }
        public string Note { get; set; } = string.Empty;
    }

    public sealed class Character(string name, MegaMudImportPlan plan)
    {
        public string Name { get; } = name;
        public MegaMudImportPlan Plan { get; } = plan;
        public string? MegaMudBbs => Plan.MegaMudBbsName;
        public string? MudPlayBbs { get; set; }
        public bool Exists { get; set; }
        public string Note { get; set; } = string.Empty;
    }

    public sealed record ScanResult(
        MegaMudInstall Install, IReadOnlyList<Board> Boards, IReadOnlyList<Character> Characters,
        IReadOnlyList<ProfileRef> OtherCharacters, IReadOnlyList<string> PathFiles, IReadOnlyList<string> Problems);

    public ScanResult Scan(MegaMudInstall install)
    {
        ArgumentNullException.ThrowIfNull(install);
        List<string> problems = new();
        List<BbsProfile> inMudPlay = bbs.PeekReadable().ToList();
        List<Board> boards = new();
        foreach (string name in install.BbsNames())
        {
            MegaMudBbsRead read;
            try
            {
                read = MegaMudBbsIni.Read(MegaMudIni.Parse(File.ReadAllText(MegaMudInstall.FindFile(install.BbsDir(name), "BBS.INI")!, Encoding.Latin1)), name);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                problems.Add($"BBS '{name}': couldn't read its BBS.INI ({ex.Message})");
                continue;
            }
            Board board = new(name, read);
            BbsProfile b = read.Board;
            if (inMudPlay.FirstOrDefault(m => SameName(m.Name, name)) is { } byName)
            {
                board.MudPlayName = byName.Name;
                board.Note = "already in MudPlay";
            }
            else if (inMudPlay.FirstOrDefault(m => SameAddress(m, b)) is { } byAddress)
            {
                board.MudPlayName = byAddress.Name;
                board.Note = $"already in MudPlay as '{byAddress.Name}' ({b.Host}:{b.Port})";
            }
            else if (boards.FirstOrDefault(o => o.Adds && SameAddress(o.Read.Board, b)) is { } sibling)
            {
                board.MudPlayName = sibling.MudPlayName;
                board.Note = $"same address as '{sibling.MegaMudName}' ({b.Host}:{b.Port}): added once, as '{sibling.MudPlayName}'";
            }
            else
            {
                board.Adds = true;
                board.Note = $"new: {b.Host}:{b.Port}, {b.LogonSteps?.Count ?? 0} logon step(s)";
            }
            boards.Add(board);
        }

        List<Character> characters = new();
        foreach (string name in install.CharacterNames())
        {
            MegaMudImportPlan plan;
            try
            {
                plan = MegaMudProfileImporter.Read(MegaMudIni.Parse(File.ReadAllText(install.CharacterIni(name), Encoding.Latin1)), name);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                problems.Add($"character '{name}': couldn't read its .ini ({ex.Message})");
                continue;
            }
            Character c = new(name, plan);
            if (boards.FirstOrDefault(b => SameName(b.MegaMudName, c.MegaMudBbs)) is { } board) c.MudPlayBbs = board.MudPlayName;
            else if (c.MegaMudBbs is { Length: > 0 } named && bbs.Exists(named)) c.MudPlayBbs = named;
            c.Exists = c.MudPlayBbs is not null && profile.Exists(c.MudPlayBbs, name);
            c.Note = c.MudPlayBbs is null
                ? $"its BBS '{c.MegaMudBbs}' is neither in the install nor in MudPlay: it can't be imported"
                : $"on '{c.MudPlayBbs}'" + (c.Exists ? " — MudPlay has a character of that name there; you'll be asked" : "");
            characters.Add(c);
        }

        IReadOnlyList<string> pathFiles = install.PathFiles();
        HashSet<(string, string)> incoming = characters.Where(c => c.MudPlayBbs is not null)
            .Select(c => (c.MudPlayBbs!.ToLowerInvariant(), c.Name)).ToHashSet();
        List<ProfileRef> others = profile.ListAll()
            .Where(r => !incoming.Contains((r.Bbs.ToLowerInvariant(), r.Name)) && setOf(r) == activeSet)
            .OrderBy(r => r.Bbs, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        log?.Info(LogCategory, $"scanned '{install.Root}': {boards.Count} BBS(es) ({boards.Count(b => b.Adds)} to add), "
            + $"{characters.Count} character(s), {pathFiles.Count} .mp file(s)"
            + (problems.Count > 0 ? $"; {problems.Count} problem(s): " + string.Join("; ", problems) : ""));
        return new ScanResult(install, boards, characters, others, pathFiles, problems);
    }

    private static bool SameName(string? a, string? b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

    private static bool SameAddress(BbsProfile a, BbsProfile b) =>
        a.Port == b.Port && a.Host.Trim().Length > 0 && SameName(a.Host, b.Host);

    // ----- Import --------------------------------------------------------

    public sealed record Choices(
        bool Boards, IReadOnlyList<Character> Characters, bool Settings, bool Gotos, IReadOnlyList<ProfileRef> GotoCharacters);

    // place asks the user for the rooms of GOTOs that couldn't be placed: a room per
    // row, null to skip it. Returns what was done, a line per part.
    public async Task<IReadOnlyList<string>> ImportAsync(ScanResult scan, Choices choices, ImportConflicts conflicts,
        Func<IReadOnlyList<(string What, string Detail)>, Task<IReadOnlyList<RoomKey?>>> place)
    {
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(choices);
        List<string> report = new();
        HashSet<string> added = choices.Boards ? AddBoards(scan, report) : new(StringComparer.OrdinalIgnoreCase);
        List<(Character From, ProfileRef As)> imported = await ImportCharactersAsync(choices.Characters, added, conflicts, report);
        if (choices.Settings && !Switched(report, "item and monster settings")) await ImportSettingsAsync(scan, imported, conflicts, report);
        if (choices.Gotos && !Switched(report, "GOTOs and avoided rooms")) await ImportGotosAsync(scan, imported, choices.GotoCharacters, place, report);
        foreach (string line in report) log?.Info(LogCategory, line);
        return report;
    }

    // The scan placed GOTOs on the map of the game data active then, and every step
    // waits on the user's answers: a step that finds another set active is left out
    // rather than placing on the wrong map.
    private bool Switched(List<string> report, string what)
    {
        if (graph.ActiveSet == activeSet) return false;
        report.Add($"{char.ToUpperInvariant(what[0])}{what[1..]}: not imported — the active game data changed from '{activeSet}' during the import");
        return true;
    }

    private HashSet<string> AddBoards(ScanResult scan, List<string> report)
    {
        HashSet<string> added = new(StringComparer.OrdinalIgnoreCase);
        foreach (Board b in scan.Boards.Where(b => b.Adds))
        {
            if (bbs.Exists(b.MudPlayName)) continue;
            BbsProfile board = b.Read.Board;
            // Its realm plays the game data the import's settings and GOTOs are for.
            foreach (RealmProfile realm in board.Realms) realm.ActiveGameDataSet = activeSet;
            bbs.Save(board);
            added.Add(b.MudPlayName);
            log?.Info(LogCategory, $"added BBS '{b.MudPlayName}' ({board.Host}:{board.Port}, {board.LogonSteps?.Count ?? 0} logon step(s))"
                + (b.Read.LeftBehind.Count > 0 ? $"; left behind, no MudPlay setting: {string.Join(", ", b.Read.LeftBehind)}" : ""));
        }
        int skipped = scan.Boards.Count - added.Count;
        report.Add($"BBSes: {added.Count} added" + (skipped > 0 ? $", {skipped} already in MudPlay or sharing an address" : "")
            + (added.Count > 0 ? " — set up their realms in Settings → BBS" : ""));
        return added;
    }

    private async Task<List<(Character, ProfileRef)>> ImportCharactersAsync(
        IReadOnlyList<Character> chosen, HashSet<string> addedBoards, ImportConflicts conflicts, List<string> report)
    {
        List<(Character, ProfileRef)> imported = new();
        HashSet<string> boardSettingsTaken = new(StringComparer.OrdinalIgnoreCase);
        int noBoard = 0, kept = 0, loaded = 0;
        int clashes = chosen.Count(c => c.MudPlayBbs is not null && profile.Exists(c.MudPlayBbs, c.Name));
        foreach (Character c in chosen)
        {
            if (c.MudPlayBbs is not { } board || !bbs.Exists(board))
            {
                noBoard++;
                continue;
            }
            ProfileRef target = new(board, c.Name);
            if (profile.Exists(board, c.Name))
            {
                if (profile.IsCurrent(target))
                {
                    loaded++;
                    clashes--;
                    continue;
                }
                bool overwrite = await conflicts.ReplaceAsync("character", "Character already in MudPlay",
                    $"MudPlay already has a character named '{c.Name}' on '{board}'. Overwrite it with MegaMUD's? "
                    + "Its settings, macros, GOTOs and everything else saved for it are replaced.", "Overwrite", clashes--);
                if (!overwrite)
                {
                    kept++;
                    continue;
                }
                profile.DeleteProfile(board, c.Name);
            }
            profile.CreateProfile(board, c.Name, fresh => c.Plan.ApplyTo(fresh, board, withLogin: true, passwords));
            // A board this import added takes its redial and cleanup settings from
            // the first character imported onto it.
            if (addedBoards.Contains(board) && c.Plan.HasBbsSettings && boardSettingsTaken.Add(board) && bbs.Get(board) is { } b)
            {
                c.Plan.ApplyToBbs(b);
                bbs.Save(b);
            }
            imported.Add((c, target));
            log?.Info(LogCategory, $"imported character '{c.Name}' onto '{board}': "
                + $"{c.Plan.Lines.Count(l => l.WasImported)} setting(s), {c.Plan.Lines.Count(l => !l.WasImported)} left behind");
        }
        report.Add($"Characters: {imported.Count} imported"
            + (kept > 0 ? $", {kept} kept as MudPlay had them" : "")
            + (loaded > 0 ? $", {loaded} skipped (loaded in this client — close it to overwrite)" : "")
            + (noBoard > 0 ? $", {noBoard} skipped (their BBS isn't in MudPlay)" : ""));
        return imported;
    }

    // ----- Item and monster settings -------------------------------------

    private async Task ImportSettingsAsync(ScanResult scan, List<(Character From, ProfileRef As)> imported,
        ImportConflicts conflicts, List<string> report)
    {
        MegaMudInstall install = scan.Install;
        Dictionary<string, MegaMudSettingsImport.Target> boardTargets = new(StringComparer.OrdinalIgnoreCase);
        foreach (Board b in scan.Boards)
        {
            if (bbs.Get(b.MudPlayName) is not { } board || RealmOn(board) is not { } realm) continue;
            if (AppPaths.UsableRealmFolder(board.Name, realm.Name) is not { } folder) continue;
            boardTargets[b.MegaMudName] = new(SettingsTier.Bbs, folder, null, $"only for BBS '{board.Name}'");
        }
        Dictionary<string, (string, MegaMudSettingsImport.Target)> charTargets = new(StringComparer.OrdinalIgnoreCase);
        foreach ((Character c, ProfileRef r) in imported)
            if (setOf(r) == activeSet)
                charTargets[c.Name] = (c.MegaMudBbs ?? string.Empty, new(SettingsTier.Character, r.Name, r.Bbs, $"only for '{r.Name}'"));
        MegaMudSettingsImport.Mapping mapping = new(boardTargets, charTargets);

        MegaMudSettingsImport.Levels<MegaMudItemOptions> items = Levels(install, scan, imported, "Items.md",
            d => MegaMudMdFile.ReadItems(d).ToDictionary(i => i.Number));
        MegaMudSettingsImport.Levels<MegaMudMonsterOptions> monsters = Levels(install, scan, imported, "Monsters.md",
            d => MegaMudMdFile.ReadMonsters(d).ToDictionary(m => m.Number));

        List<MegaMudOverride> plan = MegaMudSettingsImport.PlanItems(items, mapping, installedItem, itemName)
            .Concat(MegaMudSettingsImport.PlanMonsters(monsters, mapping, installedMonster, monsterName)).ToList();
        int otherNumbering = plan.Count(o => o.NameDiffers);
        plan.RemoveAll(o => o.NameDiffers);

        // What each override file holds now, and which planned records clash with it.
        Dictionary<(SettingsTier, string?, string?, string), IReadOnlyDictionary<string, JsonElement>> held = new();
        IReadOnlyDictionary<string, JsonElement> Held(MegaMudOverride o)
        {
            var key = (o.Target.Tier, o.Target.Scope, o.Target.CharacterBbs, o.Table);
            if (!held.TryGetValue(key, out IReadOnlyDictionary<string, JsonElement>? records))
                held[key] = records = resolver.ReadGameDataFor(o.Target.Tier, o.Target.Scope, o.Target.CharacterBbs, o.Table, activeSet);
            return records;
        }
        int clashes = plan.Count(o => Clash(o, Held(o)) is not null);

        int written = 0, kept = 0;
        foreach (var group in plan.GroupBy(o => (o.Target.Tier, o.Target.Scope, o.Target.CharacterBbs, o.Table)))
        {
            Dictionary<string, JsonElement> writes = new();
            foreach (MegaMudOverride o in group)
            {
                IReadOnlyDictionary<string, JsonElement> records = Held(o);
                string id = o.Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (Clash(o, records) is { } clash)
                {
                    bool replace = await conflicts.ReplaceAsync("setting", "Setting differs",
                        $"{(o.Table == MegaMudSettingsImport.ItemsTable ? "Item" : "Monster")} #{o.Number} '{o.Name}', {o.Target.Where}: "
                        + $"MudPlay has {clash.Mudplay}; MegaMUD has {clash.MegaMud}. Replace with MegaMUD's?", "Replace", clashes--);
                    if (!replace)
                    {
                        kept++;
                        continue;
                    }
                }
                JsonObject record = records.TryGetValue(id, out JsonElement existing) && JsonNode.Parse(existing.GetRawText()) is JsonObject e
                    ? e : new JsonObject();
                foreach ((string field, JsonNode? value) in o.Fields) record[field] = value?.DeepClone();
                writes[id] = JsonSerializer.SerializeToElement(record, JsonStore.Options);
                written++;
                if (o.WasUnknown)
                    notice($"[MegaMUD import: {o.Name} (#{o.Number}) was Unknown in MegaMUD — set to Neutral, {o.Target.Where}]");
            }
            if (writes.Count > 0)
                resolver.WriteGameDataFor(group.Key.Tier, group.Key.Scope, group.Key.CharacterBbs, group.Key.Table, activeSet, writes);
        }
        report.Add($"Item and monster settings: {written} record(s) written"
            + (kept > 0 ? $", {kept} kept as MudPlay had them" : "")
            + (otherNumbering > 0 ? $", {otherNumbering} left out (the active game data names that number otherwise)" : ""));
    }

    private static (string Mudplay, string MegaMud)? Clash(MegaMudOverride o, IReadOnlyDictionary<string, JsonElement> records)
    {
        string id = o.Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (!records.TryGetValue(id, out JsonElement existing) || JsonNode.Parse(existing.GetRawText()) is not JsonObject have)
            return null;
        List<string> theirs = new(), ours = new();
        foreach ((string field, JsonNode? value) in o.Fields)
        {
            if (have[field] is not { } current) continue;
            JsonNode? normal = MegaMudSettingsImport.Normalized(field, current);
            if (JsonNode.DeepEquals(normal, value)) continue;
            theirs.Add($"{field} {normal}");
            ours.Add($"{field} {value}");
        }
        return theirs.Count == 0 ? null : (string.Join(", ", theirs), string.Join(", ", ours));
    }

    private MegaMudSettingsImport.Levels<T> Levels<T>(MegaMudInstall install, ScanResult scan,
        List<(Character From, ProfileRef As)> imported, string fileName, Func<byte[], IReadOnlyDictionary<int, T>> read)
    {
        IReadOnlyDictionary<int, T>? Read(string dir)
        {
            if (MegaMudInstall.FindFile(dir, fileName) is not { } path) return null;
            try
            {
                byte[] data = File.ReadAllBytes(path);
                if (MegaMudMdFile.IsMdb2(data)) return read(data);
                log?.Warn(LogCategory, $"'{path}' isn't a MegaMUD data file; left out");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                log?.Warn(LogCategory, $"couldn't read '{path}' ({ex.Message}); left out");
            }
            return null;
        }
        return new MegaMudSettingsImport.Levels<T>(
            Read(install.DefaultDir), Read(install.AllCharactersDir),
            scan.Boards.ToDictionary(b => b.MegaMudName, b => Read(install.BbsDir(b.MegaMudName)), StringComparer.OrdinalIgnoreCase),
            imported.ToDictionary(i => i.From.Name, i => Read(install.CharacterDir(i.From.Name)), StringComparer.OrdinalIgnoreCase));
    }

    // The realm of a board that plays the active game data, else its first.
    private RealmProfile? RealmOn(BbsProfile board) =>
        board.Realms.FirstOrDefault(r => (r.ActiveGameDataSet ?? defaultSet) == activeSet) ?? board.RealmFor(null);

    // ----- GOTOs and avoided rooms -----------------------------------------

    private async Task ImportGotosAsync(ScanResult scan, List<(Character From, ProfileRef As)> imported,
        IReadOnlyList<ProfileRef> others, Func<IReadOnlyList<(string What, string Detail)>, Task<IReadOnlyList<RoomKey?>>> place,
        List<string> report)
    {
        MegaMudInstall install = scan.Install;
        Dictionary<string, MegaMudRoomsFile?> files = new(StringComparer.OrdinalIgnoreCase);
        MegaMudRoomsFile? Rooms(string dir)
        {
            if (files.TryGetValue(dir, out MegaMudRoomsFile? f)) return f;
            try
            {
                f = MegaMudInstall.FindFile(dir, "Rooms.md") is { } path ? MegaMudRoomsFile.Parse(File.ReadAllText(path, Encoding.Latin1)) : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                log?.Warn(LogCategory, $"couldn't read Rooms.md in '{dir}' ({ex.Message}); left out");
                f = null;
            }
            return files[dir] = f;
        }

        // Each character's levels, lowest first: Default, its MegaMUD board, All, itself.
        List<(ProfileRef Who, List<string> Levels)> recipients = new();
        int otherData = 0;
        foreach ((Character c, ProfileRef r) in imported)
            recipients.Add((r, [install.DefaultDir, .. c.MegaMudBbs is { Length: > 0 } b ? [install.BbsDir(b)] : Array.Empty<string>(),
                install.AllCharactersDir, install.CharacterDir(c.Name)]));
        foreach (ProfileRef r in others)
        {
            Board? board = scan.Boards.FirstOrDefault(b => SameName(b.MudPlayName, r.Bbs));
            recipients.Add((r, [install.DefaultDir, .. board is not null ? [install.BbsDir(board.MegaMudName)] : Array.Empty<string>(),
                install.AllCharactersDir]));
        }
        recipients.RemoveAll(x =>
        {
            if (setOf(x.Who) == activeSet) return false;
            otherData++;
            return true;
        });

        MegaMudGotoPlacer placer = new(graph);
        IReadOnlySet<RoomKey> shipped = favorites.StarterRooms(activeSet);
        Dictionary<MegaMudRoomEntry, MegaMudGotoPlacement> placed = new();
        Dictionary<MegaMudRoomEntry, RoomKey?> byHand = new();
        HashSet<MegaMudRoomEntry> packaged = new();
        List<(ProfileRef Who, List<MegaMudRoomEntry> Entries)> wanted = new();
        foreach ((ProfileRef who, List<string> levels) in recipients)
        {
            Dictionary<string, MegaMudRoomEntry> resolved = new(StringComparer.OrdinalIgnoreCase);
            foreach (string dir in levels)
                foreach (MegaMudRoomEntry e in Rooms(dir)?.Rooms ?? [])
                    resolved[e.Code.Length > 0 ? e.Code : e.HashExits + ":" + e.Name] = e;
            List<MegaMudRoomEntry> entries = new();
            foreach (MegaMudRoomEntry e in resolved.Values)
            {
                bool avoid = e.Options.HasFlag(MegaMudRoomOptions.Avoid);
                bool gotoEntry = !e.Options.HasFlag(MegaMudRoomOptions.HideInGoto);
                if (!placed.TryGetValue(e, out MegaMudGotoPlacement? p)) placed[e] = p = placer.Place(e);
                if (gotoEntry && ((p.Room is { } k && shipped.Contains(k)) || (p.Hint is { } h && shipped.Contains(h))))
                {
                    packaged.Add(e);
                    gotoEntry = false;
                }
                if (!gotoEntry && !avoid) continue;
                if (p.Room is null) byHand.TryAdd(e, null);
                entries.Add(e);
            }
            wanted.Add((who, entries));
        }

        if (byHand.Count > 0)
        {
            List<MegaMudRoomEntry> rows = byHand.Keys.OrderBy(e => e.Group, StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();
            IReadOnlyList<RoomKey?> rooms = await place(rows.Select(e => (
                $"{e.Code}  {e.Group} / {MegaMudGotoPlacer.Label(e)}",
                (e.Options.HasFlag(MegaMudRoomOptions.Avoid) ? "An avoided room. " : "")
                + (placed[e].Hint is { } h
                    ? $"Its name says {h.Map}/{h.Room}, but that room's name doesn't match."
                    : "No room on the map matches its name and exits."))).ToList());
            if (Switched(report, "GOTOs and avoided rooms")) return;
            for (int i = 0; i < rows.Count; i++) byHand[rows[i]] = rooms[i];
        }

        int gotos = 0, avoided = 0, skipped = byHand.Count(kv => kv.Value is null);
        foreach ((ProfileRef who, List<MegaMudRoomEntry> entries) in wanted)
        {
            List<FavoriteRoom> rooms = new();
            List<RoomKey> avoid = new();
            foreach (MegaMudRoomEntry e in entries)
            {
                if ((placed[e].Room ?? (byHand.TryGetValue(e, out RoomKey? set) ? set : null)) is not { } k) continue;
                if (e.Options.HasFlag(MegaMudRoomOptions.Avoid)) avoid.Add(k);
                if (!e.Options.HasFlag(MegaMudRoomOptions.HideInGoto) && !packaged.Contains(e))
                {
                    string folder = NavFolders.Normalize(e.Group);
                    rooms.Add(new FavoriteRoom(k.Map, k.Room, MegaMudGotoPlacer.Label(e), folder.Length == 0 ? null : folder));
                }
            }
            int g = favorites.AddImported(who, activeSet, rooms);
            int a = movement.AddAvoided(who, avoid);
            gotos += g;
            avoided += a;
            log?.Info(LogCategory, $"'{who.Name}' on '{who.Bbs}': {g} GOTO(s) and {a} avoided room(s) added");
        }
        report.Add($"GOTOs: {gotos} added across {wanted.Count} character(s), {avoided} avoided room(s); "
            + $"{packaged.Count} already shipped with MudPlay"
            + (skipped > 0 ? $", {skipped} not placed (skipped)" : "")
            + (otherData > 0 ? $"; {otherData} character(s) left out (they play other game data)" : ""));
    }
}
