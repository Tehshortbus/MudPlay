using System.Text.Json.Nodes;
using MudPlay.Services;

namespace MudPlay.Game.Map;

// Rooms the game data leaves out, found in play and kept in the set's
// discovered_rooms.json (DiscoveredRecordStore). A room display no room of the data
// could have shown is a miss. The game is asked at once where the character is
// (`rm` on Paradigm, `sys st` with sysop powers), and its answer settles it:
//   * a room the data lacks: the room is new, saved under the game's own number;
//   * a room the data has, and it fits the display: nothing was missing;
//   * a room the data has, shown with another name or an exit it lacks: the user
//     is asked to update the room to what the game shows or ignore it for now
//     (user, 2026-12-19). Ignored, it is asked again the next time it differs.
// A character that can't ask the game is given a number of the client's own, in
// the map of the room it walked in from, clear of every room there; only a room
// entered by a step from a room the tracker was sure of, by an exit the data
// doesn't have, is taken as new that way, so a misread display isn't saved.
// Exits are recorded only as they are walked: one the display lists leads to
// DiscoveredRecordStore.UnknownRoom until it is.
public sealed class RoomDiscoverer
{
    private const string LogSource = DiscoveredRecordStore.LogCategory;

    private readonly DiscoveredRecordStore _store;
    private readonly RoomGraphManager _graph;
    private readonly RoomTracker _tracker;
    private readonly GameDataCache _cache;
    private readonly Func<bool> _enabled;
    private readonly Func<bool> _ensureSet;
    private readonly Func<bool> _canLocate;
    private readonly Func<string, bool> _requestLocate;
    private readonly Func<string, string, Task<bool>> _askUpdate;
    private readonly Action<string> _notice;
    private readonly LogService? _log;

    // The display that fit no room, and where it was walked into from; null once a
    // display fits one.
    private Miss? _miss;
    private (Room From, Direction Dir)? _step;
    private readonly HashSet<RoomKey> _asking = new();

    public RoomDiscoverer(
        DiscoveredRecordStore store,
        RoomGraphManager graph,
        RoomTracker tracker,
        GameDataCache cache,
        Func<bool> enabled,
        Func<bool> ensureSet,
        Func<bool> canLocate,
        Func<string, bool> requestLocate,
        Func<string, string, Task<bool>> askUpdate,
        Action<string> notice,
        LogService? log = null)
    {
        _store = store;
        _graph = graph;
        _tracker = tracker;
        _cache = cache;
        _enabled = enabled;
        _ensureSet = ensureSet;
        _canLocate = canLocate;
        _requestLocate = requestLocate;
        _askUpdate = askUpdate;
        _notice = notice;
        _log = log;
    }

    // The display that fit no room, as the bug report shows it.
    public string? PendingMiss => _miss is { } m ? $"'{m.Display.Name}' {ExitsText(m.Display.Exits)}" : null;

    // A room display, before the tracker reads it.
    public void NoteDisplay(RoomObservation display)
    {
        _step = null;
        // A `look <dir>` peek, or a room a cast-on-walk exit only passes through, isn't
        // the room we stand in: it says nothing of a miss either way, and the game
        // asked where we are would name another room.
        if (_tracker.IsPeekSuppressed()) return;
        if (!_enabled() || string.IsNullOrWhiteSpace(display.Name))
        {
            _miss = null;
            return;
        }
        Room? from = _tracker.State.Confidence is RoomConfidence.Confirmed or RoomConfidence.Pending
            ? _tracker.State.CurrentRoom : null;
        Direction? dir = _tracker.NextAnsweredMove?.Cardinal;
        if (from is not null && dir is { } d) _step = (from, d);

        if (_graph.FindCandidates(display.Name, display.Exits).Count > 0
            || _graph.FindByNameCoveringExits(display.Name, display.Exits).Count > 0
            || LeadsIntoUnnamed(from, dir))
        {
            _miss = null;
            return;
        }
        _miss = new Miss(display, from, dir);
        _log?.Info(LogSource, $"'{display.Name}' {ExitsText(display.Exits)} fits no room of the game data"
            + (from is not null && dir is { } step ? $" (walked {step} from {from.Key})" : ""));
    }

