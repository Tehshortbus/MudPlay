namespace MudPlay.Services;

// A MegaMUD install folder, read for the one-button import. MegaMUD keeps its
// settings in levels, one folder each (user, 2026-12-19):
//   Default\          the installed defaults, for every character and BBS; also
//                     where the loops (.mp) and the room list (Rooms.md) live
//   BBS\<name>\       one board: its BBS.INI, and what the user set for that board
//   Chars\All\        what the user set for every character
//   Chars\<name>\     what the user set for one character, whose Chars\<name>.ini
//                     names its board ([BBS] BbsName) and holds its other settings
// A setting resolves character, then All, then BBS, then Default: the first level
// that has it wins. A level folder holds only what was set at that level, so a
// record missing from it falls through to the level below.
public sealed class MegaMudInstall
{
    private MegaMudInstall(string root) => Root = root;

    public string Root { get; }

    public string DefaultDir => Path.Combine(Root, "Default");
    public string AllCharactersDir => Path.Combine(Root, "Chars", "All");
    public string BbsDir(string bbs) => Path.Combine(Root, "BBS", bbs);
    public string CharacterDir(string character) => Path.Combine(Root, "Chars", character);
    public string CharacterIni(string character) => Path.Combine(Root, "Chars", character + ".ini");

    // The install at root, or null when root isn't one: it must have a Default
    // folder or a Chars folder.
    public static MegaMudInstall? Open(string root) =>
        Directory.Exists(Path.Combine(root, "Default")) || Directory.Exists(Path.Combine(root, "Chars"))
            ? new MegaMudInstall(root)
            : null;

    // The boards with a BBS.INI, by folder name.
    public IReadOnlyList<string> BbsNames() =>
        SubFolders(Path.Combine(Root, "BBS")).Where(d => FindFile(BbsDir(d), "BBS.INI") is not null).ToList();

    // The characters with a Chars\<name>.ini, by name.
    public IReadOnlyList<string> CharacterNames()
    {
        string chars = Path.Combine(Root, "Chars");
        if (!Directory.Exists(chars)) return [];
        return Directory.EnumerateFiles(chars, "*.ini")
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .Where(n => !n.Equals("All", StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    // Every .mp file in a level folder: Default first, then the boards, All and each
    // character. MudPlay keeps loops per game data, not per character, so a level's
    // file is offered like any other.
    public IReadOnlyList<string> PathFiles()
    {
        IEnumerable<string> folders = new[] { DefaultDir }
            .Concat(BbsNames().Select(BbsDir))
            .Append(AllCharactersDir)
            .Concat(CharacterNames().Select(CharacterDir));
        return folders.Where(Directory.Exists)
            .SelectMany(d => Directory.EnumerateFiles(d, "*.mp", MpFiles))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    // Any case, as a copy off Windows keeps whatever case the file was saved in
    // (LOOP.MP, Loop.Mp).
    private static readonly EnumerationOptions MpFiles = new() { MatchCasing = MatchCasing.CaseInsensitive, IgnoreInaccessible = true };

    // The file named fileName in dir, in whatever case it was saved (the Stock install
    // has Rooms.md, the Paradigm one ROOMS.md), or null.
    public static string? FindFile(string dir, string fileName) =>
        Directory.Exists(dir)
            ? Directory.EnumerateFiles(dir).FirstOrDefault(f =>
                string.Equals(Path.GetFileName(f), fileName, StringComparison.OrdinalIgnoreCase))
            : null;

    private static IEnumerable<string> SubFolders(string dir) =>
        Directory.Exists(dir)
            ? Directory.EnumerateDirectories(dir).Select(Path.GetFileName).OfType<string>().Order(StringComparer.OrdinalIgnoreCase)
            : [];
}
