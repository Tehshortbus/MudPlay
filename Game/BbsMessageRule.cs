using MudPlay.Models.Settings;

namespace MudPlay.Game;

// A kind of message the BBS host prints into the game session on its own (a sysop
// broadcast, a shutdown or time-limit warning, a page), picked out of the game's
// output for the conversation window. The host's message spans several rows, so a
// rule names the text that starts it and how many rows it runs to. The built-in
// texts are the Galacticomm host's stock wording, which a sysop can edit, so each
// board can set its own (BbsProfile).
public sealed record BbsMessageRule(string Kind, string Text, int Lines, bool EndsOnBang = false)
{
    public const int MaxLines = 6;

    public static readonly BbsMessageRule SysopBroadcast = new("sysop broadcast", "From Sysop:", 2);
    public static readonly BbsMessageRule ShutdownWarning = new("shutdown warning", "BBS will be shutting", 3);
    public static readonly BbsMessageRule TimeLimit = new("time limit", "all out of time", 2);
    // A page with no text ends its one row on "!"; one with text ends it on ":" and
    // carries the text on the next.
    public static readonly BbsMessageRule Page = new("page", "is paging you from", 2, EndsOnBang: true);

    public static IReadOnlyList<BbsMessageRule> For(BbsProfile? bbs) =>
    [
        Pick(SysopBroadcast, bbs?.SysopBroadcastText, bbs?.SysopBroadcastLines),
        Pick(ShutdownWarning, bbs?.ShutdownWarningText, bbs?.ShutdownWarningLines),
        Pick(TimeLimit, bbs?.TimeLimitText, bbs?.TimeLimitLines),
        Pick(Page, bbs?.PageText, bbs?.PageLines),
    ];

    private static BbsMessageRule Pick(BbsMessageRule builtIn, string? text, int? lines) => builtIn with
    {
        Text = string.IsNullOrWhiteSpace(text) ? builtIn.Text : text.Trim(),
        Lines = lines is { } n ? Math.Clamp(n, 1, MaxLines) : builtIn.Lines,
    };
}
