using MudPlay.Models.Profile;
using MudPlay.Services;

namespace MudPlay.Game.Combat;

// The monsters this character is boss-marked for on a Paradigm realm with personal boss
// spawns (GAME_MECHANICS "Personal boss spawns, marks and lootboxes"). A marked monster
// can't be fought by this character and doesn't attack them, so combat and the walker
// gate leave it out. A mark is learned three ways: the mark line at the kill and the
// refusal line both give its time left; the room display's ` (Petrified)` tag gives
// none. Nothing is printed when a mark ends: the next display shows the monster
// untagged, which clears it. Kept on the character's profile by species name, since a
// mark runs for days and counts down offline.
public sealed class BossMarks
{
    public const string LogCategory = "BossMarks";

    private readonly ProfileService _profile;
    private readonly Func<string, string> _species;
    private readonly Func<DateTimeOffset> _now;
    private readonly LogService? _log;

    public event Action? Changed;

    // species: the monster's species name for a name as a line prints it, prefix and
    // all (the room classifier's resolved name).
    public BossMarks(ProfileService profile, Func<string, string> species,
        Func<DateTimeOffset>? now = null, LogService? log = null)
    {
        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        _species = species ?? throw new ArgumentNullException(nameof(species));
        _now = now ?? (() => DateTimeOffset.UtcNow);
        _log = log;
    }

    public bool IsMarked(string speciesName) =>
        _profile.Current?.BossMarks is { Count: > 0 } marks
        && marks.TryGetValue(KeyOf(speciesName), out BossMark? mark)
        && Running(mark);

    // The time a running mark has left, when a line gave it.
    public TimeSpan? Left(string speciesName) =>
        _profile.Current?.BossMarks is { } marks && marks.TryGetValue(KeyOf(speciesName), out BossMark? mark)
        && Running(mark) && mark.Until is { } until ? until - _now() : null;

    // A mark line or a refusal: the monster as the line names it, and its time left.
    public void Mark(string monster, TimeSpan left, string why)
    {
        if (_profile.Current is not { } prof) return;
        string key = KeyOf(_species(monster));
        DateTimeOffset until = _now() + left;
        prof.BossMarks ??= new Dictionary<string, BossMark>();
        if (prof.BossMarks.TryGetValue(key, out BossMark? had) && had.Until is { } was
            && Math.Abs((was - until).TotalMinutes) < 1)
            return;
        prof.BossMarks[key] = new BossMark(until, _now());
        Prune(prof.BossMarks);
        _profile.Save();
        _log?.Info(LogCategory, $"marked for '{key}' for {BossSpawnLines.Describe(left)} ({why}): it isn't fought until then");
        Changed?.Invoke();
    }

    // A `spawns` listing names every mark the character holds: those are set to the
    // time it gives, and a mark it leaves out has ended.
    public void ReplaceAll(IReadOnlyList<(string Monster, TimeSpan Left)> listed)
    {
        ArgumentNullException.ThrowIfNull(listed);
        if (_profile.Current is not { } prof) return;
        Dictionary<string, BossMark> marks = new();
        foreach ((string monster, TimeSpan left) in listed)
            marks[KeyOf(_species(monster))] = new BossMark(_now() + left, _now());
        List<string> ended = (prof.BossMarks ?? new Dictionary<string, BossMark>()).Keys
            .Where(k => !marks.ContainsKey(k)).ToList();
        prof.BossMarks = marks;
        _profile.Save();
        _log?.Info(LogCategory, $"`spawns` listed {marks.Count} mark(s)"
            + (ended.Count > 0 ? $"; ended: {string.Join(", ", ended)}" : ""));
        Changed?.Invoke();
    }

    // A text room display: a monster tagged (Petrified) is marked, one shown untagged
    // is not, whatever was held for it.
    public void NoteRoster(IEnumerable<RoomEntity> entities)
    {
        if (_profile.Current is not { } prof) return;
        bool changed = false;
        foreach (RoomEntity e in entities)
        {
            if (e.Kind != EntityKind.Monster) continue;
            string key = KeyOf(e.ResolvedName);
            bool held = prof.BossMarks?.TryGetValue(key, out BossMark? mark) == true && Running(mark!);
            if (e.Petrified && !held)
            {
                prof.BossMarks ??= new Dictionary<string, BossMark>();
                prof.BossMarks[key] = new BossMark(null, _now());
                _log?.Info(LogCategory, $"'{e.RawName}' shows (Petrified): marked for '{key}', time left unknown");
                changed = true;
            }
            else if (!e.Petrified && held)
            {
                prof.BossMarks!.Remove(key);
                _log?.Info(LogCategory, $"'{e.RawName}' shows without (Petrified): the mark for '{key}' has ended");
                changed = true;
            }
        }
        if (!changed) return;
        Prune(prof.BossMarks!);
        _profile.Save();
        Changed?.Invoke();
    }

    // Every running mark by species key (KeyOf), with its time left when a line gave
    // it, or null when only a (Petrified) tag told us.
    public IReadOnlyList<(string Key, TimeSpan? Left)> Running() =>
        _profile.Current?.BossMarks is { Count: > 0 } marks
            ? marks.Where(m => Running(m.Value))
                .Select(m => (m.Key, m.Value.Until is { } until ? until - _now() : (TimeSpan?)null))
                .ToList()
            : [];

    // For the bug report: every running mark and its time left.
    public string Describe()
    {
        List<string> running = Running()
            .Select(m => m.Left is { } left
                ? $"{m.Key} {BossSpawnLines.Describe(left)} left"
                : $"{m.Key} (Petrified, time left unknown)")
            .ToList();
        return running.Count == 0 ? "none" : string.Join("; ", running);
    }

    private bool Running(BossMark mark) => mark.Until is not { } until || until > _now();

    private void Prune(Dictionary<string, BossMark> marks)
    {
        foreach (string gone in marks.Where(m => !Running(m.Value)).Select(m => m.Key).ToList())
            marks.Remove(gone);
    }

    public static string KeyOf(string species) => species.Trim().ToLowerInvariant();
}
