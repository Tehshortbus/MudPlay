namespace MudPlay.Game;

// The BBS host's own messages (BbsMessageRule), raised as Server entries. A message
// is gathered from the row its text is on through the rows after it, up to the rule's
// count; a blank row, the prompt or the end of the server's read closes it early,
// since the host writes the whole message in one go.
public sealed partial class ChatRouter
{
    public Func<IReadOnlyList<BbsMessageRule>>? BbsMessageRules { get; set; }

    // Whether the line just read belonged to one of these messages, for the
    // unrecognized-line watcher, which reads each line after this router.
    public bool LastLineWasBbsMessage { get; private set; }

    private BbsMessageRule? _bbsRule;
    private readonly List<string> _bbsRows = new();
    private DateTimeOffset _bbsAt;

    private void TryBbsMessage(Terminal.LineExtractor.EmittedLine line)
    {
        LastLineWasBbsMessage = false;
        string text = line.Text.Trim();
        if (_bbsRule is { } open)
        {
            if (line.IsPromptLine || text.Length == 0)
            {
                FlushBbsMessage();
            }
            else
            {
                _bbsRows.Add(text);
                LastLineWasBbsMessage = true;
                if (_bbsRows.Count >= open.Lines) FlushBbsMessage();
                return;
            }
        }
        if (line.IsPromptLine || text.Length == 0 || BbsMessageRules is null) return;
        foreach (BbsMessageRule rule in BbsMessageRules())
        {
            if (!text.Contains(rule.Text, StringComparison.OrdinalIgnoreCase)) continue;
            _bbsRule = rule;
            _bbsAt = line.Timestamp;
            _bbsRows.Add(text);
            LastLineWasBbsMessage = true;
            if (_bbsRows.Count >= rule.Lines || rule.EndsOnBang && text.EndsWith('!')) FlushBbsMessage();
            return;
        }
    }

    private void FlushBbsMessage()
    {
        if (_bbsRule is not { } rule) return;
        string raw = string.Join("\n", _bbsRows);
        string message = string.Join(' ', string.Join(' ', _bbsRows).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        _bbsRule = null;
        _bbsRows.Clear();
        _log?.Info("ChatRouter", $"BBS {rule.Kind}: '{message}'");
        Raise(new ChatLogEntry(_bbsAt, ChatChannel.Server, null, message, raw));
    }
}
