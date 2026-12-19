using System.Text.Json;
using MudPlay.Game.Map;
using MudPlay.Game.Map.MpFile;
using MudPlay.Models.GameData;
using MudPlay.Models.Profile;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// The MegaMUD install import end to end, on a made-up install folder: BBSes matched
// and added once per address, a character brought across onto its board, its GOTOs
// and avoided rooms resolved through MegaMUD's levels, and a setting MudPlay holds
// otherwise asked about.
public sealed class MegaMudInstallImporterTests : IDisposable
{
    private readonly string _tag = Guid.NewGuid().ToString("N")[..8];
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mudplay-mminstall-" + Path.GetRandomFileName());
    private string Install => Path.Combine(_root, "Megamud");
    private string Game1 => $"MM Game 1 {_tag}";
    private string Game2 => $"MM Game 2 {_tag}";
    private string Set => $"mmset-{_tag}";
    private const string Hero = "Hero";

    private readonly ProfileService _profiles = TestProfiles.Loaded();
    private readonly BbsProfileStore _bbs = new();
    private readonly RoomGraphManager _graph;
    private readonly SettingsResolver _resolver;
    private readonly MegaMudInstallImporter _importer;
    private readonly List<string> _notices = new();

    // A square: 1/1 Start, 1/2 North, 1/3 East, 1/4 Corner.
    private const string Square = """
        [
          { "Map Number": 1, "Room Number": 1, "Name": "Start",
            "N": "1/2", "S": "0", "E": "1/3", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 2, "Name": "North",
            "N": "0", "S": "1/1", "E": "1/4", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 3, "Name": "East",
            "N": "1/4", "S": "0", "E": "0", "W": "1/1", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 4, "Name": "Corner",
            "N": "0", "S": "1/3", "E": "0", "W": "1/2", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" }
        ]
        """;

    public MegaMudInstallImporterTests()
    {
        ScratchRoot.Require();
        Directory.CreateDirectory(Path.Combine(_root, "data", Set));
        File.WriteAllText(Path.Combine(_root, "data", Set, "Rooms.json"), Square);
        GameDataCache cache = new(Path.Combine(_root, "data"));
        cache.SwitchSet(Set);
        _graph = new RoomGraphManager(cache);
        _graph.OnActiveSetChanged(Set);
        _resolver = new SettingsResolver(new SettingsService(), _bbs, _profiles, () => Set);

        // MudPlay ships one GOTO for this map: North.
        string starters = Path.Combine(_root, "starters.json");
        File.WriteAllText(starters, """{ "Favorites": [ { "Map": 1, "Room": 2, "Label": "North" } ] }""");
        FavoritesStore favorites = new(_profiles, cache, () => Set, starterFile: _ => starters);

        _importer = new MegaMudInstallImporter(_profiles, _bbs, _resolver, favorites, new MovementFilter(_profiles), _graph,
            new PasswordProtector(), _ => new ItemOverlay(), _ => new MonsterOverlay(), n => $"item {n}", _ => null,
            _ => Set, Set, null, null, _notices.Add);

        WriteInstall();
    }

    public void Dispose()
    {
        foreach (string bbs in new[] { Game1, Game2 })
            if (_bbs.Exists(bbs)) _bbs.Delete(bbs);
        string overrides = AppPaths.OverrideFile(SettingsTier.Global, null, "Items", Set);
        if (File.Exists(overrides)) File.Delete(overrides);
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { /* best-effort cleanup of a scratch folder */ }
    }

    private string H(int room) => MegaMudHash.ComputeHashExits(_graph.GetRoom(new RoomKey(1, room))!);

    private void WriteInstall()
    {
        string bbsIni(string name) => $"[{name}]\nTelnetAddr=mm-{_tag}.example\nTelnetPort=2323\n"
            + "LogonPrompt0=Please enter your username:\nLogonReply0={userid}^M\nPvPLevel=0\n";
        foreach (string board in new[] { Game1, Game2 })
        {
            Directory.CreateDirectory(Path.Combine(Install, "BBS", board));
            File.WriteAllText(Path.Combine(Install, "BBS", board, "BBS.INI"), bbsIni(board));
        }
        Directory.CreateDirectory(Path.Combine(Install, "Default"));
        File.WriteAllText(Path.Combine(Install, "Default", "ROOMS.md"), string.Join("\n",
            $"{H(1)}:0:0:0:0:STRT:Town:Start-1 1",
            $"{H(2)}:0:0:0:0:NRTH:Town:North-1 2",        // shipped with MudPlay
            $"{H(3)}:40:0:0:0:HIDE:Town:East-1 3",        // hidden from the GOTO list
            $"{H(3)}:60:0:0:0:AVOD:Town:East, avoided",   // hidden and avoided
            "ZZZZZZZZ:0:0:0:0:LOST:Wilds:Lost room"));     // nowhere on the map
        Directory.CreateDirectory(Path.Combine(Install, "Chars", Hero));
        File.WriteAllText(Path.Combine(Install, "Chars", Hero + ".ini"), $"[BBS]\nBbsName={Game1}\nUserID=\nPassword=\n");
        // The character's own level renames a GOTO.
        File.WriteAllText(Path.Combine(Install, "Chars", Hero, "Rooms.md"), $"{H(1)}:0:0:0:0:STRT:Town:Start Here-1 1");
    }

