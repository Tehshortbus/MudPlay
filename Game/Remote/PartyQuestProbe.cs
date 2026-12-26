using System.Globalization;
using System.Text.RegularExpressions;
using Avalonia.Threading;
using MudPlay.Game.Quests.Tasks;
using MudPlay.Models.Profile;
using MudPlay.Services;

namespace MudPlay.Game.Remote;

// Asks every joined party member where they stand on a quest, and whether they can take a
// gryphon flight (`@roostcheck`, see QueryRoostAsync): `@quest <flag>` for a quest
// flag (`… Abil: 134 step 7`) or `@quest task` for the task ledger (QuestTaskReport),
// asked of each (PartyBroadcaster.AskParty: said to the room, or telepathed) and answered by their QuestQueryHandler. A party
// run uses it to see that each member has the step the leader just passed before it goes
// on. A member answers only when they grant the asker Query quests; one who doesn't answer,
// or can't read the flag (`Abil: 134 unavailable`), is listed as unanswered.
public sealed partial class PartyQuestProbe : IDisposable
{
    // Each answering member's answer by given name, and the joined members who gave none.
    public sealed record Result<T>(IReadOnlyDictionary<string, T> Answers, IReadOnlyCollection<string> Unanswered)
    {
        public static Result<T> Empty { get; } =
            new(new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase), Array.Empty<string>());
    }

    // What a member's task reply shows under way of the kind asked about; null with none.
    public sealed record TaskAnswer(QuestTaskProgress? Under);

    private interface IPending
    {
        string Asked { get; }
        IReadOnlyCollection<string> Remaining { get; }
        // A reply from the member: true when it answered this query (or settled that it
        // won't, as an unavailable flag does).
        bool Take(string given, string message);
        // Ends the query: the joined members it holds no answer from are unanswered.
        void Complete(IEnumerable<string> joined);
    }

    private sealed class Pending<T>(string asked, Func<string, (bool Answered, bool Has, T Value)> read) : IPending
    {
        private readonly HashSet<string> _remaining = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, T> _answers = new(StringComparer.OrdinalIgnoreCase);
        public readonly TaskCompletionSource<Result<T>> Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public string Asked => asked;
        public IReadOnlyCollection<string> Remaining => _remaining;
        public void Expect(string given) => _remaining.Add(given);

        public bool Take(string given, string message)
        {
            if (!_remaining.Contains(given)) return false;
            (bool answered, bool has, T value) = read(message);
            if (!answered) return false;
            _remaining.Remove(given);
            if (has) _answers[given] = value;
            return true;
        }

        public void Complete(IEnumerable<string> joined) =>
            Tcs.TrySetResult(new Result<T>(new Dictionary<string, T>(_answers, StringComparer.OrdinalIgnoreCase),
                joined.Where(n => !_answers.ContainsKey(n)).ToList()));
    }

    private readonly PartyBroadcaster _broadcaster;
    private readonly ChatRouter _chat;
    private readonly PartyState _party;
    private readonly Action<TimeSpan, Action> _armWindow;
    private readonly LogService? _log;
    private readonly List<IPending> _pending = new();
    private bool _disposed;

    [GeneratedRegex(@"Abil: (\d+) step (\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex StepReply();

    [GeneratedRegex(@"Abil: (\d+) unavailable", RegexOptions.CultureInvariant)]
    private static partial Regex UnavailableReply();

    [GeneratedRegex(@"Roost (\d+): ([^}]+)", RegexOptions.CultureInvariant)]
    private static partial Regex RoostReply();

    public PartyQuestProbe(PartyBroadcaster broadcaster, ChatRouter chat, PartyState party, LogService? log = null)
        : this(broadcaster, chat, party, armWindow: null, log) { }

    // armWindow: schedules the end of a query's reply window (a DispatcherTimer in the client).
    internal PartyQuestProbe(PartyBroadcaster broadcaster, ChatRouter chat, PartyState party,
        Action<TimeSpan, Action>? armWindow, LogService? log)
    {
        _broadcaster = broadcaster ?? throw new ArgumentNullException(nameof(broadcaster));
        _chat = chat ?? throw new ArgumentNullException(nameof(chat));
        _party = party ?? throw new ArgumentNullException(nameof(party));
        _armWindow = armWindow ?? DefaultArmWindow;
        _log = log;
        _chat.EntryClassified += OnChatEntry;
    }

    // For a bug report: what is asked and not yet answered, or null.
    public string? DescribePending() => _pending.Count == 0
        ? null
        : string.Join("; ", _pending.Select(p => $"{p.Asked} waits on {string.Join(", ", p.Remaining)}"));

    // Each member's value of the flag. The window has to cover a member's own read, which
    // their game holds back while a command they just typed is still delayed (the red
    // book's ten seconds).
    public Task<Result<int>> QueryFlagAsync(int flag, TimeSpan window) =>
        Query(string.Create(CultureInfo.InvariantCulture, $"@quest {flag}"), window, message =>
        {
            if (StepReply().Match(message) is { Success: true } step && Number(step.Groups[1].Value) == flag)
                return (true, true, Number(step.Groups[2].Value) ?? 0);
            if (UnavailableReply().Match(message) is { Success: true } none && Number(none.Groups[1].Value) == flag)
                return (true, false, 0);
            return (false, false, 0);
        });

    // Whether each member can take a gryphon flight: their answer to `@roostcheck <mark>
    // <fare>` (RoostCheckHandler), `ok` or what they lack.
    public Task<Result<string>> QueryRoostAsync(int mark, long fareCopper, TimeSpan window) =>
        Query(PartyCheck.Roost, string.Create(CultureInfo.InvariantCulture, $"@roostcheck {mark} {fareCopper}"), window, message =>
            RoostReply().Match(message) is { Success: true } m && Number(m.Groups[1].Value) == mark
                ? (true, true, m.Groups[2].Value.Trim())
                : (false, false, string.Empty));

    // Each member's task of a kind under way, with its counts.
    public Task<Result<TaskAnswer>> QueryTasksAsync(QuestTaskKind kind, TimeSpan window) =>
        Query("@quest task", window, message => QuestTaskReport.TryRead(message, kind, out QuestTaskProgress? under)
            ? (true, true, new TaskAnswer(under))
            : (false, false, new TaskAnswer(null)));

    private Task<Result<T>> Query<T>(string asked, TimeSpan window, Func<string, (bool, bool, T)> read)
        => Query(PartyCheck.Quest, asked, window, read);

    private Task<Result<T>> Query<T>(PartyCheck check, string asked, TimeSpan window, Func<string, (bool, bool, T)> read)
    {
        if (_disposed) return Task.FromResult(Result<T>.Empty);
        Pending<T> pending = new(asked, read);
        foreach (string member in Joined()) pending.Expect(member);
        if (pending.Remaining.Count == 0) return Task.FromResult(Result<T>.Empty);
        _pending.Add(pending);
        _broadcaster.AskParty(check, asked, skipInvited: true);
        _armWindow(window, () => Complete(pending));
        return pending.Tcs.Task;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _chat.EntryClassified -= OnChatEntry;
        foreach (IPending p in _pending.ToArray()) p.Complete(Array.Empty<string>());
        _pending.Clear();
    }

    private void OnChatEntry(ChatLogEntry entry)
    {
        // A telepath, or a directed say: a check said to the room is answered `Bob says (to
        // you) "{…}"` (PartyBroadcaster.AskParty).
        bool directedSay = entry.Channel == ChatChannel.Local && entry.DirectedTo is not null;
        if (_pending.Count == 0 || (entry.Channel != ChatChannel.TelepathIncoming && !directedSay)) return;
        if (string.IsNullOrEmpty(entry.Speaker) || string.IsNullOrEmpty(entry.Message)) return;
        string given = GivenName(entry.Speaker);
        foreach (IPending p in _pending.ToArray())
        {
            if (!p.Take(given, entry.Message)) continue;
            if (UnavailableReply().IsMatch(entry.Message))
                _log?.Info("QuestRun", $"{given} can't read the quest flag: they answered `{p.Asked}` with it unavailable.");
            if (p.Remaining.Count == 0) Complete(p);
        }
    }

    private void Complete(IPending p)
    {
        if (_pending.Remove(p)) p.Complete(Joined());
    }

    private IEnumerable<string> Joined() => _party.Members
        .Where(m => !m.IsSelf && !m.IsInvited && !string.IsNullOrEmpty(m.Name))
        .Select(m => GivenName(m.Name));

    private static int? Number(string digits) =>
        int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : null;

    private static void DefaultArmWindow(TimeSpan window, Action onElapsed)
    {
        DispatcherTimer timer = new(DispatcherPriority.Background) { Interval = window };
        timer.Tick += (_, _) => { timer.Stop(); onElapsed(); };
        timer.Start();
    }

    // The party classes each keep this one-liner: a member is telepathed and answers by the
    // given name alone.
    private static string GivenName(string name)
    {
        int space = name.IndexOf(' ');
        return space >= 0 ? name[..space] : name;
    }
}
