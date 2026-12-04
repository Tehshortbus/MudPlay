using System.Collections.Generic;
using MudPlay.Services;

namespace MudPlay.Game.Map;

// Flattens a BFS shortest-path direction list into the linear WalkStep
// sequence the walker actually executes. Inserts CommandStep entries for
// in-room prerequisites (door opens today; lever pulls / button presses when
// game data describes them).
//
// Game-data sourcing: prerequisite actions are read from the static
// RoomExit.Hint imported alongside each exit cell. If game data is silent about
// a remote action on a given exit, the expander treats it as a plain passage —
// there's no per-room hardcoding here.
//
// Nested remote actions — a lever whose room is itself behind another
// action-gated exit — are solved recursively and generically off this same
// exit-graph data; no room, map, or area is special-cased. The only bespoke
// area solvers (the teleport-maze and the pyramid) live elsewhere, because
// their mechanics aren't expressible as exit-graph actions; every nested
// lever / switch / ask-gate puzzle the data does describe falls out of this.
//
// Door wording matches the MajorMUD verb form (open door <direction>). The
// direction is the full word (north, east, …) since that's the form the server
// accepts on the door verb; movements themselves use the abbreviated form
// (n, e, …) which AutoWalkManager.EncodeMove handles.
public static class RemoteActionPathExpander
{
    // Levels of nesting the recursive detour builder will solve before falling
    // back to clean-fail. One level = a lever whose room is reached only by
    // crossing another action-gated exit (the confirmed tomb-vault case is a
    // single level: open the alcove, then pull the order lever). The Paradigm
    // treetops vine puzzle above the Lost City (map 16 rooms ~547-569, on the
    // route to the volcano / Undermountain) is a confirmed FIVE-gate linear
    // chain — each lever room sits behind the previous gate — so it recurses
    // four levels deep from the last gate outward; a cap of 3 stranded it.
    //
    // This is NOT the infinite-loop guard: real lever-cycles are caught by the
    // stack-scoped visited-set, and total assembled length is bounded by
    // MaxDetourSteps — both independent of this number. It's an arbitrary ceiling
    // so a genuinely deep chain (a longer chained-lever puzzle elsewhere in the
    // game) still solves rather than clean-failing, while a mis-modelled runaway
    // still eventually bails. Set high enough to cover the deepest real puzzle.
    private const int MaxNestedDepth = 15;

    // Absolute backstop on the assembled detour length for one top-level exit —
    // guards the pathological deep-but-branchy case that stays under the depth
    // cap. Real puzzles run long: the Darkened Tunnels' two levers (15/604, 15/730)
    // for the new master assassin's passage are a ~232-step round-trip once the
    // unopenable 1000-picklocks doors are routed around, and 200 cut it off, so the
    // walk stopped at the shut exit (user report, 2026-09-30).
    private const int MaxDetourSteps = 400;

    // Expand directions against the actual exits rooted at source. Stops at the
    // first step whose source room or exit cell can't be resolved — the walker
    // will detect the truncation as a stale-path failure when it runs out of
    // steps before reaching the destination.
    //
    // bfs/filter are optional: when supplied, a cross-room multi-action exit
    // (its prerequisite commands must be typed in OTHER rooms) is linearized
    // into an explicit go-act-return detour, spliced into the approach at the
    // room nearest the action rooms. Without a mapper the exit falls through to
    // the plain single-step form and the send-side dispatcher reports the
    // missing wiring.
    //
    // spans, when given, gets each top-level lever exit's detour as indices into
    // the returned steps (LeverDetour), for a loop that has to know where a
    // detour starts and ends.
    //
    // heldOpen, when given, says whether a lever door or gate (room, side) is held
    // open for a walk that reaches it so many moves from now (DoorsHeldOpen): its
    // detour is left out and the gate crossed as it stands, since pulling its lever
    // would lock it. A walk-to asks it; a loop's expansion, kept for hours, doesn't.
    public static IReadOnlyList<WalkStep> Expand(
        RoomGraphManager graph,
        RoomKey source,
        IReadOnlyList<Direction> directions,
        BfsMapper? bfs = null,
        IRoomFilter? filter = null,
        LogService? log = null,
        IReadOnlySet<Direction>? openAtSource = null,
        List<UnroutableLeverLeg>? unroutable = null,
        List<LeverDetour>? spans = null,
        Func<RoomKey, Direction, int, bool>? heldOpen = null)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(directions);

