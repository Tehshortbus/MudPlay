using System.Text.RegularExpressions;

namespace MudPlay.Game.Recovery;

// The `collect` command's lines on a realm with lootboxes (GAME_MECHANICS "Personal
// boss spawns, marks and lootboxes"). A lootbox is emptied like a corpse: a first line,
// the coin and item lines (`You picked up …` / `You took …`, read by the cash and
// inventory engines), then one of two ending lines.
public static partial class LootboxLines
{
    public enum Outcome { None, Begun, Collected, Remains, Refused, Failed }

    // What a line says about a collect, and the box owner it names (empty when none).
    public static Outcome Read(string line, out string owner)
    {
        string t = line.Trim();
        owner = string.Empty;
        foreach ((Regex rx, Outcome outcome) in Forms)
        {
            Match m = rx.Match(t);
            if (!m.Success) continue;
            owner = m.Groups["name"].Success ? m.Groups["name"].Value : string.Empty;
            return outcome;
        }
        return Outcome.None;
    }

    // Every line of a collect or a lootbox's life, so the message-candidate queue never
    // stages one: the ones Read knows, the one-item forms, others collecting, the
    // discard and password lines, and a box crumbling.
    public static bool IsKnown(string line)
    {
        string t = line.Trim();
        return Read(t, out _) != Outcome.None || Other().IsMatch(t);
    }

    // The text with every lootbox password masked, for whatever keeps what was sent or
    // seen: `collect … lootbox for <name> <password>` and `set lootboxpw <password>`,
    // typed or quoted. CorpseRecoveryLines.Redact runs it beside the corpse password.
    public static string Redact(string text)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOf("lootbox", StringComparison.OrdinalIgnoreCase) < 0) return text;
        text = EmbeddedCollect().Replace(text, m => m.Groups["lead"].Value + Services.BugReportScrub.Mask);
        return EmbeddedSetPassword().Replace(text, m => m.Groups["lead"].Value + Services.BugReportScrub.Mask);
    }

    // The command with its password left off, for the Up-arrow recall: a mask sent
    // back would be taken as the password. Null when it carries none.
    public static string? WithoutPassword(string command)
    {
        if (command.IndexOf('\n') >= 0) return null;
        Match m = CollectWithPassword().Match(command);
        if (!m.Success) m = SetPassword().Match(command);
        return m.Success ? m.Groups["form"].Value.TrimEnd() : null;
    }

    private static readonly (Regex, Outcome)[] Forms =
    [
        (Begun(), Outcome.Begun),
        (Collected(), Outcome.Collected),
        (Remains(), Outcome.Remains),
        (Refused(), Outcome.Refused),
        (Failed(), Outcome.Failed),
    ];

    [GeneratedRegex(@"^You begin to unpack the lootbox for (?<name>.+?)\.\.\.$", RegexOptions.CultureInvariant)]
    private static partial Regex Begun();

    [GeneratedRegex(@"^You have collected the lootbox for (?<name>.+?)\.$", RegexOptions.CultureInvariant)]
    private static partial Regex Collected();

    [GeneratedRegex(@"^The lootbox for (?<name>.+?) remains\.$", RegexOptions.CultureInvariant)]
    private static partial Regex Remains();

    [GeneratedRegex(@"^You may not collect the lootbox for (?<name>.+?)\.$", RegexOptions.CultureInvariant)]
    private static partial Regex Refused();

    // No box named, none here that matches (the typed text without its last word, which
    // was tried as a password: `You do not see lootbox for here.`), a password lockout,
    // and the stock line at 0 HP or below.
    [GeneratedRegex(@"^(?:Syntax: Collect \[|You do not see lootbox for(?: .+)? here\.$|Too many wrong passwords\. Try again in \d+ minutes?\.$|You may not do that while you are mortally wounded!$)", RegexOptions.CultureInvariant)]
    private static partial Regex Failed();

    [GeneratedRegex(@"^(?:You took .+ from the lootbox for .+\.|You took \d+ .+ from the lootbox for .+\.|There is no .+ in the lootbox for .+\.|You take no .+\.|You cannot carry that much weight!|You discard .+\.|\S+ begins to unpack the lootbox for .+\.\.\.|The lootbox for .+ crumbles to dust, (?:its contents lost forever|spilling its contents onto the ground!?)\.?|An unseen force prevents you from grabbing (?:an item|\d+ items)!)$", RegexOptions.CultureInvariant)]
    private static partial Regex Other();

    [GeneratedRegex(@"^(?<form>\s*coll(?:ect)?\s+(?:.+?\s+from\s+)?lootbox\s+for\s+\S+\s+)(?<password>\S+)\s*$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex CollectWithPassword();

    [GeneratedRegex(@"^(?<form>\s*set\s+lootboxpw\s+)(?!off\s*$)(?<password>\S+)\s*$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex SetPassword();

    // The password runs to the next space, separator or quote.
    [GeneratedRegex(@"(?<lead>\bcoll(?:ect)?[ \t]+(?:[^\n;|`]*?[ \t]+from[ \t]+)?lootbox[ \t]+for[ \t]+[^\s'"";|`]+[ \t]+)(?!\[redacted\])[^\s;|`'""]+", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex EmbeddedCollect();

    [GeneratedRegex(@"(?<lead>\bset[ \t]+lootboxpw[ \t]+)(?!off\b)(?!\[redacted\])[^\s;|`'""]+", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex EmbeddedSetPassword();
}
