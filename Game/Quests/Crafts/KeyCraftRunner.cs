using System.Globalization;
using MudPlay.Game.Map;
using MudPlay.Game.Quests.Runner;

namespace MudPlay.Game.Quests.Crafts;

// Gets the key a walk stops for, then walks on through the door it opens (KeyRecipe):
// one the game makes in a room from items put in there in order (the dragon key), or one
// that only drops from monsters, at a chance (the black star key, the black serpent key).
// Started from a route card (user, 2026-12-07: "route to the door, then … loop between
// the closest rooms within 30-50 rooms of the obstacle, to trigger lairs, kill mobs and
// get the items we need from them"):
//   to the room   the walk to the room the key is made in, or the room before its door;
//   farm          what the pack is short of (the items, or the key itself) farmed on the
//                 loop engine, on a lap through the lairs of its droppers nearest that room
//                 (QuestKillLoop.LairLoopNear, the task hunt's lap), each drop picked up
//                 off the floor, until the pack holds it; a dropper with one room to stand
//                 in is waited for there;
//   put in        each step's command typed in order in that room, once no monster stands
//                 there if the recipe asks it; the pack, read afresh, shows the item gone
//                 before the next step;
//   walk on       the key in the pack, the walk on to the destination, the way the card
//                 showed it (on foot, for a walk that takes no teleport).
// Anything that stops it ends the run with the reason, said in the terminal: it holds no
// state worth resuming that a fresh pick of the card doesn't rebuild.
public sealed class KeyCraftRunner
{
    public const string LogCategory = "KeyCraft";

    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(2);
    // After a step's command before the pack is read, and after the read before it is
    // looked at.
    public TimeSpan AnswerWait { get; set; } = TimeSpan.FromSeconds(3);
    // How long the room may hold monsters before a step the recipe keeps for an empty
    // room is given up on.
    public TimeSpan ClearWait { get; set; } = TimeSpan.FromMinutes(3);
    // Tries of one step whose item stays in the pack (a monster walked in between the look
    // and the command).
    public int MaxTries { get; set; } = 3;
    public int MaxWalkTries { get; set; } = 2;

    private enum Stage { ToRoom, Farming, Waiting, Putting, Checking }

    private readonly QuestRunPorts _p;
    private readonly Func<bool> _roomClear;
    private readonly Func<RoomKey, bool, string?> _walk;
    private readonly Func<string?> _otherRun;
    private readonly Action<string> _notice;

    private KeyRecipe? _recipe;
    private RoomKey _destination;
    private bool _onFoot;
    // The one room a dropper stands in, waited in when no loop can be laid.
    private RoomKey? _waitRoom;
    private string? _identity;
    private KeyCraftState _state = KeyCraftState.Idle;
    private Stage _stage;
    private string _doing = string.Empty;
    private string? _reason;
    private int _tick;
    private DateTimeOffset _waitUntil;
    private RoomKey? _walkingTo;
    private int _walkTries;
    private QuestRunHunt? _hunting;
    // The step being put in, the count of its item before the command, whether the pack
    // was asked for since, the tries of it, and since when the room has held monsters.
    private int _step;
    private int _before;
    private bool _readAsked;
    private int _tries;
    private DateTimeOffset? _occupiedSince;

    // roomClear: no monster stands in the room. walk: a walk to a room, with no teleport
    // when its flag is set; null when it started, else why not. otherRun: why a quest or
    // task run holds the character, or null. notice: a line said in the terminal.
    public KeyCraftRunner(QuestRunPorts ports, Func<bool> roomClear, Func<RoomKey, bool, string?> walk,
        Func<string?> otherRun, Action<string> notice)
    {
        _p = ports ?? throw new ArgumentNullException(nameof(ports));
        _roomClear = roomClear ?? throw new ArgumentNullException(nameof(roomClear));
        _walk = walk ?? throw new ArgumentNullException(nameof(walk));
        _otherRun = otherRun ?? throw new ArgumentNullException(nameof(otherRun));
        _notice = notice ?? throw new ArgumentNullException(nameof(notice));
    }

    public KeyCraftStatus Status { get; private set; } = KeyCraftStatus.Idle;

    public event Action? StatusChanged;

    public bool Running => _state == KeyCraftState.Running;

