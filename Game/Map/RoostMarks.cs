using System.Threading;
using System.Threading.Tasks;
using MudPlay.Game.Quests;
using MudPlay.Models.Profile;
using MudPlay.Services;

namespace MudPlay.Game.Map;

// The roost marks this character holds, kept on their profile (GAME_MECHANICS "Gryphon
// roost flights"). A mark is the ability standing on a roost grants for good; a
// gryphon flies a character only to a roost whose mark they hold, so the route search
// asks here (through AppServices.KnownAbilityValue) before it plans a flight.
//
// Learned, best first: the server's own list of the character's abilities, while it
// is held; an `abil` read of the marks not yet known held, at login when that list
// hasn't come; an `abil` the user types; and standing in a roost, whose room grants
// its mark. Each read is kept with where and when it came from, so a mark known held
// stays known on a link with no ability list.
public sealed class RoostMarks
{
    public const string LogCategory = "RoostMarks";

    private readonly ProfileService _profile;
    private readonly Func<IReadOnlyCollection<int>> _marks;
    private readonly Func<RoomKey, int?> _markAt;
    private readonly Func<int, int?> _serverGranted;
    private readonly Func<DateTimeOffset> _now;
    private readonly LogService? _log;

    public event Action? Changed;

    // marks: every mark a flight in the active set asks for; markAt: the mark a roost
    // grants (RoomGraphManager.RoostMarkAt); serverGranted: the server list's value of
    // an ability, null while no list is held.
    public RoostMarks(ProfileService profile, Func<IReadOnlyCollection<int>> marks, Func<RoomKey, int?> markAt,
        Func<int, int?> serverGranted, Func<DateTimeOffset>? now = null, LogService? log = null)
    {
        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        _marks = marks ?? throw new ArgumentNullException(nameof(marks));
        _markAt = markAt ?? throw new ArgumentNullException(nameof(markAt));
        _serverGranted = serverGranted ?? throw new ArgumentNullException(nameof(serverGranted));
        _now = now ?? (static () => DateTimeOffset.UtcNow);
        _log = log;
    }

    // The value kept for a mark, or null for an ability that is no roost's mark or one
    // never read.
    public int? ValueOf(int mark) =>
        _marks().Contains(mark) && _profile.Current?.RoostMarks is { } kept && kept.TryGetValue(mark, out RoostMarkReading? r)
            ? r.Value
            : null;

    // Values read off the game; only the roost marks among them are kept.
    public void Record(IReadOnlyDictionary<int, int> values, string source)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (_profile.Current is not { } prof) return;
        IReadOnlyCollection<int> marks = _marks();
        if (marks.Count == 0) return;

        List<string> changed = new();
        foreach ((int ability, int value) in values)
        {
            if (!marks.Contains(ability)) continue;
            prof.RoostMarks ??= new Dictionary<int, RoostMarkReading>();
            bool same = prof.RoostMarks.TryGetValue(ability, out RoostMarkReading? had) && had.Value == value;
            prof.RoostMarks[ability] = new RoostMarkReading(value, source, _now());
            if (!same) changed.Add($"{ability}={value}");
        }
        if (changed.Count == 0) return;
        _profile.Save();
        _log?.Info(LogCategory, $"roost marks from {source}: {string.Join(", ", changed)}");
        Changed?.Invoke();
    }

    // Standing in a roost grants its mark.
    public void NoteStoodIn(RoomKey room)
    {
        if (_markAt(room) is not int mark || ValueOf(mark) is >= 1) return;
        Record(new Dictionary<int, int> { [mark] = 1 }, $"standing in {room}");
    }

    // The server's list of the character's abilities came: every mark it gives is kept.
    public void TakeServerList()
    {
        Dictionary<int, int> values = new();
        foreach (int mark in _marks())
            if (_serverGranted(mark) is int value) values[mark] = value;
        if (values.Count > 0) Record(values, "GMCP");
    }

    // The marks a read has to ask about: those not known held. A mark once held is held
    // for good, so a character who has flown everywhere is asked nothing.
    public IReadOnlyList<int> NotKnownHeld() =>
        _marks().Where(m => ValueOf(m) is not >= 1).Order().ToList();

    // At login: the server's list when it is held, else an `abil` read of each mark not
    // known held. A mark the game leaves out of its answer stays unknown.
    public async Task ReadAtLoginAsync(QuestFlagProbe probe, bool serverListHeld, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(probe);
        if (_marks().Count == 0 || _profile.Current is null) return;
        if (serverListHeld)
        {
            TakeServerList();
            return;
        }
        IReadOnlyList<int> ask = NotKnownHeld();
        if (ask.Count == 0) return;
        _log?.Info(LogCategory, $"reading {ask.Count} roost mark(s) not known held with `abil`");
        IReadOnlyDictionary<int, int> read = await probe.ReadParadigmAsync(ask, ct).ConfigureAwait(true);
        Record(read, "abil at login");
        int unanswered = ask.Count(m => !read.ContainsKey(m));
        if (unanswered > 0)
            _log?.Info(LogCategory, $"{unanswered} roost mark(s) got no `abil` answer; they stay unknown and their flights unplanned");
    }

    // For a bug report: each mark kept, its value, and where and when it was read.
    public string Describe()
    {
        IReadOnlyCollection<int> marks = _marks();
        if (marks.Count == 0) return "(no roosts in this game data)";
        Dictionary<int, RoostMarkReading>? kept = _profile.Current?.RoostMarks;
        IEnumerable<string> rows = marks.Order().Select(m => kept is not null && kept.TryGetValue(m, out RoostMarkReading? r)
            ? $"{m}={r.Value} ({r.Source}, {r.ReadUtc:yyyy-MM-dd HH:mm}Z)"
            : $"{m}=unknown");
        return string.Join("; ", rows);
    }
}