    // After the tracker has read the display: link a step out of a discovered room
    // into where it led, and for a miss, ask the game where we are or, when it can't
    // be asked, give the room a number of our own.
    public void AfterDisplayRead()
    {
        if (_step is { } step && _miss is null) LinkStep(step.From, step.Dir);
        _step = null;
        if (_miss is not { Asked: false } miss) return;
        miss.Asked = true;

        if (_canLocate())
        {
            // Asked even with a move unconfirmed (a display that fits nothing leaves the
            // tracker waiting on it): the game answers in the order it was sent, so the
            // answer comes after every display before it, and names the room of the last
            // one, which is the miss held then. A locate already on its way answers
            // through TakeMissingRoom and NoteLocated all the same.
            _requestLocate("a room the game data lacks");
            return;
        }
        if (!PlaceholderAllowed(miss) || !_ensureSet()) return;
        int map = miss.From?.Key.Map ?? 1;
        RoomKey key = _store.NextPlaceholderRoom(map, k => _graph.GetRoom(k) is not null);
        if (AddRoom(key, miss, numbered: false)) _tracker.SetLocated(key, reason: "discovered room");
    }

    // The game reports a room the active data lacks. True when it was put into the
    // graph, as the room of the display that fit nothing.
    public bool TakeMissingRoom(RoomKey key)
    {
        if (_graph.GetRoom(key) is not null || _miss is not { } miss || !_enabled() || !_ensureSet()) return false;
        return AddRoom(key, miss, numbered: true);
    }

    // The game reported where we are, and the tracker is located there.
    public void NoteLocated(RoomKey key)
    {
        if (_miss is not { } miss || _graph.GetRoom(key) is not { } room) return;
        _miss = null;
        if (Fits(room, miss.Display))
        {
            _log?.Info(LogSource, $"the game puts us in {key} '{room.Name}', which the data has as shown: "
                + "the room wasn't missing");
            return;
        }
        if (!_asking.Add(key)) return;
        _ = AskUpdateAsync(room, miss.Display);
    }

    private async Task AskUpdateAsync(Room room, RoomObservation shown)
    {
        string body = $"The game puts you in room {room.Key}.\n\n"
            + $"The game data has it as '{room.Name}', exits {ExitsText(room.Exits.Keys)}.\n"
            + $"The game shows '{shown.Name}', exits {ExitsText(shown.Exits)}.\n\n"
            + "Update saves what the game shows for this room with the rooms discovered in play. "
            + "Ignore leaves it as it is; you'll be asked again the next time it differs.";
        _log?.Info(LogSource, $"{room.Key} differs from the game data ('{room.Name}' {ExitsText(room.Exits.Keys)} "
            + $"vs shown '{shown.Name}' {ExitsText(shown.Exits)}); asking the user");
        try
        {
            if (await _askUpdate("Room differs from the game data", body))
                Correct(room, shown);
            else
                _log?.Info(LogSource, $"{room.Key}: the user left the game data as it is, for now");
        }
        catch (Exception ex)
        {
            _log?.Warn(LogSource, $"{room.Key}: asking whether to update it failed: {ex.Message}");
        }
        finally
        {
            _asking.Remove(room.Key);
        }
    }

    // The room as the game shows it: its name, and the exits shown that the data
    // lacks. An exit the data has that wasn't shown stays, since a closed door or an
    // unsearched passage leaves one off the exits line.
    private void Correct(Room room, RoomObservation shown)
    {
        JsonObject row = _store.FindRoom(room.Key) is { } held ? (JsonObject)held.DeepClone() : ImportedRow(room.Key);
        row["Map Number"] = room.Key.Map;
        row["Room Number"] = room.Key.Room;
        row["Name"] = shown.Name;
        row["Discovered"] ??= DiscoveredRecordStore.CorrectedRoom;
        foreach (Direction d in shown.Exits)
            if (!room.Exits.ContainsKey(d)) row[Column(d)] = UnknownExit(room.Key.Map);
        if (!_ensureSet() || !_store.PutRoom(row) || _graph.PutDiscoveredRoom(row) is null) return;
        _notice($"[ROOM {room.Key} UPDATED: '{shown.Name}', as the game shows it]");
        if (_tracker.State.CurrentRoom?.Key == room.Key) _tracker.SetLocated(room.Key, reason: "room updated");
    }