    // Starts the run, null when it started, else why it didn't. onFoot: its walks take no
    // teleport, as the card's walk to the door took none.
    public string? Start(KeyRecipe recipe, RoomKey destination, bool onFoot)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        if (Running) return $"the run for the {KeyName} is under way";
        if (_otherRun() is { } other) return $"{other} holds the character";
        if (_p.CurrentRoom() is null) return "the current room isn't known";
        if (_p.MovementBusy() is not null && _p.TakeMovement() is { } stopped)
            _p.Log?.Info(LogCategory, $"Stopped {stopped} to get the key.");
        _recipe = recipe;
        _destination = destination;
        _onFoot = onFoot;
        _waitRoom = null;
        _identity = _p.Identity();
        _state = KeyCraftState.Running;
        _stage = Stage.ToRoom;
        _reason = null;
        _walkingTo = null;
        _walkTries = 0;
        _step = 0;
        _tries = 0;
        _readAsked = false;
        _occupiedSince = null;
        _waitUntil = _p.Now();
        _p.Log?.Info(LogCategory, $"Key run started: the {KeyName} at {recipe.Room} ({StepList(recipe)}), "
            + $"then on to {destination}{(onFoot ? " on foot" : "")}. Short of: {Shortfall()}.");
        _notice($"[Key run for the {KeyName}: {(Missing().Count == 0 ? "everything it takes is in the pack" : $"short of {Shortfall()}")}; "
            + $"walking to {recipe.Room} first]");
        Arm(TimeSpan.Zero);
        return null;
    }

    public void Stop(string reason) => Guarded(() => End(KeyCraftState.Stopped, reason), "stopping");

    // The loop engine stopped while the run farmed with it, and not because the run ended
    // the farm.
    public void OnHuntEnded(string detail) => Guarded(() =>
    {
        if (_hunting is null) return;
        _hunting = null;
        _p.StopHunt(detail);
        if (Missing().Count > 0) End(KeyCraftState.Failed, $"the farm stopped before it was done ({detail})");
    }, "ending the farm");

    public void OnPlayerDied() => Guarded(() =>
    {
        if (Running) End(KeyCraftState.Stopped, "the character died");
    }, "handling a death");

    public void OnDisconnected() => Guarded(() =>
    {
        if (Running) End(KeyCraftState.Stopped, "the connection dropped");
    }, "handling a disconnect");

    public void OnIdentityChanged() => Guarded(() =>
    {
        if (Running && _p.Identity() != _identity) End(KeyCraftState.Stopped, "another character or game data was loaded");
    }, "handling a character change");

    // An item the run is short of: the post-kill floor check looks for it whatever
    // Auto-Get is set to.
    public bool Hunts(int item) => Running && Missing().ContainsKey(item);

    // The floor was surveyed: a drop the run is short of lies there with no line of its
    // own, and the auto-get engine takes only what the player flagged for it.
    public void OnFloorSurveyed() => Guarded(() =>
    {
        if (!Running) return;
        foreach (int item in Missing().Keys)
        {
            if (!_p.ItemOnFloor(item) || _p.ItemName(item) is not { Length: > 0 } name) continue;
            _p.Log?.Info(LogCategory, $"{name} is on the floor: picking it up (`get {name}`).");
            _p.Send($"get {name}");
        }
    }, "picking up a drop");

    // One line for the bug report.
    public string Describe() => _state == KeyCraftState.Idle || _recipe is not { } recipe
        ? "no key run"
        : $"{_state} {KeyName} at {recipe.Room} → {_destination}{(_onFoot ? " on foot" : "")} (stage {_stage}, "
          + (recipe.IsDropped ? "dropped" : $"step {Math.Min(_step + 1, recipe.Steps.Count)} of {recipe.Steps.Count}, tries {_tries}")
          + $"): {_doing}{(_reason is null ? "" : $"; {_reason}")}; short of: {Shortfall()}";

    // ----- The run ------------------------------------------------------------------------

    private string KeyName => _recipe is { } recipe ? _p.ItemName(recipe.Key) ?? $"item #{recipe.Key}" : "key";

    private string ItemName(int item) => _p.ItemName(item) ?? $"item #{item}";

    // What the steps still to go take that the pack is short of, by item.
    private Dictionary<int, int> Missing()
    {
        Dictionary<int, int> missing = new();
        if (_recipe is not { } recipe) return missing;
        if (recipe.IsDropped)
        {
            if (_p.CarriedCount(recipe.Key) == 0) missing[recipe.Key] = 1;
            return missing;
        }
        foreach (IGrouping<int, KeyRecipeStep> item in recipe.Steps.Skip(_step).GroupBy(s => s.Item))
        {
            int shortBy = item.Count() - _p.CarriedCount(item.Key);
            if (shortBy > 0) missing[item.Key] = shortBy;
        }
        return missing;
    }

    private string Shortfall()
    {
        Dictionary<int, int> missing = Missing();
        return missing.Count == 0 ? "nothing"
            : string.Join(", ", missing.Select(kv => kv.Value > 1
                ? string.Create(CultureInfo.InvariantCulture, $"{kv.Value} {ItemName(kv.Key)}")
                : ItemName(kv.Key)));
    }

    private static string StepList(KeyRecipe recipe) => recipe.IsDropped
        ? "it drops from monsters"
        : string.Join(", then ", recipe.Steps.Select(s => $"`{s.Command}`"));

    private void Tick()
    {
        if (!Running) return;
        if (_p.Identity() != _identity)
        {
            End(KeyCraftState.Stopped, "another character or game data was loaded");
            return;
        }
        if (_p.Now() >= _waitUntil && (_hunting is not null || !Busy())) Step();
        if (Running) Arm(PollInterval);
    }

    // Keeping alive comes first: the run sends nothing meanwhile. The farm's loop sees to
    // its own fights and rests.
    private bool Busy()
    {
        if (_p.SurvivalBusy() is not { } busy) return false;
        _doing = $"waiting: {busy}";
        Publish();
        return true;
    }

    private void Step()
    {
        KeyRecipe recipe = _recipe!;
        switch (_stage)
        {
            case Stage.ToRoom:
                if (!At(recipe.Room, recipe.IsDropped ? $"the room before the door the {KeyName} opens" : $"the room the {KeyName} is made in")) return;
                if (Missing().Count > 0) Farm(recipe);
                else if (recipe.IsDropped) Finish();
                else
                {
                    _stage = Stage.Putting;
                    Step();
                }
                return;
            case Stage.Farming:
            case Stage.Waiting:
                if (Missing().Count > 0)
                {
                    if (_stage == Stage.Waiting) WaitForDropper(recipe);
                    else
                    {
                        _doing = $"farming {Shortfall()} {HuntPlace()}";
                        Publish();
                    }
                    return;
                }
                EndHunt("every item is in the pack");
                _waitRoom = null;
                if (recipe.IsDropped)
                {
                    _p.Log?.Info(LogCategory, $"Key run: the {KeyName} is in the pack.");
                    Finish();
                    return;
                }
                _p.Log?.Info(LogCategory, $"Key run: everything the {KeyName} takes is in the pack; back to {recipe.Room}.");
                _notice($"[Key run for the {KeyName}: everything it takes is in the pack; walking back to {recipe.Room}]");
                _stage = Stage.ToRoom;
                Step();
                return;
            case Stage.Putting:
                Put(recipe);
                return;
            case Stage.Checking:
                Check(recipe);
                return;
        }
    }

    // The lap through the lairs of the droppers of what the pack is short of, laid out from
    // the lair nearest the room the key is made in (or its door); with fewer than two lairs
    // a walk reaches, the nearest rooms the droppers turn up in; with one such room, that
    // room, waited in.
    private void Farm(KeyRecipe recipe)
    {
        if (!_p.AutoCombatOn())
        {
            End(KeyCraftState.Failed, $"Auto-combat is off: turn it on and pick the card again for the run to farm {Shortfall()}");
            return;
        }
        List<int> monsters = Missing().Keys.SelectMany(_p.Droppers).Distinct().ToList();
        List<RoomKey> lairs = monsters.SelectMany(_p.LairRooms).Distinct().ToList();
        List<RoomKey> rooms = monsters.SelectMany(_p.MonsterRooms).Concat(lairs).Distinct().ToList();
        IReadOnlyList<RoomKey> circuit = QuestKillLoop.LairLoopNear(recipe.Room, lairs, _p.Distances) is { Count: > 0 } lap ? lap
            : QuestKillLoop.Tour(recipe.Room, rooms, QuestKillLoop.Rooms, _p.Distances);
        if (circuit.Count == 0)
        {
            if (QuestKillLoop.Nearest(rooms, _p.Distances(recipe.Room, rooms), 1) is not [RoomKey only])
            {
                End(KeyCraftState.Failed, $"no rooms a walk reaches where {Shortfall()} drop");
                return;
            }
            _waitRoom = only;
            _stage = Stage.Waiting;
            _p.Log?.Info(LogCategory, $"Key run: {Shortfall()} drop only in {only}; waiting there.");
            _notice($"[Key run for the {KeyName}: {Shortfall()} drop only in {only}; waiting there]");
            WaitForDropper(recipe);
            return;
        }
        QuestRunHunt hunt = new(0, 0, null, $"the {KeyName}") { Circuit = circuit, Monsters = monsters };
        if (_p.StartHunt(hunt) is { } refused)
        {
            End(KeyCraftState.Failed, $"couldn't start the farm: {refused}");
            return;
        }
        _hunting = hunt;
        _stage = Stage.Farming;
        int onLap = circuit.Count(lairs.Contains);
        _doing = $"farming {Shortfall()} {HuntPlace()}";
        _p.Log?.Info(LogCategory, string.Create(CultureInfo.InvariantCulture,
            $"Key run: farming {Shortfall()} on a loop through {circuit.Count} room(s), {onLap} of {lairs.Count} lair(s) ({string.Join(", ", circuit)})."));
        _notice($"[Key run for the {KeyName}: farming {Shortfall()} {HuntPlace()}]");
        Publish();
    }

    // In the one room a dropper turns up in: a dropper there is fought, else waited for.
    private void WaitForDropper(KeyRecipe recipe)
    {
        if (_waitRoom is not { } room || !At(room, $"the room the {Shortfall()} drops in")) return;
        foreach (int monster in Missing().Keys.SelectMany(_p.Droppers).Distinct())
        {
            if (_p.MonsterHere(monster) is not { } name) continue;
            if (!_p.Fighting()) _p.Engage(name);
            _doing = $"fighting {name} for {Shortfall()}";
            Publish();
            return;
        }
        _doing = $"waiting in {room} for what drops {Shortfall()}";
        Publish();
    }

    // The key in the pack: the walk on through its door.
    private void Finish()
    {
        if (_p.CarriedCount(_recipe!.Key) == 0)
        {
            End(KeyCraftState.Failed, $"every step was put in and no {KeyName} came: the sequence may have been part-way along "
                + "when the run started, which puts each item out of order");
            return;
        }
        _notice($"[{(_recipe.IsDropped ? "Got" : "Made")} the {KeyName}; walking on to {_destination}]");
        if (_walk(_destination, _onFoot) is { } refused)
        {
            End(KeyCraftState.Failed, $"the {KeyName} is in the pack, but the walk on to {_destination} didn't start: {refused}");
            return;
        }
        End(KeyCraftState.Done, null);
    }

    private string HuntPlace() => _hunting?.Circuit is { } circuit
        ? string.Create(CultureInfo.InvariantCulture, $"on a loop through {circuit.Count} room(s) near {_recipe!.Room}")
        : string.Empty;

    // The next step's command, in the room, once it is clear when the recipe asks it.
    private void Put(KeyRecipe recipe)
    {
        if (_p.CurrentRoom() != recipe.Room)
        {
            _stage = Stage.ToRoom;
            Step();
            return;
        }
        if (recipe.RoomMustBeClear && !_roomClear())
        {
            _occupiedSince ??= _p.Now();
            if (_p.Now() - _occupiedSince > ClearWait)
            {
                End(KeyCraftState.Failed, string.Create(CultureInfo.InvariantCulture,
                    $"monsters stayed in {recipe.Room} for {ClearWait.TotalMinutes:0} minutes; the {KeyName} is made only with the room empty"));
                return;
            }
            _doing = $"waiting for {recipe.Room} to be clear of monsters";
            Publish();
            return;
        }
        _occupiedSince = null;
        KeyRecipeStep step = recipe.Steps[_step];
        _before = _p.CarriedCount(step.Item);
        if (_before == 0)
        {
            End(KeyCraftState.Failed, $"no {ItemName(step.Item)} in the pack for `{step.Command}`");
            return;
        }
        _p.Send(step.Command);
        _stage = Stage.Checking;
        _readAsked = false;
        Wait(AnswerWait, string.Create(CultureInfo.InvariantCulture, $"`{step.Command}` (step {_step + 1} of {recipe.Steps.Count})"));
    }

    // The pack read afresh after a step: its item gone, the step is done.
    private void Check(KeyRecipe recipe)
    {
        KeyRecipeStep step = recipe.Steps[_step];
        if (!_readAsked)
        {
            _readAsked = true;
            _p.RefreshInventory();
            Wait(AnswerWait, $"reading the pack after `{step.Command}`");
            return;
        }
        if (_p.CarriedCount(step.Item) >= _before)
        {
            if (++_tries >= MaxTries)
            {
                End(KeyCraftState.Failed, string.Create(CultureInfo.InvariantCulture,
                    $"`{step.Command}` was typed {_tries} times and the {ItemName(step.Item)} stayed in the pack"));
                return;
            }
            _p.Log?.Info(LogCategory, $"Key run: `{step.Command}` took nothing; trying it again.");
            _stage = Stage.Putting;
            return;
        }
        _p.Log?.Info(LogCategory, string.Create(CultureInfo.InvariantCulture,
            $"Key run: step {_step + 1} of {recipe.Steps.Count} done (`{step.Command}`)."));
        _step++;
        _tries = 0;
        if (_step < recipe.Steps.Count)
        {
            _stage = Stage.Putting;
            Step();
            return;
        }
        Finish();
    }

    // ----- Walking --------------------------------------------------------------------------

    // Whether the character stands in the room; if not, the walk there is started, or is
    // under way. A walk that ends short is tried again, MaxWalkTries times.
    private bool At(RoomKey target, string what)
    {
        if (_p.CurrentRoom() is not { } here)
        {
            End(KeyCraftState.Failed, "the current room isn't known");
            return false;
        }
        if (here == target)
        {
            _walkingTo = null;
            _walkTries = 0;
            return true;
        }
        string where = $"{what} ({target})";
        if (_walkingTo == target)
        {
            if (_p.WalkDestination() == target || _p.WalkJourney() == target)
            {
                _doing = $"walking to {where}";
                Publish();
                return false;
            }
            if (++_walkTries > MaxWalkTries)
            {
                End(KeyCraftState.Failed, $"the walk to {where} keeps ending short");
                return false;
            }
        }
        else
        {
            StopOwnWalk();
            _walkTries = 0;
        }
        if (_p.MovementBusy() is { } busy)
        {
            End(KeyCraftState.Failed, $"movement belongs to {busy}");
            return false;
        }
        if (_walk(target, _onFoot) is { } refused)
        {
            End(KeyCraftState.Failed, $"couldn't walk to {where}: {refused}");
            return false;
        }
        _walkingTo = target;
        _doing = $"walking to {where}";
        _p.Log?.Info(LogCategory, $"Key run: walking to {where}.");
        Publish();
        return false;
    }

    private void StopOwnWalk()
    {
        if (_walkingTo is { } to && (_p.WalkDestination() == to || _p.WalkJourney() == to)) _p.StopWalk("key run: walking elsewhere");
        _walkingTo = null;
    }

    private void EndHunt(string reason)
    {
        if (_hunting is null) return;
        _hunting = null;
        _p.StopHunt(reason);
    }

    // ----- State ----------------------------------------------------------------------------

    private void Wait(TimeSpan delay, string doing)
    {
        _waitUntil = _p.Now() + delay;
        _doing = doing;
        Publish();
    }

    private void End(KeyCraftState state, string? reason)
    {
        if (!Running) return;
        EndHunt(reason ?? "the run ended");
        if (state != KeyCraftState.Done) StopOwnWalk();
        _state = state;
        _reason = reason;
        _doing = state == KeyCraftState.Done ? $"the {KeyName} in the pack; walking on to {_destination}" : string.Empty;
        _tick++;
        string line = $"Key run {state.ToString().ToLowerInvariant()}: the {KeyName}{(reason is null ? "" : $" ({reason})")}.";
        if (state == KeyCraftState.Failed) _p.Log?.Warn(LogCategory, line);
        else _p.Log?.Info(LogCategory, line);
        if (state != KeyCraftState.Done) _notice($"[Key run for the {KeyName} {(state == KeyCraftState.Failed ? "failed" : "stopped")}: {reason}]");
        Publish();
    }

    private void Publish()
    {
        Status = new KeyCraftStatus(_state, _recipe is null ? string.Empty : KeyName, _doing, _reason);
        StatusChanged?.Invoke();
    }

    private void Arm(TimeSpan delay)
    {
        int tick = ++_tick;
        _p.ArmTimer(delay, () =>
        {
            if (tick == _tick) Guarded(Tick, "a timed step");
        });
    }

    // A fault in the run's own logic ends the run, logged, rather than taking down the
    // engine or timer that called it.
    private void Guarded(Action work, string what)
    {
        try { work(); }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _p.Log?.Error(LogCategory, $"Key run fault while {what}: {ex}");
            End(KeyCraftState.Failed, $"{what} failed ({ex.GetType().Name}: {ex.Message}); see the program log");
        }
    }
}
