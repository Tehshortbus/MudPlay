using MudPlay.Game.Map;
using MudPlay.Models.Profile;

namespace MudPlay.Services;

// The avoided-room sets behind the Navigation window's chips, shared by every character
// (user, 2026-12-04): a name, and its rooms or the area whose ways in it avoids. A client
// starts with the built-in sets (AvoidRoomSet.BuiltIns), which the player may change or
// delete like their own; RestoreBuiltIns puts back the ones deleted. Applying a set avoids
// its rooms for the character on, as any avoided room is.
public sealed class AvoidRoomSetStore
{
    private sealed record SavedSet(string Name, List<RoomRef>? Rooms, string? Area);

    private readonly string _path;
    private readonly LogService? _log;
    private List<AvoidRoomSet>? _sets;

    public AvoidRoomSetStore(string? path = null, LogService? log = null)
    {
        _path = path ?? AppPaths.AvoidRoomSetsFile;
        _log = log;
    }

    public event Action? Changed;

    public IReadOnlyList<AvoidRoomSet> Sets => _sets ??= Load();

    // Saves a set: a new one, or the one named replacing (renamed when the names differ).
    // Null when saved, else why not.
    public string? Save(AvoidRoomSet set, string? replacing = null)
    {
        ArgumentNullException.ThrowIfNull(set);
        string name = set.Name?.Trim() ?? string.Empty;
        if (name.Length == 0) return "a set needs a name";
        List<RoomKey> rooms = set.Rooms.Distinct().ToList();
        if (set.Area is null && rooms.Count == 0) return "a set needs at least one room";
        if (Sets.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
                && (replacing is null || !s.Name.Equals(replacing, StringComparison.OrdinalIgnoreCase))) is { } taken)
            return $"a set named \"{taken.Name}\" already exists";
        AvoidRoomSet saved = set with { Name = name, Rooms = rooms };
        List<AvoidRoomSet> sets = Sets.ToList();
        int at = replacing is null ? -1 : sets.FindIndex(s => s.Name.Equals(replacing, StringComparison.OrdinalIgnoreCase));
        if (at >= 0) sets[at] = saved;
        else sets.Add(saved);
        Write(sets);
        _log?.Info("Navigation", $"Avoided-room set \"{name}\" saved"
            + (set.Area is { } area ? $" (every way into the {area})" : $" with {rooms.Count} room(s)")
            + (replacing is not null && !replacing.Equals(name, StringComparison.OrdinalIgnoreCase) ? $", renamed from \"{replacing}\"" : "") + ".");
        return null;
    }

    public void Delete(string name)
    {
        List<AvoidRoomSet> sets = Sets.Where(s => !s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
        if (sets.Count == Sets.Count) return;
        Write(sets);
        _log?.Info("Navigation", $"Avoided-room set \"{name}\" deleted.");
    }

    // Puts back each built-in set no set is named for; how many came back.
    public int RestoreBuiltIns()
    {
        List<AvoidRoomSet> missing = AvoidRoomSet.BuiltIns
            .Where(b => !Sets.Any(s => s.Name.Equals(b.Name, StringComparison.OrdinalIgnoreCase))).ToList();
        if (missing.Count == 0) return 0;
        Write(Sets.Concat(missing).ToList());
        _log?.Info("Navigation", $"Built-in avoided-room sets put back: {string.Join(", ", missing.Select(s => s.Name))}.");
        return missing.Count;
    }

    // With no file yet the built-in sets; a file holds every set kept, built-in or not.
    private List<AvoidRoomSet> Load()
    {
        try
        {
            List<SavedSet>? saved = JsonStore.Load<List<SavedSet>>(_path);
            if (saved is null) return AvoidRoomSet.BuiltIns.ToList();
            return saved.Where(s => !string.IsNullOrWhiteSpace(s.Name))
                .Select(s => new AvoidRoomSet(s.Name.Trim(), (s.Rooms ?? new()).Where(r => r.Map > 0 && r.Room > 0)
                    .Select(r => new RoomKey(r.Map, r.Room)).Distinct().ToList(), string.IsNullOrWhiteSpace(s.Area) ? null : s.Area.Trim()))
                .ToList();
        }
        catch (InvalidDataException ex)
        {
            // A hand-broken file loses the sets for this session, not the window.
            _log?.Warn("Navigation", $"Avoided-room sets not read: {ex.Message}");
            return new List<AvoidRoomSet>();
        }
    }

    private void Write(List<AvoidRoomSet> sets)
    {
        _sets = sets;
        JsonStore.Save(_path, sets.Select(s => new SavedSet(s.Name, s.Rooms.Select(r => new RoomRef(r.Map, r.Room)).ToList(), s.Area)).ToList());
        Changed?.Invoke();
    }
}