    private bool AddRoom(RoomKey key, Miss miss, bool numbered)
    {
        JsonObject row = new()
        {
            ["Map Number"] = key.Map,
            ["Room Number"] = key.Room,
            ["Name"] = miss.Display.Name,
            ["Discovered"] = DiscoveredRecordStore.NewRoom,
        };
        foreach (Direction d in miss.Display.Exits) row[Column(d)] = UnknownExit(key.Map);

        // The exit walked in by: on the room left, when its row is ours to change,
        // else noted on this one for the graph to give the room left.
        bool linkOnSource = false;
        if (miss.From is { } from && miss.Dir is { } dir && !RoomGraphManager.LeadsSomewhere(from, dir))
        {
            if (_store.FindRoom(from.Key) is not null) linkOnSource = true;
            else row["EnteredBy"] = $"{from.Key.Map}/{from.Key.Room} {dir.ToToken()}";
        }
        if (!_store.PutRoom(row) || _graph.PutDiscoveredRoom(row) is null) return false;
        if (linkOnSource) LinkStep(miss.From!, miss.Dir!.Value, key);
        _miss = null;
        _log?.Info(LogSource, $"new room {key} '{miss.Display.Name}' {ExitsText(miss.Display.Exits)}, numbered "
            + (numbered ? "by the game" : "by the client"));
        _notice($"[NEW ROOM DISCOVERED: {miss.Display.Name} ({key}"
            + (numbered ? "" : ", numbered by the client") + "), edit room properties when able]");
        return true;
    }

    // A step out of a discovered room by an exit not yet walked, which led to where
    // the tracker now is.
    private void LinkStep(Room from, Direction dir, RoomKey? to = null)
    {
        RoomKey? into = to ?? (_tracker.State.Confidence is RoomConfidence.Confirmed or RoomConfidence.Pending
            ? _tracker.State.CurrentRoom?.Key : null);
        if (into is not { } target || target == from.Key || RoomGraphManager.LeadsSomewhere(from, dir)) return;
        if (!from.Exits.ContainsKey(dir) || _store.FindRoom(from.Key) is null) return;
        string cell = $"{target.Map}/{target.Room}";
        if (!_store.ChangeRoom(from.Key, row => { row[Column(dir)] = cell; return true; })) return;
        _graph.SetDiscoveredExit(from.Key, dir, target);
        _log?.Info(LogSource, $"{from.Key} {dir} leads to {target}");
    }

    // Numbering a room ourselves is safe only for a step from a room the tracker was
    // sure of, by an exit the data doesn't have; or with no rooms at all, the first.
    private bool PlaceholderAllowed(Miss miss) =>
        miss.From is { } from && miss.Dir is { } dir
            ? !RoomGraphManager.LeadsSomewhere(from, dir)
            : !_graph.HoldsAnyRoom && _tracker.State.CurrentRoom is null;

    private bool LeadsIntoUnnamed(Room? from, Direction? dir) =>
        from is not null && dir is { } d && from.Exits.TryGetValue(d, out RoomExit exit)
        && _graph.IsUnnamedInData(exit.Target);

    private bool Fits(Room room, RoomObservation shown) =>
        (string.Equals(room.Name, shown.Name, StringComparison.OrdinalIgnoreCase) || _graph.IsUnnamedInData(room.Key))
        && shown.Exits.All(room.Exits.ContainsKey);

    private JsonObject ImportedRow(RoomKey key)
    {
        JsonObject row = new();
        if (_cache.GetTable(DiscoveredRecordStore.RoomsTable) is not { } table) return row;
        foreach (GameRow r in table.Rows)
        {
            if (!r.TryGetProperty("Map Number", out GameValue m) || !m.TryGetInt32(out int map) || map != key.Map
                || !r.TryGetProperty("Room Number", out GameValue n) || !n.TryGetInt32(out int number) || number != key.Room)
                continue;
            row = new JsonObject();
            foreach (GameField field in r.Fields)
                row[field.Name] = JsonNode.Parse(field.Value.GetRawText());
        }
        return row;
    }

    private static string Column(Direction d) => d.ToToken().ToUpperInvariant();

    private static string UnknownExit(int map) => $"{map}/{DiscoveredRecordStore.UnknownRoom}";

    private static string ExitsText(IEnumerable<Direction> exits) =>
        "{" + string.Join(",", exits.Order()) + "}";

    private sealed class Miss(RoomObservation display, Room? from, Direction? dir)
    {
        public RoomObservation Display { get; } = display;
        public Room? From { get; } = from;
        public Direction? Dir { get; } = dir;
        public bool Asked { get; set; }
    }
}
