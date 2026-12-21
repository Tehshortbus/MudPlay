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
// doesn't have, is taken as new that way, so a misread display isn't saved. When
// the game can later be asked, standing in such a room asks it, and the room takes
// the game's number, or is folded into the room of the data it turns out to be.
//
// Each exit a new room shows leads to a room of its own, unvisited (named "?" and
// drawn as not yet known on the map), until it is walked: then it is the room it
// led into, a known one or a new one that takes its place (user, 2026-12-19). An
// exit is never taken to lead back the way it was walked.
public sealed partial class RoomDiscoverer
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
    private readonly Action _reloadRooms;
    private readonly Func<string, string, Task<Direction?>> _askDirection;
    private readonly Func<DateTimeOffset> _now;
    private readonly LogService? _log;

    // The display that fit no room, and where it was walked into from; null once a
    // display fits one.
    private Miss? _miss;
    private (Room From, Direction Dir)? _step;
    // The client-numbered room the tracker stands in, as of the last display.
    private RoomKey? _clientHere;
    private readonly HashSet<RoomKey> _clientAsked = new();
    private readonly HashSet<RoomKey> _asking = new();
    // Rooms the user chose the game data's version of over what the game shows: not asked
    // about again while the client runs.
    private readonly HashSet<RoomKey> _keptAsImported = new();
    // The last command typed that isn't a direction, and the room it was typed in.
    private (string Command, RoomKey From, DateTimeOffset At)? _command;
    // A command answered by a room display comes back at once; one older than this
    // was answered some other way (`list`, `rest`), and a display after it is not
    // its doing.
    private static readonly TimeSpan CommandAnswer = TimeSpan.FromSeconds(10);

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
        Action reloadRooms,
        Func<string, string, Task<Direction?>> askDirection,
        LogService? log = null,
        Func<DateTimeOffset>? now = null)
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
        _reloadRooms = reloadRooms;
        _askDirection = askDirection;
        _now = now ?? (() => DateTimeOffset.UtcNow);
        _log = log;
    }

    // The display that fit no room, as the bug report shows it.
    public string? PendingMiss => _miss is { } m ? $"'{m.Display.Name}' {ExitsText(m.Display.Exits)}" : null;

    // A command typed that isn't a direction (OutboundMovementObserver.CommandSent).
    public void NoteCommandSent(string command) =>
        _command = _tracker.State is { Confidence: RoomConfidence.Confirmed, CurrentRoom: { } here }
            ? (command, here.Key, _now()) : null;

    // A direction typed: whatever command came before it is not what the next
    // display answers.
    public void NoteDirectionSent() => _command = null;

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
        // Only a display sure to answer the step draws it: with other moves in flight, or
        // an echo for another, drawing it to wherever the tracker next finds us would join
        // rooms that aren't joined.
        if (from is not null && dir is { } d && _tracker.DisplayAnswersHeadMove) _step = (from, d);
        // A step by a command, not a direction: a text exit the tracker holds, or a
        // command typed in the room we were sure of. Where the room lies is the
        // user's to say.
        string? command = null;
        if (from is not null && dir is null)
        {
            if (_tracker.NextAnsweredMove is { Cardinal: null, Command: { } text }) command = text;
            else if (_command is { } typed && typed.From == from.Key && _now() - typed.At <= CommandAnswer)
                command = typed.Command;
        }
        _command = null;

        // A step the game answered into a room not walked yet didn't lead where the exits
        // drawn say it can't (the room left, the room behind it), however alike they look.
        // An exit not walked yet: into an unvisited room, or a way back only assumed.
        bool intoUnvisited = from is not null && dir is { } ahead && from.Exits.TryGetValue(ahead, out RoomExit into)
            && (_graph.IsUnvisited(into.Target) || into.Assumed) && _tracker.HeadMoveAnswered;
        bool Fit(RoomKey k) => !intoUnvisited || !_graph.StepContradicts(from!, dir!.Value, k);
        // A room that only covers the exits shown (one behind a closed door) isn't the
        // room such a step led to: a look-alike with fewer exits is a new room (report
        // stock-20261220-134052).
        // Such a step moved us that way (user, 2026-12-20): a display that fits more than
        // one known room, none the step returns to, is a new room there, not a guess
        // that leaves the map unsure where we are.
        List<RoomKey> fits = _graph.FindCandidates(display.Name, display.Exits).Where(Fit).ToList();
        if (intoUnvisited && fits.Count > 1)
            fits = _graph.ReciprocalOf(from!, dir!.Value, fits) is { } back ? [back] : [];
        if (fits.Count > 0
            || !intoUnvisited && _graph.FindByNameCoveringExits(display.Name, display.Exits).Any()
            || LeadsIntoUnnamed(from, dir))
        {
            _miss = null;
            return;
        }
        _miss = new Miss(display, from, dir, command);
        _log?.Info(LogSource, $"'{display.Name}' {ExitsText(display.Exits)} fits no room of the game data"
            + (from is not null && dir is { } step ? $" (walked {step} from {from.Key})"
                : from is not null && command is not null ? $" (after '{command}' in {from.Key})" : ""));
    }

    // After the tracker has read the display: settle a step out of a discovered room
    // by an exit not yet walked, and for a miss, ask the game where we are or, when
    // it can't be asked, give the room a number of our own.
    public void AfterDisplayRead()
    {
        _clientHere = _tracker.State is { Confidence: RoomConfidence.Confirmed, CurrentRoom: { } here }
            && _store.FindRoom(here.Key) is { } row && DiscoveredRecordStore.IsClientNumbered(row)
            && DiscoveredRecordStore.KindOf(row) == DiscoveredRecordStore.NewRoom
                ? here.Key : null;
        if (_step is { } step && _miss is null) LinkStep(step.From, step.Dir);
        _step = null;

        if (_miss is { Asked: false } miss)
        {
            miss.Asked = true;
            if (_canLocate())
            {
                // Asked even with a move unconfirmed (a display that fits nothing leaves
                // the tracker waiting on it): the game answers in the order it was sent,
                // so the answer comes after every display before it and names the room
                // of the last one, the miss held then. A locate already on its way
                // answers through TakeMissingRoom and NoteLocated all the same.
                _requestLocate("a room the game data lacks");
                return;
            }
            if (!PlaceholderAllowed(miss) || !_ensureSet()) return;
            RoomKey key = UnvisitedAhead(miss)
                ?? _store.NextPlaceholderRoom(k => _graph.GetRoom(k) is not null);
            if (AddRoom(key, miss, numbered: false)) _tracker.SetLocated(key, reason: "discovered room");
            return;
        }

        // Standing in a room the client numbered, once the game can say where we are.
        if (_clientHere is { } client && _canLocate() && _clientAsked.Add(client))
        {
            _log?.Info(LogSource, $"in {client}, numbered by the client: asking the game for its number");
            _requestLocate("a room numbered by the client");
        }
    }

    // The game reports a room the active data lacks. True when it was put into the
    // graph: as the room of the display that fit nothing, or as the number of the
    // client-numbered room we stand in.
    public bool TakeMissingRoom(RoomKey key)
    {
        if (_graph.GetRoom(key) is not null || !_enabled()) return false;
        if (_miss is { } miss) return _ensureSet() && AddRoom(key, miss, numbered: true);
        if (_clientHere is not { } client || !_store.RenumberRoom(client, key)) return false;
        _clientHere = null;
        _reloadRooms();
        _notice($"[ROOM {client} NUMBERED BY THE GAME: {key}]");
        return _graph.GetRoom(key) is not null;
    }

    // The game reported where we are, and the tracker is located there.
    public void NoteLocated(RoomKey key)
    {
        if (_graph.GetRoom(key) is not { } room) return;
        if (_miss is { } miss)
        {
            _miss = null;
            if (Fits(room, miss.Display))
            {
                _log?.Info(LogSource, $"the game puts us in {key} '{room.Name}', which the data has as shown: "
                    + "the room wasn't missing");
                return;
            }
            Ask(room, miss.Display, client: null);
            return;
        }
        if (_clientHere is not { } client || client == key || _graph.GetRoom(client) is not { } ours) return;
        _clientHere = null;
        RoomObservation shown = new(ours.Name, ours.Exits.Keys.ToHashSet());
        if (Fits(room, shown)) Fold(client, key);
        else Ask(room, shown, client);
    }

    private void Ask(Room room, RoomObservation shown, RoomKey? client)
    {
        if (_keptAsImported.Contains(room.Key))
        {
            if (client is { } c) Fold(c, room.Key);
            return;
        }
        if (!_asking.Add(room.Key)) return;
        _ = AskUpdateAsync(room, shown, client);
    }

    private async Task AskUpdateAsync(Room room, RoomObservation shown, RoomKey? client)
    {
        string body = $"The game says you are in room {room.Key}"
            + (client is { } numbered ? $" (MudPlay had numbered it {numbered} itself)" : "") + ".\n\n"
            + $"The terminal shows:  {room.Key} '{shown.Name}', exits {ExitsText(shown.Exits)}\n"
            + $"The game data has:  {room.Key} '{room.Name}', exits {ExitsText(room.Exits.Keys)}\n\n"
            + "Which should MudPlay use? What the game shows is kept as a corrected room, used in place of the game "
            + "data's from now on, and kept when the game data is imported again. The game data's is used as imported, "
            + "and you aren't asked about this room again while the client runs.";
        _log?.Info(LogSource, $"{room.Key} differs from the game data ('{room.Name}' {ExitsText(room.Exits.Keys)} "
            + $"vs shown '{shown.Name}' {ExitsText(shown.Exits)}); asking the user");
        try
        {
            if (await _askUpdate("Room differs from the game data", body))
                Correct(room, shown);
            else
            {
                _keptAsImported.Add(room.Key);
                _log?.Info(LogSource, $"{room.Key}: the user chose the game data's '{room.Name}' over what the game shows");
            }
            // Either way the game named the room: one MudPlay numbered itself is that room.
            if (client is { } c) Fold(c, room.Key);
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

    // The client-numbered room is the game's room real: fold one into the other and
    // read the rooms again, since keys of rooms in the graph change.
    private void Fold(RoomKey client, RoomKey real)
    {
        if (!_store.FoldRoom(client, real, Known)) return;
        _reloadRooms();
        _notice($"[ROOM {client} IS {real} OF THE GAME DATA]");
        if (_graph.GetRoom(real) is not null) _tracker.SetLocated(real, reason: "client room folded into the game's");
    }

    // A room of the graph that is real (not unvisited, not client-numbered), for
    // matching a client-numbered room against.
    private DiscoveredRecordStore.KnownRoom? Known(RoomKey key)
    {
        if (_graph.GetRoom(key) is not { } room || _graph.IsUnvisited(key)) return null;
        if (_store.FindRoom(key) is { } row && DiscoveredRecordStore.IsClientNumbered(row)) return null;
        Dictionary<Direction, RoomKey> exits = new();
        foreach ((Direction dir, RoomExit exit) in room.Exits)
            if (!_graph.IsUnvisited(exit.Target)) exits[dir] = exit.Target;
        return new DiscoveredRecordStore.KnownRoom(room.Name, exits);
    }

    // The room as the game shows it: its name, and the exits shown that the data
    // lacks, each to an unvisited room. An exit the data has that wasn't shown stays,
    // since a closed door or an unsearched passage leaves one off the exits line.
    private void Correct(Room room, RoomObservation shown)
    {
        if (!_ensureSet()) return;
        JsonObject row = _store.FindRoom(room.Key) is { } held ? (JsonObject)held.DeepClone() : ImportedRow(room.Key);
        row["Map Number"] = room.Key.Map;
        row["Room Number"] = room.Key.Room;
        row["Name"] = shown.Name;
        row["Discovered"] ??= DiscoveredRecordStore.CorrectedRoom;
        List<JsonObject> rows = [row];
        UnvisitedExits(room.Key, row, shown.Exits.Where(d => !room.Exits.ContainsKey(d)), rows);
        if (!_store.PutRooms(rows)) return;
        _graph.PutDiscoveredRooms(rows);
        _notice($"[ROOM {room.Key} UPDATED: '{shown.Name}', as the game shows it]");
        if (_tracker.State.CurrentRoom?.Key == room.Key) _tracker.SetLocated(room.Key, reason: "room updated");
    }

    // Only a room discovered in play is forgotten: the game data's rooms, and rooms of
    // it corrected to what the game shows, stay as they are (user, 2026-12-20).
    public bool IsForgettable(RoomKey key) =>
        _store.FindRoom(key) is { } row
        && DiscoveredRecordStore.KindOf(row) is DiscoveredRecordStore.NewRoom or DiscoveredRecordStore.UnvisitedRoom;

    // The rooms discovered in play that forgetting key would cut off from the rest of
    // the map: joined to the game data's rooms and the room we stand in only through
    // it, by an exit either way. Refused says why it can't be forgotten.
    public (IReadOnlyList<RoomKey> Orphans, string? Refused) PlanForget(RoomKey key)
    {
        if (!IsForgettable(key))
            return ([], "Only a room discovered in play can be forgotten; the game data's rooms stay as imported.");
        if (_tracker.State.CurrentRoom?.Key == key) return ([], "You're standing in it; step out of it first.");

        HashSet<RoomKey> ours = new();
        Dictionary<RoomKey, HashSet<RoomKey>> joined = new();
        void Join(RoomKey a, RoomKey b)
        {
            if (a == b) return;
            (joined.TryGetValue(a, out HashSet<RoomKey>? x) ? x : joined[a] = new()).Add(b);
            (joined.TryGetValue(b, out HashSet<RoomKey>? y) ? y : joined[b] = new()).Add(a);
        }
        foreach (JsonObject row in _store.Rows(DiscoveredRecordStore.RoomsTable))
        {
            if (!DiscoveredRecordStore.TryRoomKeyOf(row, out RoomKey k)) continue;
            if (DiscoveredRecordStore.KindOf(row) is DiscoveredRecordStore.NewRoom or DiscoveredRecordStore.UnvisitedRoom) ours.Add(k);
            if (_graph.GetRoom(k) is { } room)
                foreach (RoomExit exit in room.Exits.Values) Join(k, exit.Target);
            foreach ((RoomKey from, _, _) in RoomGraphManager.EnteredBy(row)) Join(k, from);
        }

        List<RoomKey> anchors = joined.Keys.Where(k => !ours.Contains(k) && _graph.GetRoom(k) is not null).ToList();
        if (_tracker.State.CurrentRoom?.Key is { } here) anchors.Add(here);
        // Nothing to hold the map to (no game data, and nowhere we know we stand): what
        // is cut off can't be told, so only the room goes.
        if (anchors.Count == 0) return ([], null);
        HashSet<RoomKey> reached = new(anchors);
        Queue<RoomKey> next = new(anchors);
        while (next.TryDequeue(out RoomKey at))
            if (joined.TryGetValue(at, out HashSet<RoomKey>? near))
                foreach (RoomKey n in near)
                    if (n != key && reached.Add(n)) next.Enqueue(n);
        return (ours.Where(k => k != key && !reached.Contains(k)).OrderBy(k => k.Map).ThenBy(k => k.Room).ToList(), null);
    }

    // Map right-click → Forget this room (user, 2026-12-20): the room and the rooms
    // PlanForget finds it cuts off go, with any shop found in them; an exit of a room
    // kept that led into one leads to a room not walked yet, drawn again when walked.
    public int ForgetRoom(RoomKey key)
    {
        (IReadOnlyList<RoomKey> orphans, string? refused) = PlanForget(key);
        if (refused is not null || !_ensureSet()) return 0;
        HashSet<RoomKey> gone = [key, .. orphans];
        string name = _graph.GetRoom(key)?.Name ?? key.ToString();
        foreach (RoomKey room in gone)
            if (_store.FindShop(room) is { } shop && DiscoveredRecordStore.NumberOf(shop) is int number)
                _store.RemoveShop(number);
        // The rooms made in their place take numbers of their own, not the forgotten ones.
        _store.ForgetRooms(gone, k => gone.Contains(k) || _graph.GetRoom(k) is not null);
        _reloadRooms();
        _log?.Info(LogSource, $"{key} '{name}' forgotten, with {orphans.Count} room(s) it cut off");
        _notice($"[ROOM FORGOTTEN: {name}" + (orphans.Count > 0 ? $", and {orphans.Count} room(s) only it led to" : "")
            + ", found again when walked]");
        return gone.Count;
    }

    // Give a room the shop numbered shop (0 for none), as the game data ties a room
    // to its shop: the room's own discovered row, or the imported room saved as a
    // corrected one.
    public bool MarkShop(RoomKey key, int shop)
    {
        if (_graph.GetRoom(key) is not { } room || room.Shop == shop || !_ensureSet()) return false;
        JsonObject row = _store.FindRoom(key) is { } held ? (JsonObject)held.DeepClone() : ImportedRow(key);
        row["Map Number"] = key.Map;
        row["Room Number"] = key.Room;
        row["Name"] ??= room.Name;
        row["Discovered"] ??= DiscoveredRecordStore.CorrectedRoom;
        row["Shop"] = shop;
        if (!_store.PutRooms([row])) return false;
        _graph.PutDiscoveredRooms([row]);
        _log?.Info(LogSource, shop == 0 ? $"{key} '{room.Name}' has no shop now" : $"{key} '{room.Name}' is shop #{shop}'s room");
        return true;
    }

    private bool AddRoom(RoomKey key, Miss miss, bool numbered)
    {
        RoomKey? ahead = UnvisitedAhead(miss);
        JsonObject row = new()
        {
            ["Map Number"] = key.Map,
            ["Room Number"] = key.Room,
            ["Name"] = miss.Display.Name,
            ["Discovered"] = DiscoveredRecordStore.NewRoom,
        };
        if (!numbered) row["Numbered"] = "client";
        List<JsonObject> rows = [row];
        // The exit opposite the one walked in by is taken to lead back, until walked
        // (user, 2026-12-20).
        Direction? back = miss.From is not null && miss.Dir is { } walked && walked.IsCardinal()
            && miss.Display.Exits.Contains(walked.Opposite()) ? walked.Opposite() : null;
        IReadOnlyList<(Direction Dir, RoomKey Key)> unvisited =
            UnvisitedExits(key, row, miss.Display.Exits.Where(d => d != back), rows);
        if (back is { } b)
        {
            row[DiscoveredRecordStore.Column(b)] = DiscoveredRecordStore.Cell(miss.From!.Key);
            DiscoveredRecordStore.SetAssumed(row, b, true);
        }

        // The exit walked in by: on the room left, when its row is ours to change,
        // else noted on this one for the graph to give the room left.
        bool linkOnSource = false;
        if (miss.From is { } from && miss.Dir is { } dir && !_graph.LeadsToKnownRoom(from, dir))
        {
            if (_store.FindRoom(from.Key) is not null) linkOnSource = true;
            else DiscoveredRecordStore.AddEnteredBy(row, from.Key, dir);
        }
        if (ahead is { } stale && stale != key)
        {
            _store.RemoveRoom(stale);
            _graph.RemoveDiscoveredRoom(stale);
        }
        if (!_store.PutRooms(rows) || _graph.PutDiscoveredRooms(rows).Count == 0) return false;
        if (linkOnSource) Relink(miss.From!, miss.Dir!.Value, key);
        _miss = null;
        LinkFacing(key);

        string how = numbered ? "numbered by the game" : "numbered by the client";
        _log?.Info(LogSource, ahead is { } was && miss.From is { } f
            ? $"unvisited room {was} ({miss.Dir} of {f.Key}) is now known: {key} '{miss.Display.Name}' "
              + $"{ExitsText(miss.Display.Exits)}, {how}"
            : $"new room {key} '{miss.Display.Name}' {ExitsText(miss.Display.Exits)}, {how}");
        if (back is { } wayBack)
            _log?.Info(LogSource, $"{key} {wayBack} is taken to lead back to {miss.From!.Key}, until walked");
        if (unvisited.Count > 0)
            _log?.Info(LogSource, $"{key}: exits not walked yet lead to unvisited rooms "
                + string.Join(", ", unvisited.Select(u => $"{u.Key} ({u.Dir})")));
        _notice($"[NEW ROOM DISCOVERED: {miss.Display.Name} ({key}"
            + (numbered ? "" : ", numbered by the client") + "), edit room properties when able]");
        if (miss.Dir is null && miss.From is { } source && miss.Command is { } command)
            _ = AskDirectionAsync(source, key, miss.Display.Name, command);
        return true;
    }

    // A room reached by a typed command: the user says which way the map draws it
    // from the room the command was typed in (user, 2026-12-19). The exit is saved as
    // a command exit, the way the game data writes one, so a walk takes it by sending
    // the command. Teleport saves it as a teleport (user, 2026-12-19): the map draws no
    // line across it, so the room it leads to starts an area of its own, as `go vortex`
    // does from one land to another; a walk still takes it by the command.
    private async Task AskDirectionAsync(Room from, RoomKey to, string name, string command)
    {
        _log?.Info(LogSource, $"'{command}' took us from {from.Key} '{from.Name}' to {to} '{name}': asking which way to draw it");
        Direction? picked;
        try
        {
            picked = await _askDirection("Draw the exit", $"'{command}' took you from {from.Name} to {name}.\n\n"
                + "Which way from " + from.Name + " should the map draw it? The exit is saved as taken by typing "
                + $"'{command}'. Teleport draws it as a jump to a new area, with no line across it. Not an exit "
                + "draws none (a spell or something else moved you).");
        }
        catch (Exception ex)
        {
            _log?.Warn(LogSource, $"asking which way '{command}' leads failed: {ex.Message}");
            return;
        }
        if (picked is not { } dir)
        {
            _log?.Info(LogSource, $"'{command}' from {from.Key}: the user drew no exit");
            return;
        }
        if (_graph.GetRoom(from.Key) is not { } source || _graph.GetRoom(to) is null) return;
        if (_graph.LeadsToKnownRoom(source, dir))
        {
            _log?.Info(LogSource, $"{from.Key} {dir} already leads to {source.Exits[dir].Target}; '{command}' isn't drawn there");
            _notice($"[EXIT NOT DRAWN: {dir} of {from.Name} already leads to another room]");
            return;
        }
        RoomKey? stub = source.Exits.TryGetValue(dir, out RoomExit old) && _graph.IsUnvisited(old.Target) ? old.Target : null;
        string cell = DiscoveredRecordStore.Cell(to, command);
        // A row holds no teleport column: the room led to keeps the way in.
        if (dir != Direction.Teleport && _store.FindRoom(from.Key) is not null)
            _store.ChangeRoom(from.Key, row => { row[DiscoveredRecordStore.Column(dir)] = cell; return true; });
        else
            _store.ChangeRoom(to, row => { DiscoveredRecordStore.AddEnteredBy(row, from.Key, dir, command); return true; });
        _graph.SetDiscoveredExit(from.Key, dir, to, command);
        if (stub is { } s)
        {
            _store.RemoveRoom(s);
            _graph.RemoveDiscoveredRoom(s);
        }
        _log?.Info(LogSource, $"{from.Key} {dir} leads to {to}, taken by '{command}'");
        _notice(dir == Direction.Teleport
            ? $"[TELEPORT DRAWN: '{command}' leads from {from.Name} to a new area]"
            : $"[EXIT DRAWN: '{command}' leads {dir} of {from.Name}]");
    }

    // An unvisited room for each of exits, added to rows, its cell set on row.
    private List<(Direction Dir, RoomKey Key)> UnvisitedExits(RoomKey of, JsonObject row, IEnumerable<Direction> exits,
        List<JsonObject> rows)
    {
        List<(Direction, RoomKey)> made = new();
        HashSet<RoomKey> taken = [of];
        foreach (Direction d in exits.Where(d => d.IsCardinal()).Order())
        {
            RoomKey stub = _store.NextPlaceholderRoom(k => taken.Contains(k) || _graph.GetRoom(k) is not null);
            taken.Add(stub);
            JsonObject placeholder = new()
            {
                ["Map Number"] = stub.Map,
                ["Room Number"] = stub.Room,
                ["Name"] = DiscoveredRecordStore.UnvisitedName,
                ["Discovered"] = DiscoveredRecordStore.UnvisitedRoom,
                ["Numbered"] = "client",
            };
            DiscoveredRecordStore.AddEnteredBy(placeholder, of, d);
            rows.Add(placeholder);
            row[DiscoveredRecordStore.Column(d)] = DiscoveredRecordStore.Cell(stub);
            made.Add((d, stub));
        }
        return made;
    }

    // A step out of a discovered room by an exit not yet walked (one to an unvisited
    // room, or one assumed to lead back), which led to a known room: the exit leads
    // there, walked, and the unvisited room it led to goes. The room reached takes its
    // own way back the other way to lead back, until walked, where it led nowhere known.
    private void LinkStep(Room from, Direction dir)
    {
        if (_tracker.State is not { Confidence: RoomConfidence.Confirmed or RoomConfidence.Pending, CurrentRoom: { } here }
            || here.Key == from.Key || !from.Exits.TryGetValue(dir, out RoomExit exit)
            || _graph.LeadsToKnownRoom(from, dir) || _store.FindRoom(from.Key) is null)
            return;
        Relink(from, dir, here.Key);
        if (dir.IsCardinal()) AssumeWayBack(here.Key, dir.Opposite(), from.Key);
        if (!_graph.IsUnvisited(exit.Target)) return;
        _store.RemoveRoom(exit.Target);
        _graph.RemoveDiscoveredRoom(exit.Target);
        _log?.Info(LogSource, $"unvisited room {exit.Target} ({dir} of {from.Key}) is now known: {here.Key} '{here.Name}'");
    }

    // A walk settles the exit: it leads to, walked.
    private void Relink(Room from, Direction dir, RoomKey to)
    {
        string cell = DiscoveredRecordStore.Cell(to);
        bool wasAssumed = from.Exits.TryGetValue(dir, out RoomExit old) && old.Assumed;
        if (!_store.ChangeRoom(from.Key, row =>
            {
                row[DiscoveredRecordStore.Column(dir)] = cell;
                DiscoveredRecordStore.SetAssumed(row, dir, false);
                return true;
            }))
            return;
        _graph.SetDiscoveredExit(from.Key, dir, to);
        _log?.Info(LogSource, !wasAssumed ? $"{from.Key} {dir} leads to {to}"
            : old.Target == to ? $"{from.Key} {dir} walked: it leads back to {to}, as assumed"
            : $"{from.Key} {dir} walked: it leads to {to}, not back to {old.Target} as assumed");
    }

    // room's exit back, when it leads to an unvisited room nothing else leads to, is
    // taken to lead to to instead, until walked.
    private void AssumeWayBack(RoomKey room, Direction back, RoomKey to)
    {
        if (_graph.GetRoom(room) is not { } r || !r.Exits.TryGetValue(back, out RoomExit exit)
            || !_graph.IsUnvisited(exit.Target) || !OnlyEnteredBy(exit.Target, room))
            return;
        if (!AssumeExit(room, back, to)) return;
        _store.RemoveRoom(exit.Target);
        _graph.RemoveDiscoveredRoom(exit.Target);
        _log?.Info(LogSource, $"{room} {back} is taken to lead back to {to}, until walked");
    }

    // A room just found that faces a known room on the map, each with an exit toward
    // the other into an unvisited room only it enters: the two unvisited rooms are one
    // cell, so the exits are taken to lead to each other, until walked (user,
    // 2026-12-20). Two unvisited rooms on one cell pushed the room found off the map
    // (report stock-20261220-185003). Drawn and listed as not walked yet; a walk that
    // leads elsewhere relinks it.
    private void LinkFacing(RoomKey key)
    {
        if (_graph.GetRoom(key) is not { } room) return;
        foreach ((Direction dir, Room facing) in _graph.FacingAcrossUnvisited(room))
        {
            if (_graph.GetRoom(key) is not { } here || !here.Exits.TryGetValue(dir, out RoomExit ours)
                || !facing.Exits.TryGetValue(dir.Opposite(), out RoomExit theirs)
                || !OnlyEnteredBy(ours.Target, key) || !OnlyEnteredBy(theirs.Target, facing.Key))
                continue;
            if (!AssumeExit(key, dir, facing.Key) || !AssumeExit(facing.Key, dir.Opposite(), key)) continue;
            foreach (RoomKey stub in new[] { ours.Target, theirs.Target })
            {
                _store.RemoveRoom(stub);
                _graph.RemoveDiscoveredRoom(stub);
            }
            _log?.Info(LogSource, $"{key} {dir} and {facing.Key} {dir.Opposite()} face each other across one unvisited cell: "
                + "each is taken to lead to the other, until walked");
        }
    }

    private bool OnlyEnteredBy(RoomKey stub, RoomKey room) =>
        _store.FindRoom(stub) is { } row && RoomGraphManager.EnteredBy(row).All(e => e.From == room);

    private bool AssumeExit(RoomKey room, Direction dir, RoomKey to)
    {
        if (!_store.ChangeRoom(room, row =>
            {
                row[DiscoveredRecordStore.Column(dir)] = DiscoveredRecordStore.Cell(to);
                DiscoveredRecordStore.SetAssumed(row, dir, true);
                return true;
            }))
            return false;
        _graph.SetDiscoveredExit(room, dir, to, assumed: true);
        return true;
    }

    // The unvisited room the step of the miss was taken into, if it was one.
    private RoomKey? UnvisitedAhead(Miss miss) =>
        miss.From is { } from && miss.Dir is { } dir && from.Exits.TryGetValue(dir, out RoomExit exit)
        && _graph.IsUnvisited(exit.Target) ? exit.Target : null;

    // Numbering a room ourselves is safe only for a step from a room the tracker was
    // sure of, by an exit the data doesn't have or by a typed command; or with no
    // rooms at all, the first.
    private bool PlaceholderAllowed(Miss miss) =>
        miss.From is { } from && miss.Dir is { } dir
            ? !_graph.LeadsToKnownRoom(from, dir)
            : miss.From is not null && miss.Command is not null
                || !_graph.HoldsAnyRoom && _tracker.State.CurrentRoom is null;

    private bool LeadsIntoUnnamed(Room? from, Direction? dir) =>
        from is not null && dir is { } d && from.Exits.TryGetValue(d, out RoomExit exit)
        && _graph.IsUnnamedInData(exit.Target);

    private bool Fits(Room room, RoomObservation shown) =>
        (string.Equals(room.Name, shown.Name, StringComparison.OrdinalIgnoreCase) || _graph.IsUnnamedInData(room.Key))
        && shown.Exits.All(room.Exits.ContainsKey);

    private JsonObject ImportedRow(RoomKey key) => _store.ImportedRoomRow(key) ?? new JsonObject();

    private static string ExitsText(IEnumerable<Direction> exits) =>
        "{" + string.Join(",", exits.Order()) + "}";

    private sealed class Miss(RoomObservation display, Room? from, Direction? dir, string? command)
    {
        public string? Command { get; } = command;
        public RoomObservation Display { get; } = display;
        public Room? From { get; } = from;
        public Direction? Dir { get; } = dir;
        public bool Asked { get; set; }
    }
}
