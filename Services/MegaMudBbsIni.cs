using MudPlay.Models.Profile;
using MudPlay.Models.Settings;

namespace MudPlay.Services;

// A MegaMUD board's BBS.INI (BBS\<name>\BBS.INI, one section named after the board),
// read as a new MudPlay BBS. What has a MudPlay home comes across: the address, the
// logon prompts and replies as its logon steps, and its realm's exit command and
// runic word. The rest is listed as left behind: MudPlay has no setting for it, or
// keys on other text (its sysop-broadcast and shutdown rules match the first row of
// the host's message, where MegaMUD's texts are words from anywhere in it).
public static class MegaMudBbsIni
{
    private const int LogonPairs = 20;

    private static readonly string[] Known =
    [
        "TelnetAddr", "TelnetPort", "LogoffCmd", "RunicName",
        .. Enumerable.Range(0, LogonPairs).SelectMany(i => new[] { $"LogonPrompt{i}", $"LogonReply{i}" }),
    ];

    public static MegaMudBbsRead Read(MegaMudIni ini, string name)
    {
        ArgumentNullException.ThrowIfNull(ini);
        string section = ini.HasSection(name) ? name : ini.Sections.FirstOrDefault() ?? name;
        string? Get(string key) => ini.Get(section, key)?.Trim();

        RealmProfile realm = new() { Name = name };
        BbsProfile board = new()
        {
            Name = name,
            Host = Get("TelnetAddr") ?? string.Empty,
            Port = int.TryParse(Get("TelnetPort"), out int port) && port is > 0 and < 65536 ? port : 23,
            Realms = [realm],
        };
        if (Get("LogoffCmd") is { Length: > 0 } exit) realm.GameExitCommand = exit;
        if (Get("RunicName") is { Length: > 0 } runic) realm.RunicCurrencyName = RunicWord(runic);

        List<MenuStep> steps = new();
        for (int i = 0; i < LogonPairs; i++)
        {
            string prompt = Get($"LogonPrompt{i}") ?? string.Empty;
            string reply = Get($"LogonReply{i}") ?? string.Empty;
            if (prompt.Length == 0 || prompt.Equals("--Unused--", StringComparison.OrdinalIgnoreCase)) continue;
            // MegaMUD writes Enter as ^M at the end of a reply; MudPlay presses Enter
            // after every step's reply by itself.
            if (reply.EndsWith("^M", StringComparison.Ordinal)) reply = reply[..^2];
            steps.Add(new MenuStep { WaitForPattern = prompt, Send = reply });
        }
        if (steps.Count > 0) board.LogonSteps = steps;

        List<string> leftBehind = ini.Keys(section)
            .Where(k => !Known.Contains(k, StringComparer.OrdinalIgnoreCase))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new MegaMudBbsRead(board, leftBehind);
    }

    // MegaMUD names the coin ("runic coin"); MudPlay keeps the word the game uses
    // before "coin".
    private static string RunicWord(string raw)
    {
        string word = raw.Trim();
        foreach (string noun in new[] { " coins", " coin" })
            if (word.EndsWith(noun, StringComparison.OrdinalIgnoreCase)) return word[..^noun.Length].Trim();
        return word;
    }
}