        if (directions.Count == 0) return Array.Empty<WalkStep>();

        // Each detour's span as it moves while later detours are spliced in ahead of
        // it. Placed: the span's steps are in the list (a one-way detour from the
        // start, a round trip once spliced).
        var open = new List<SpanBuild>();
        var steps = new List<WalkStep>(directions.Count);
        // roomBefore[i] is the room the walker stands in immediately before
        // executing steps[i]. Those approach rooms (plus the exit's host room)
        // are the candidate anchors for a lever detour.
        var roomBefore = new List<RoomKey>(directions.Count);
        // Round-trip lever detours to splice in before their exit's cross step,
        // each keyed by the step index at which the walker stands in its anchor.
        // CrossAt is the step index of the gated exit's own crossing.
        var detours = new List<(int InsertAt, List<WalkStep> Steps, int CrossAt, SpanBuild Span)>();

        RoomKey current = source;

        foreach (Direction dir in directions)
        {
            Room? room = graph.GetRoom(current);
            if (room is null) break;
            if (!room.Exits.TryGetValue(dir, out RoomExit exit)) break;

            // Cross-room multi-action exit — the prerequisite commands live in
            // (and must be typed from) OTHER rooms. Build a round-trip detour
            // that visits each action room and returns to a chosen approach
            // room, then cross the exit as a plain cardinal. Anchoring the
            // detour at the approach room nearest the action rooms — not at the
            // exit's host room — pulls the levers on the way past instead of
            // overshooting to the door and backtracking to them. Same-room
            // multi-action exits keep the single-MoveStep form below
            // (SpecialExitDispatch owns them). A detour that can't be routed
            // truncates the path.
            // A remote-lever exit out of the room we're standing in that already
            // shows as open (openAtSource: its levers were pulled, or it opened by
            // itself) is crossed as it stands — no detour to pull them again.
            bool openNow = steps.Count == 0 && current.Equals(source) && openAtSource?.Contains(dir) == true;
            // Standing in the gate's room with its display read, that display decides
            // (openNow above): a hold can be older than a gate shut since. Further on,
            // the walk there counts the detours already laid in ahead of it.
            bool liveHere = steps.Count == 0 && current.Equals(source) && openAtSource is not null;
            if (exit.Hint == RoomExitHint.MultiActionHidden
                && exit.MultiAction is { HasRemoteActions: true, DoorOrGate: { } } gated && bfs is not null && !openNow
                && !liveHere
                && heldOpen?.Invoke(current, dir,
                    steps.Count(static s => s is MoveStep)
                    + detours.Sum(static d => d.Steps.Count(static s => s is MoveStep))) == true)
            {
                log?.Debug("Walker",
                    $"remote-action exit {current} {dir}->{exit.Target}: its door or gate is held open past the walk there — "
                    + $"no detour to its {gated.Actions.Count} lever(s), crossed as it stands");
                roomBefore.Add(current);
                steps.Add(new MoveStep(dir, exit.Target) { SkipSpecialDispatch = true });
                current = exit.Target;
                continue;
            }
            if (exit.Hint == RoomExitHint.MultiActionHidden
                && exit.MultiAction is { HasRemoteActions: true } maData
                && bfs is not null
                && !openNow)
            {
                // Actions sharing a StepNumber are interchangeable alternatives (e.g.
                // two guardroom levers that open the same gate); only one per step is
                // needed. Keep the cheapest-to-reach alternative in each step so a
                // redundant lever pair pulls once, while a genuine multi-step gate
                // (distinct StepNumbers) still pulls every step.
                MultiActionExitData effective = SelectCheapestPerStep(bfs, filter, current, maData);

                // Seed the cycle guard with this top-level crossing so a nested
                // sub-detour that routes back through the very gate we're opening
                // is caught as a cycle instead of recursing forever.
                var visited = new HashSet<(RoomKey, Direction)> { (current, dir) };
                (int InsertAt, List<WalkStep> Steps, bool EndsAtHost)? detour =
                    BuildAnchoredDetour(graph, bfs, filter, roomBefore, current, effective, log, 0, visited, unroutable);
                if (detour is null)
                {
                    log?.Debug("Walker",
                        $"remote-action exit {current} {dir}->{exit.Target}: detour could not be routed " +
                        $"({effective.Actions.Count} action(s)) — truncating; the walk will fail as no-route");
                    if (unroutable is not null
                        && FirstUnroutableLeg(bfs, filter, current, dir, effective) is { } leg)
                        unroutable.Add(leg);
                    break;
                }
                if (detour.Value.Steps.Count > MaxDetourSteps)
                {
                    log?.Debug("Walker",
                        $"remote-action exit {current} {dir}->{exit.Target}: detour is " +
                        $"{detour.Value.Steps.Count} steps (> {MaxDetourSteps}) — abandoning as runaway; truncating");
                    break;
                }
                log?.Debug("Walker",
                    $"remote-action exit {current} {dir}->{exit.Target}: go-act-return detour built " +
                    $"({effective.Actions.Count} action(s), {detour.Value.Steps.Count} step(s))");
                if (detour.Value.EndsAtHost)
                {
                    // One-way detour: it leaves the approach at InsertAt and comes out
                    // at this exit's room, so the approach steps from there on are
                    // never walked. Drop them, along with any earlier detour whose own
                    // exit was crossed on them, and lay the detour down in their place.
                    int leaveAt = detour.Value.InsertAt;
                    RoomKey at = roomBefore[leaveAt];
                    steps.RemoveRange(leaveAt, steps.Count - leaveAt);
                    roomBefore.RemoveRange(leaveAt, roomBefore.Count - leaveAt);
                    detours.RemoveAll(d => d.CrossAt >= leaveAt);
                    open.RemoveAll(s => s.Cross >= leaveAt);
                    foreach (WalkStep step in detour.Value.Steps)
                    {
                        roomBefore.Add(at);
                        steps.Add(step);
                        if (step is MoveStep moved) at = moved.ExpectedTarget;
                    }
                    open.Add(new SpanBuild(current, dir, oneWay: true)
                        { Start = leaveAt, End = steps.Count, Cross = steps.Count, Placed = true });
                }
                else if (detour.Value.Steps.Count > 0)
                {
                    SpanBuild span = new(current, dir, oneWay: false) { Start = detour.Value.InsertAt, Cross = steps.Count };
                    open.Add(span);
                    detours.Add((detour.Value.InsertAt, detour.Value.Steps, steps.Count, span));
                }

                roomBefore.Add(current);
                steps.Add(new MoveStep(dir, exit.Target) { SkipSpecialDispatch = true });
                current = exit.Target;
                continue;
            }

            // Door + KeyLocked prerequisites are not encoded as CommandStep at
            // expand-time. The walker checks exit.Hint at step-send time and
            // routes through DoorOpenManager / the keyed-door FSM before letting
            // the MoveStep bytes go out. The real door verb is `open <dir>` (no
            // "door" word) — synthesising `open door <dir>` here triggered the
            // "Syntax: OPEN {Direction|Item}" failure.

            // Text and Teleport exits are traversed by a fixed command, never
            // the cardinal. Pin the first alternative as the step's display
            // label so the Navigation step list shows the command the walker
            // actually sends (e.g. "borrow skiff" / "go hole") rather than a
            // misleading direction or the "?" a synthetic Teleport slot would
            // render. Mirrors the send-side keyword choice.
            string? label = exit.Hint is RoomExitHint.Text or RoomExitHint.Teleport
                            && exit.TextCommands is { Count: > 0 } cmds
                ? cmds[0]
                : null;

            roomBefore.Add(current);
            steps.Add(new MoveStep(dir, exit.Target, label));
            current = exit.Target;
        }