    private static ImportConflicts NeverAsked() =>
        new((_, body, _, _) => throw new InvalidOperationException("asked about: " + body));

    [Fact]
    public void Scan_AddsOneBbsPerAddress_AndPutsTheCharacterOnIt()
    {
        MegaMudInstallImporter.ScanResult scan = _importer.Scan(MegaMudInstall.Open(Install)!);

        Assert.Equal(new[] { (Game1, true, Game1), (Game2, false, Game1) },
            scan.Boards.Select(b => (b.MegaMudName, b.Adds, b.MudPlayName)));
        MegaMudInstallImporter.Character hero = Assert.Single(scan.Characters);
        Assert.Equal((Hero, Game1, false), (hero.Name, hero.MudPlayBbs, hero.Exists));
    }

    [Fact]
    public async Task Import_AddsTheBoardAndCharacter_WithItsGotosAndAvoidedRooms()
    {
        MegaMudInstallImporter.ScanResult scan = _importer.Scan(MegaMudInstall.Open(Install)!);
        List<string> placed = new();

        await _importer.ImportAsync(scan, new MegaMudInstallImporter.Choices(true, scan.Characters, false, true, []),
            NeverAsked(), rows =>
            {
                placed.AddRange(rows.Select(r => r.What));
                return Task.FromResult<IReadOnlyList<RoomKey?>>([new RoomKey(1, 4)]);
            });

        Assert.Equal("{userid}", Assert.Single(_bbs.Get(Game1)!.LogonSteps!).Send);
        Assert.False(_bbs.Exists(Game2));
        Assert.Contains("LOST", Assert.Single(placed));
        CharacterProfile hero = JsonStore.Load<CharacterProfile>(AppPaths.CharacterProfileFile(Game1, Hero))!;
        // The shipped starter first (its first list), then what the import added: the
        // character's own name for Start, and the GOTO placed by hand.
        Assert.Equal(new (string, string?, string?)[] { ("1/2", "North", null), ("1/1", "Start Here", "Town"), ("1/4", "Lost room", "Wilds") },
            hero.Favorites!.Select(f => ($"{f.Map}/{f.Room}", f.Label, f.Folder)));
        Assert.Equal("1/3", $"{Assert.Single(hero.AvoidedRooms!).Map}/{hero.AvoidedRooms![0].Room}");
    }

    [Fact]
    public async Task Settings_WriteWhatDiffers_AndAskBeforeReplacingWhatMudPlayHolds()
    {
        byte[] first = MegaMudMdFileTests.Record(1, "item 1");
        MegaMudMdFileTests.U16(first, 0x6E, 0x0002);
        byte[] second = MegaMudMdFileTests.Record(2, "item 2");
        MegaMudMdFileTests.U16(second, 0x6E, 0x0002);
        File.WriteAllBytes(Path.Combine(Install, "Default", "Items.md"), MegaMudMdFileTests.File((0, first), (0x100, second)));
        _resolver.WriteGameDataFor(SettingsTier.Global, null, null, "Items", Set,
            new Dictionary<string, JsonElement> { ["2"] = JsonSerializer.SerializeToElement(new { AutoCollect = false }) });
        List<string> asked = new();
        ImportConflicts skip = new((_, body, _, _) =>
        {
            asked.Add(body);
            return Task.FromResult(ImportConflictAnswer.Skip);
        });

        MegaMudInstallImporter.ScanResult scan = _importer.Scan(MegaMudInstall.Open(Install)!);
        await _importer.ImportAsync(scan, new MegaMudInstallImporter.Choices(false, [], true, false, []), skip,
            _ => throw new InvalidOperationException("nothing to place"));

        IReadOnlyDictionary<string, JsonElement> held = _resolver.ReadGameDataFor(SettingsTier.Global, null, null, "Items", Set);
        Assert.True(held["1"].GetProperty("AutoCollect").GetBoolean());
        Assert.False(held["2"].GetProperty("AutoCollect").GetBoolean());
        Assert.Contains("#2 'item 2'", Assert.Single(asked));
    }
}
