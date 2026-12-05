using MudPlay.Game.Map;
using MudPlay.Models.Profile;

namespace MudPlay.Services;

// The avoided-room sets the player saves from the Navigation window's Avoid / stash
// rooms chips: a name and its rooms, shared by every character (user, 2026-12-04),
// kept beside the built-in ones (AvoidRoomSet.BuiltIns). Applying one avoids its rooms
// for the character on, as any avoided room is.
public sealed class AvoidRoomSetStore
{
    private sealed record SavedSet(string Name, List<RoomRef> Rooms);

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

    // Adds a set, or replaces the one of the same name; null when saved, else why not.
    public string? Save(string name, IEnumerable<RoomKey> rooms)
    {
        ArgumentNullException.ThrowIfNull(rooms);
        string trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length == 0) return "a set needs a name";
        if (AvoidRoomSet.BuiltIns.FirstOrDefault(b => b.Name.Equals(trimmed, StringComparison.OrdinalIgnoreCase)) is { } builtIn)
            return $"\"{builtIn.Name}\" is a built-in set's name";
        List<RoomKey> keys = rooms.Distinct().ToList();
        if (keys.Count == 0) return "a set needs at least one room";
        List<AvoidRoomSet> sets = Sets.Where(s => !s.Name.Equals(trimmed, StringComparison.OrdinalIgnoreCase)).ToList();
        sets.Add(new AvoidRoomSet(trimmed, keys));
        Write(sets);
        _log?.Info("Navigation", $"Avoided-room set \"{trimmed}\" saved with {keys.Count} room(s).");
        return null;
    }

    public void Delete(string name)
    {
        List<AvoidRoomSet> sets = Sets.Where(s => !s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
        if (sets.Count == Sets.Count) return;
        Write(sets);
        _log?.Info("Navigation", $"Avoided-room set \"{name}\" deleted.");
    }

    private List<AvoidRoomSet> Load()
    {
        try
        {
            List<SavedSet>? saved = JsonStore.Load<List<SavedSet>>(_path);
            return saved?.Where(s => !string.IsNullOrWhiteSpace(s.Name))
                .Select(s => new AvoidRoomSet(s.Name.Trim(), (s.Rooms ?? new()).Where(r => r.Map > 0 && r.Room > 0)
                    .Select(r => new RoomKey(r.Map, r.Room)).Distinct().ToList()))
                .ToList() ?? new List<AvoidRoomSet>();
        }
        catch (InvalidDataException ex)
        {
            // A hand-broken file loses the player's sets for this session, not the window.
            _log?.Warn("Navigation", $"Avoided-room sets not read: {ex.Message}");
            return new List<AvoidRoomSet>();
        }
    }

    private void Write(List<AvoidRoomSet> sets)
    {
        _sets = sets;
        JsonStore.Save(_path, sets.Select(s => new SavedSet(s.Name, s.Rooms.Select(r => new RoomRef(r.Map, r.Room)).ToList())).ToList());
        Changed?.Invoke();
    }
}