        // Splice detours in from the highest anchor index down so earlier
        // insertion indices stay valid as later inserts shift the tail.
        detours.Sort(static (a, b) => b.InsertAt - a.InsertAt);
        foreach ((int insertAt, List<WalkStep> dsteps, _, SpanBuild placing) in detours)
        {
            steps.InsertRange(insertAt, dsteps);
            int length = dsteps.Count;
            foreach (SpanBuild s in open)
            {
                if (s.Cross >= insertAt) s.Cross += length;
                if (ReferenceEquals(s, placing) || !s.Placed) continue;
                if (s.Start >= insertAt) { s.Start += length; s.End += length; }
                else if (s.End > insertAt) s.End += length;
            }
            placing.Start = insertAt;
            placing.End = insertAt + length;
            placing.Placed = true;
        }

        spans?.AddRange(open.OrderBy(static s => s.Start)
            .Select(static s => new LeverDetour(s.Start, s.End, s.Cross, s.GateRoom, s.GateDir, s.OneWay)));
        return steps;
    }

    // A detour's span while Expand assembles the steps (LeverDetour once done).
    private sealed class SpanBuild(RoomKey gateRoom, Direction gateDir, bool oneWay)
    {
        public RoomKey GateRoom { get; } = gateRoom;
        public Direction GateDir { get; } = gateDir;
        public bool OneWay { get; } = oneWay;
        public int Start { get; set; }
        public int End { get; set; }
        public int Cross { get; set; }
        public bool Placed { get; set; }
    }

    // Build the round-trip lever detour for a cross-room multi-action exit and
    // pick where on the approach to splice it. host is the room the exit
    // departs from (where the player stands before crossing); approach is the
    // ordered rooms already traversed to reach it (roomBefore). For an
    // all-remote exit the anchor is the approach room (or host) from which
    // visiting every action room and returning is cheapest, so the levers are
    // pulled as the walker passes nearest them rather than after climbing all
    // the way to the door. Returns (insertAt, steps): insertAt is the step index
    // at which the walker stands in the anchor room; steps is the round-trip
    // that ends back there. A same-room action (RemoteSourceRoom null) must be
    // typed at host, so a mixed exit stays host-anchored (the historical form).
    //
    // The opened exit stays passable for minutes (a game-side timer, not in the
    // data) so the go-act-return round-trip lands well inside the window; each
    // command's confirmation text is absent from game data, so the commands are
    // fire-and-forget CommandSteps (the walker waits on the next generic prompt,
    // not a matched reply).
    //
    // When no anchor can route the round trip, the detour is tried one-way: leave
    // the approach at one of its rooms, work through the action rooms, and come out
    // at host, never going back (EndsAtHost; the caller drops the approach steps the
    // detour replaces). That covers a lever room the walk passes on its way that
    // can't be walked back to — the Paradigm temple's first water-main wheel is
    // only reached through a drowning tunnel from the door it opens, but the way on
    // from it to the other two wheels and round to the door is clear (report
    // paradigm-20261003-132757).
    //
    // Returns null when neither form can be routed — the caller truncates so the
    // walk fails as stale rather than crossing an un-primed exit.
    private static (int InsertAt, List<WalkStep> Steps, bool EndsAtHost)? BuildAnchoredDetour(
        RoomGraphManager graph,
        BfsMapper bfs,
        IRoomFilter? filter,
        IReadOnlyList<RoomKey> approach,
        RoomKey host,
        MultiActionExitData maData,
        LogService? log,
        int depth,
        HashSet<(RoomKey, Direction)> visited,
        List<UnroutableLeverLeg>? unroutable)
    {
        int hostIndex = approach.Count;

        bool allRemote = true;
        foreach (ExitAction a in maData.Actions)
            if (a.Commands.Count > 0 && a.RemoteSourceRoom is null) { allRemote = false; break; }

        // Mixed same-room + remote actions must issue the same-room commands at
        // host, so keep the whole detour anchored there (nearest-approach
        // anchoring only applies when every action lives in another room).
        if (!allRemote)
        {
            List<WalkStep>? hostSteps = BuildDetourFromAnchor(graph, bfs, filter, host, maData, log, depth, visited, unroutable);
            return hostSteps is null ? null : (hostIndex, hostSteps, false);
        }

        // Only the anchor→firstAction and lastAction→anchor legs vary with the
        // anchor choice; the inter-action legs are anchor-independent. So the
        // cheapest anchor is the one minimising those two legs' combined length.
        RoomKey? first = null, last = null;
        foreach (ExitAction a in maData.Actions)
        {
            if (a is not { Commands.Count: > 0, RemoteSourceRoom: { } r }) continue;
            first ??= r;
            last = r;
        }

        // HasRemoteActions counts a remote action with no command; if that's all
        // there is, there's nothing to type — fall back to a host anchor.
        if (first is null || last is null)
        {
            List<WalkStep>? plain = BuildDetourFromAnchor(graph, bfs, filter, host, maData, log, depth, visited, unroutable);
            return plain is null ? null : (hostIndex, plain, false);
        }

        // Every room walked so far is a candidate, and each candidate's legs are two
        // searches of the whole map: on a route a few hundred rooms long that held
        // the UI thread for half a minute and more (reports Hang-20261020-103254,
        // Hang-20261020-104120). Two searches from the action rooms give each
        // candidate a floor under both legs (BfsMapper.HopFloorsTo / HopFloorsFrom):
        // a room with no way to the first action room or none back from the last is
        // never searched from, and the rest are weighed lowest floor first and left
        // once none can beat the best found. The anchor is the one weighing every
        // room would pick; ties go to the earliest room.
        RoomKey[] anchors = new RoomKey[hostIndex + 1];
        for (int i = 0; i < hostIndex; i++) anchors[i] = approach[i];
        anchors[hostIndex] = host;
        IReadOnlyDictionary<RoomKey, int> floorsTo = bfs.HopFloorsTo(first.Value, anchors, filter);
        IReadOnlyDictionary<RoomKey, int> floorsFrom = bfs.HopFloorsFrom(last.Value, anchors, filter);
        List<(int Floor, int Index)> candidates = new(anchors.Length);
        for (int i = 0; i < anchors.Length; i++)
            if (floorsTo.TryGetValue(anchors[i], out int to) && floorsFrom.TryGetValue(anchors[i], out int from))
                candidates.Add((to + from, i));
        candidates.Sort();

        int bestIndex = -1;
        int bestVariable = int.MaxValue;
        int searches = 0;
        Dictionary<RoomKey, int?> toFirstKnown = new();
        foreach ((int floor, int i) in candidates)
        {
            if (floor > bestVariable || (floor == bestVariable && i > bestIndex)) break;
            RoomKey anchor = anchors[i];
            if (!toFirstKnown.TryGetValue(anchor, out int? toFirst))
            {
                toFirstKnown[anchor] = toFirst = Dist(bfs, filter, anchor, first.Value);
                searches++;
            }
            if (toFirst is null) continue;
            int? fromLast = Dist(bfs, filter, last.Value, anchor);
            searches++;
            if (fromLast is null) continue;
            int variable = toFirst.Value + fromLast.Value;
            if (variable < bestVariable || (variable == bestVariable && i < bestIndex))
            {
                bestVariable = variable;
                bestIndex = i;
            }
        }
        log?.Debug("Walker",
            $"remote-action exit at {host}: weighed {candidates.Count} of {anchors.Length} room(s) walked as the place to "
            + $"leave the route for {first.Value}, {searches} route search(es)"
            + (bestIndex < 0 ? ", no round trip" : $", leaving at {anchors[bestIndex]}"));

        if (bestIndex < 0)
            return BuildOneWayDetour(graph, bfs, filter, approach, host, maData, first.Value, last.Value, floorsTo, toFirstKnown,
                log, depth, visited, unroutable);

        RoomKey bestAnchor = bestIndex < hostIndex ? approach[bestIndex] : host;
        List<WalkStep>? steps = BuildDetourFromAnchor(graph, bfs, filter, bestAnchor, maData, log, depth, visited, unroutable);
        return steps is null ? null : (bestIndex, steps, false);
    }

    // The one-way form of the detour: leave the approach at the room that makes the
    // walk shortest (steps already walked to it plus the leg to the first action
    // room) and finish at host. Null when the last action room can't reach host or
    // no approach room can reach the first. floorsTo and toFirstKnown are the round
    // trip's floors to the first action room and the searches it already ran.
    private static (int InsertAt, List<WalkStep> Steps, bool EndsAtHost)? BuildOneWayDetour(
        RoomGraphManager graph,
        BfsMapper bfs,
        IRoomFilter? filter,
        IReadOnlyList<RoomKey> approach,
        RoomKey host,
        MultiActionExitData maData,
        RoomKey first,
        RoomKey last,
        IReadOnlyDictionary<RoomKey, int> floorsTo,
        Dictionary<RoomKey, int?> toFirstKnown,
        LogService? log,
        int depth,
        HashSet<(RoomKey, Direction)> visited,
        List<UnroutableLeverLeg>? unroutable)
    {
        if (Dist(bfs, filter, last, host) is null) return null;

        int leaveAt = -1;
        int bestCost = int.MaxValue;
        // A room costs at least its own index plus its floor to the first action
        // room, so a room that can't beat the best found is never searched from,
        // and once the index alone reaches it no later room can.
        for (int i = 0; i < approach.Count && i < bestCost; i++)
        {
            if (!floorsTo.TryGetValue(approach[i], out int floor) || i + floor >= bestCost) continue;
            if (!toFirstKnown.TryGetValue(approach[i], out int? toFirst))
                toFirstKnown[approach[i]] = toFirst = Dist(bfs, filter, approach[i], first);
            if (toFirst is { } hops && i + hops < bestCost) { bestCost = i + hops; leaveAt = i; }
        }
        if (leaveAt < 0) return null;

        List<WalkStep>? steps = BuildDetourFromAnchor(
            graph, bfs, filter, approach[leaveAt], maData, log, depth, visited, unroutable, endAt: host);
        if (steps is null) return null;
        log?.Debug("Walker",
            $"remote-action detour for the exit at {host}: no round trip can be routed — going one-way, " +
            $"leaving the route at {approach[leaveAt]} and coming out at {host}");
        return (leaveAt, steps, true);
    }

    // Which leg of a remote-action exit's detour can't be walked, checked in the
    // order the detour runs from the exit's room: to the first action room, between
    // action rooms, and back. Null when every leg routes by itself (the detour
    // failed on a nested exit instead).
    private static UnroutableLeverLeg? FirstUnroutableLeg(
        BfsMapper bfs, IRoomFilter? filter, RoomKey host, Direction dir, MultiActionExitData maData)
    {
        RoomKey cursor = host;
        foreach (ExitAction a in maData.Actions)
        {
            if (a is not { Commands.Count: > 0, RemoteSourceRoom: { } room }) continue;
            if (Dist(bfs, filter, cursor, room) is null) return new(host, dir, cursor, room);
            cursor = room;
        }
        return Dist(bfs, filter, cursor, host) is null ? new(host, dir, cursor, host) : null;
    }

    // Linearize the multi-action prerequisites into a go-act-return detour
    // rooted at anchor: for each action in StepNumber order, route to the room
    // the command must be typed in (its RemoteSourceRoom, or anchor for a
    // same-row action), emit the command, and continue from there; after the
    // last action, route back to anchor. Emitting the commands in order keeps a
    // "specific order" exit valid, and a single anchor keeps them contiguous.
    // endAt, when set, is where the detour finishes instead of back at anchor (the
    // one-way form). Returns null when any leg can't be routed.
    //
    // A leg may cross a nested action-gated exit; TryAppendLeg opens it inline
    // (its own go-act-return, one recursion level deeper), so the emitted
    // commands for this exit's own ordered actions can be interleaved with the
    // nested exits' commands. That's sequence-safe: a "specific order" gate
    // tracks only its own levers' relative order, and the nested exits' levers
    // are actions for other exits (confirmed game mechanic).
    private static List<WalkStep>? BuildDetourFromAnchor(
        RoomGraphManager graph,
        BfsMapper bfs,
        IRoomFilter? filter,
        RoomKey anchor,
        MultiActionExitData maData,
        LogService? log,
        int depth,
        HashSet<(RoomKey, Direction)> visited,
        List<UnroutableLeverLeg>? unroutable,
        RoomKey? endAt = null)
    {
        var steps = new List<WalkStep>();
        RoomKey cursor = anchor;
        RoomKey finish = endAt ?? anchor;

        foreach (ExitAction action in maData.Actions)
        {
            if (action.Commands.Count == 0) continue;
            RoomKey issueRoom = action.RemoteSourceRoom ?? anchor;

            if (!cursor.Equals(issueRoom))
            {
                if (!TryAppendLeg(graph, bfs, filter, steps, cursor, issueRoom, log, depth, visited, unroutable)) return null;
                cursor = issueRoom;
            }

            // A winch pull is a strength roll that can "not budge" — flag it so the
            // walker re-pulls until it turns (via WinchManager) instead of firing once
            // fire-and-forget and walking on to a still-closed gate.
            string cmd = action.Commands[0];
            steps.Add(new CommandStep(cmd, IsWinchPull: WinchManager.IsWinchPullCommand(cmd)) { DoorOrGate = maData.DoorOrGate });
        }

        if (!cursor.Equals(finish))
        {
            if (!TryAppendLeg(graph, bfs, filter, steps, cursor, finish, log, depth, visited, unroutable)) return null;
        }

        return steps;
    }

    // Reduce a multi-action exit to one action per StepNumber. Actions that share a
    // StepNumber are redundant alternatives (the same gate reachable from more than
    // one lever room), so only the one whose lever is cheapest to reach from the
    // gated room is kept; distinct StepNumbers are genuine sequence steps and all
    // survive. Returns maData unchanged when every action already has a distinct
    // step — nothing is redundant, so a real multi-step gate pulls every lever.
    private static MultiActionExitData SelectCheapestPerStep(
        BfsMapper bfs, IRoomFilter? filter, RoomKey host, MultiActionExitData maData)
    {
        var best = new Dictionary<int, (ExitAction Action, int Cost)>();
        foreach (ExitAction a in maData.Actions)
        {
            int cost = a.RemoteSourceRoom is { } r
                ? Dist(bfs, filter, host, r) ?? int.MaxValue
                : 0;   // typed at the gated room itself — nothing to walk to
            if (!best.TryGetValue(a.StepNumber, out (ExitAction Action, int Cost) cur) || cost < cur.Cost)
                best[a.StepNumber] = (a, cost);
        }

        if (best.Count == maData.Actions.Count) return maData;   // no redundant step

        var reduced = new List<ExitAction>(best.Count);
        foreach (KeyValuePair<int, (ExitAction Action, int Cost)> kv in best)
            reduced.Add(kv.Value.Action);
        reduced.Sort(static (x, y) => x.StepNumber.CompareTo(y.StepNumber));
        return maData with { Actions = reduced, RequiredActionCount = reduced.Count };
    }

    // BFS hop count from→to (0 when equal), or null when unroutable. Used only
    // to score anchor candidates, so it discards the direction list.
    private static int? Dist(BfsMapper bfs, IRoomFilter? filter, RoomKey from, RoomKey to)
    {
        if (from.Equals(to)) return 0;
        IReadOnlyList<Direction>? legs = bfs.FindPath(from, to, filter);
        return legs is { Count: > 0 } ? legs.Count : null;
    }

    // Route from→to via BFS and append the leg as MoveSteps (Text exits carry
    // their command label). A hop that crosses a NESTED remote-action exit is
    // opened inline — its own go-act-return detour is built one recursion level
    // deeper, spliced in, then the primed exit is crossed — so reaching a lever
    // that lives behind another action-gated door just works. depth/visited
    // bound the recursion: past MaxNestedDepth, or a gate already on the current
    // recursion stack (a lever-cycle), the whole detour fails cleanly rather
    // than emit a bare move the send-side would reject mid-walk. False when no
    // route exists or a hop can't be resolved. Post-condition unchanged: on
    // success the walker stands at `to` (each nested detour returns to its
    // crossing room before the cross), so BuildDetourFromAnchor's flat-leg
    // cursor bookkeeping still holds.
    private static bool TryAppendLeg(
        RoomGraphManager graph,
        BfsMapper bfs,
        IRoomFilter? filter,
        List<WalkStep> steps,
        RoomKey from,
        RoomKey to,
        LogService? log,
        int depth,
        HashSet<(RoomKey, Direction)> visited,
        List<UnroutableLeverLeg>? unroutable)
    {
        IReadOnlyList<Direction>? legs = bfs.FindPath(from, to, filter);
        if (legs is null || legs.Count == 0) return false;

        RoomKey cur = from;
        foreach (Direction d in legs)
        {
            Room? room = graph.GetRoom(cur);
            if (room is null || !room.Exits.TryGetValue(d, out RoomExit e)) return false;

            // Nested remote-action exit: reaching this hop's target requires
            // first pulling a lever in another room. Open it recursively (its own
            // go-act-return), then cross the primed exit as a plain cardinal.
            if (e.Hint == RoomExitHint.MultiActionHidden && e.MultiAction is { HasRemoteActions: true } nestedRaw)
            {
                (RoomKey, Direction) exitId = (cur, d);
                bool cycle = visited.Contains(exitId);
                if (cycle || depth + 1 > MaxNestedDepth)
                {
                    log?.Debug("Walker",
                        $"remote-action detour leg {from}->{to}: hop {d} at {cur} crosses a nested exit " +
                        $"(->{e.Target}) that " +
                        (cycle ? "forms a lever-cycle" : $"exceeds the depth cap ({MaxNestedDepth})") +
                        " — abandoning the detour (clean-fail)");
                    return false;
                }

                MultiActionExitData nested = SelectCheapestPerStep(bfs, filter, cur, nestedRaw);
                visited.Add(exitId);
                List<WalkStep>? sub = BuildDetourFromAnchor(graph, bfs, filter, cur, nested, log, depth + 1, visited, unroutable);
                visited.Remove(exitId);   // stack-scoped: a sibling leg may legitimately re-cross the (now-open) gate
                if (sub is null)
                {
                    log?.Debug("Walker",
                        $"remote-action detour leg {from}->{to}: nested exit {cur} {d}->{e.Target} " +
                        "could not be routed — abandoning the detour (clean-fail)");
                    if (unroutable is not null && FirstUnroutableLeg(bfs, filter, cur, d, nested) is { } leg)
                        unroutable.Add(leg);
                    return false;
                }

                log?.Debug("Walker",
                    $"remote-action detour leg {from}->{to}: opened nested exit {cur} {d}->{e.Target} " +
                    $"({nested.Actions.Count} inner action(s), {sub.Count} step(s), depth {depth + 1})");

                steps.AddRange(sub);   // returns the walker to cur
                steps.Add(new MoveStep(d, e.Target) { SkipSpecialDispatch = true });   // then cross the primed exit
                cur = e.Target;
                continue;
            }

            string? label = e.Hint == RoomExitHint.Text && e.TextCommands is { Count: > 0 } tc
                ? tc[0]
                : null;
            steps.Add(new MoveStep(d, e.Target, label));
            cur = e.Target;
        }
        return true;
    }

    // True when steps ends at destination — its last crossing (MoveStep) targets
    // it, or the walk is a sys goto whose landing is the destination itself, with no
    // step after the jump. A remote-action detour that couldn't be routed truncates the
    // expansion short, so this returns false and the caller can fail the walk cleanly at
    // plan time instead of stranding on a partial path.
    public static bool ReachesDestination(IReadOnlyList<WalkStep> steps, RoomKey destination)
    {
        for (int i = steps.Count - 1; i >= 0; i--)
            switch (steps[i])
            {
                case MoveStep ms: return ms.ExpectedTarget.Equals(destination);
                case SysGotoStep jump: return jump.LandingRoom.Equals(destination);
            }
        return false;
    }
}

// A leg of a remote-action exit's detour that can't be walked: the exit (GateRoom,
// GateDir) needs a command typed in To, and no route runs there From.
public readonly record struct UnroutableLeverLeg(RoomKey GateRoom, Direction GateDir, RoomKey From, RoomKey To);
