using System.Globalization;
using MudPlay.Game.Map;
using MudPlay.Game.Quests.Runner;
using MudPlay.Models.Profile;

namespace MudPlay.Game.Quests.Tasks;

// Auto-run for an Anomaly daily or weekly task (GAME_MECHANICS "Anomaly daily and weekly
// tasks"): walks to the giver, asks for its dailies (or weekly) and accepts the task by
// its number, does the goals in the order the note lists them, then walks back and turns
// it in. The task ledger (QuestTaskTracker) is the run's only proof: a goal is done when
// the server counts it, the task taken when `quest` shows it, turned in when it shows it
// gone. Each goal is done the way its note's directions say (QuestTaskGoalPlanner):
//   kill      a loop through the nearest rooms the monsters stand in, or the area's rooms
//             the note names, on the loop engine, until the count is reached;
//   boss      the walk to its room, a call when it isn't there, and the fight;
//   interact  the note's command typed once in each of its rooms, nearest first;
//   gather    the note's command typed again and again where it hands things over, with
//             what the note says to buy carried, stepping to the nearest other room once a
//             try doesn't raise the count (a tree picked bare), until the pack holds enough.
// A goal the directions give the run no way to do pauses the run with the directions, for
// the player to do and Resume. A loop the player picked for the task in Quest Status runs
// in place of all of these (OwnLoop). The run uses the quest
// run's ports, so it walks, hunts and fights with the engines a quest run does.
public sealed class QuestTaskRunner
{
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(2);
    // After `ask`, before `accept`; after a goal's command, before the next room.
    public TimeSpan AnswerWait { get; set; } = TimeSpan.FromSeconds(3);
    // How long an accept or a turn-in has to show on the ledger.
    public TimeSpan LedgerWait { get; set; } = TimeSpan.FromSeconds(15);
    // How long a boss has to turn up after a call, or, one that can't be called, at all.
    public TimeSpan BossWait { get; set; } = TimeSpan.FromSeconds(30);
    // How long a hunt goes with no count line before it reads the ledger. Each counted
    // kill prints its count, so a read while they come only spams `quest`
    // (paradigm-20261204-060526).
    public TimeSpan HuntReadInterval { get; set; } = TimeSpan.FromMinutes(5);
    // After a gather's command, before the ledger is read for what it gave: an apple climb
    // holds the character 4 s (GAME_MECHANICS "Woodard's Orchards apple trees").
    public TimeSpan GatherWait { get; set; } = TimeSpan.FromSeconds(6);
    // Rooms in a row whose first try gave nothing before a gather holds (fewer when the
    // gather has fewer rooms): left trees fill again, so a run of them empty means
    // something else is wrong.
    public int DryRooms { get; set; } = 3;
    public int MaxCalls { get; set; } = 3;
    public int MaxWalkTries { get; set; } = 2;
    // A party run's check of the members (`@quest task`): how long after a step before they
    // are asked (each member's client reads `quest` 2 s after an accept or a turn-in), how
    // long they have to answer, how often a goal the leader finished is asked about again
    // while some member is still short of it, and how long the party keeps at that goal
    // for them before going on without them.
    public TimeSpan PartySettle { get; set; } = TimeSpan.FromSeconds(4);
    public TimeSpan PartyAnswerWindow { get; set; } = TimeSpan.FromSeconds(6);
    public TimeSpan PartyRecheck { get; set; } = TimeSpan.FromSeconds(30);
    public TimeSpan PartyGoalWindow { get; set; } = TimeSpan.FromMinutes(30);
    // How often members without the task are told `ask` and `accept` again.
    public int MaxPartyAsks { get; set; } = 2;

    private enum Stage { Reading, ToGiver, Accepting, Goals, ToTurnIn, TurningIn }

    // What a party run is checking the members for: that they took the task, that they have
    // a goal the leader finished, that they turned it in.
    private enum Check { None, Taken, Goal, TurnedIn }

    private static readonly IReadOnlyDictionary<int, int> NoItems = new Dictionary<int, int>();

    private readonly QuestRunPorts _p;
    private readonly QuestTaskTracker _tracker;
    private readonly Func<int> _level;
    private readonly Func<string?> _otherRun;

    private QuestTask? _task;
    private QuestTaskGiver? _giver;
    private string? _identity;
    private Stage _stage;
    private QuestTaskRunState _state = QuestTaskRunState.Idle;
    private string _doing = string.Empty;
    private string? _reason;
    private int _tick;
    private DateTimeOffset _waitUntil;
    private DateTimeOffset _sentAt;
    private bool _acceptSent;
    private bool _turnInSent;
    // Auto-run Party: the run's own commands go to the party too (SendStep).
    private bool _party;
    // The party check under way, the goal it is for, when it began, how often the task was
    // asked for again, whether an answer is awaited, and whether the relayed `accept` is due.
    private Check _check;
    private string? _checkGoal;
    private DateTimeOffset _checkSince;
    private int _checkTries;
    private bool _asking;
    private bool _acceptDue;
    // A goal the leader has done that some member still hasn't: the run keeps at it, asking
    // again every PartyRecheck. Goals every member has, or was left behind on, are settled.
    private string? _holdGoal;
    private DateTimeOffset _holdCheckAt;
    private readonly HashSet<string> _settledGoals = new(StringComparer.OrdinalIgnoreCase);
    // Members who gave no `@quest task` answer, named once a run; members the run went on
    // without, and where, for the bug report.
    private readonly HashSet<string> _silentMembers = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _leftBehind = new(StringComparer.OrdinalIgnoreCase);
    // The members the last check found short, by given name.
    private List<string> _short = new();
    private RoomKey? _walkingTo;
    private int _walkTries;

    // The goal being worked, and what the run has done for it.
    private string? _goal;
    private QuestRunHunt? _hunting;
    // The hunt is the loop the player picked for the task (QuestTaskTracker.LoopFor).
    private bool _onOwnLoop;
    private DateTimeOffset _huntReadAt;
    private int _calls;
    private DateTimeOffset? _calledAt;
    private DateTimeOffset? _waitingSince;
    private bool _bossSeen;
    private readonly HashSet<RoomKey> _tried = new();
    private bool _finalRead;
    // A gather's try: where and when it was typed, the count before it, and when the
    // ledger was asked for what it gave. The walk that was to buy what it carries.
    private RoomKey? _triedIn;
    private DateTimeOffset _triedAt;
    private int _countBefore;
    // The room a gather last found bare (barred until another is, by when it has been
    // left and filled again); the room it is working, whether a try there gave anything,
    // and the rooms in a row that gave nothing on arrival.
    private RoomKey? _bare;
    private RoomKey? _climbingIn;
    private bool _gainedHere;
    private int _dryRooms;
    private DateTimeOffset? _askedAt;
    private bool _carryFetched;
    private IReadOnlyDictionary<int, int> _carryItem = NoItems;

    // level: the character's, 0 while not known. otherRun: why a run of another kind
    // holds the character (a quest run under way), or null.
    public QuestTaskRunner(QuestRunPorts ports, QuestTaskTracker tracker, Func<int> level, Func<string?> otherRun)
    {
        _p = ports ?? throw new ArgumentNullException(nameof(ports));
        _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        _level = level ?? throw new ArgumentNullException(nameof(level));
        _otherRun = otherRun ?? throw new ArgumentNullException(nameof(otherRun));
        _tracker.Changed += () => Guarded(OnLedgerChanged, "reading the ledger");
        _tracker.Refused += line => Guarded(() => OnRefused(line), "reading a refusal");
    }

    // A count line or a read: the hunt's fallback read waits its full interval again.
    private void OnLedgerChanged()
    {
        if (_hunting is not null) _huntReadAt = _p.Now() + HuntReadInterval;
        Kick();
    }

    public QuestTaskRunStatus Status { get; private set; } = QuestTaskRunStatus.Idle;

    public event Action? StatusChanged;

    // Running or paused: the run holds the character until it is stopped or done.
    public bool Active => _state is QuestTaskRunState.Running or QuestTaskRunState.Paused;

    public bool Running => _state == QuestTaskRunState.Running;

    // The task the last run was for, null before any.
    public QuestTask? Task => _task;

    // Whether the last run started was a party run (Auto-run Party).
    public bool Party => _party;

    // Starts the run, null when it started, else why it didn't. party: Auto-run Party,
    // whose taking, goals and turn-in each member of the party this character leads does too.
    public string? Start(QuestTask task, bool party = false)
    {
        ArgumentNullException.ThrowIfNull(task);
        if (Active) return $"the run for {_task!.Name} is under way";
        if (_otherRun() is { } other) return $"{other} holds the character";
        if (party && _p.PartyCopies() <= 1) return QuestRunner.NoPartyToRelayTo;
        if (_tracker.Givers.FirstOrDefault(g => g.Name.Equals(task.Giver, StringComparison.OrdinalIgnoreCase)) is not { } giver)
            return $"the game data has no giver named {task.Giver}";
        int level = _level();
        if (level > 0 && (level < task.LevelFrom || level > task.LevelTo))
            return string.Create(CultureInfo.InvariantCulture, $"{task.Name} is for levels {task.LevelFrom} to {task.LevelTo}");
        if (_p.CurrentRoom() is null) return "the current room isn't known";
        if (_p.MovementBusy() is not null && _p.TakeMovement() is { } stopped)
            _p.Log?.Info(QuestTaskTracker.LogCategory, $"Stopped {stopped} for the run of {task.Name}.");
        _task = task;
        _giver = giver;
        _party = party;
        _check = Check.None;
        _holdGoal = null;
        _settledGoals.Clear();
        _silentMembers.Clear();
        _leftBehind.Clear();
        _identity = _p.Identity();
        _acceptSent = _turnInSent = false;
        _walkingTo = null;
        _walkTries = 0;
        NewGoal(null);
        _state = QuestTaskRunState.Running;
        _reason = null;
        _p.Log?.Info(QuestTaskTracker.LogCategory,
            $"Task run started{(party ? " for the party" : string.Empty)}: {task.Name} ({Kind(task)} from {task.Giver}).");
        Read("the run started");
        return null;
    }

    public void Pause() => Guarded(() => Pause("paused by the player"), "pausing");

    // Reads the ledger again and carries on from what it shows.
    public void Resume() => Guarded(ResumeCore, "resuming");

    private void ResumeCore()
    {
        if (_state != QuestTaskRunState.Paused || _task is null) return;
        if (_otherRun() is { } other)
        {
            _reason = $"{other} holds the character";
            Publish();
            return;
        }
        _state = QuestTaskRunState.Running;
        _reason = null;
        _walkingTo = null;
        _walkTries = 0;
        NewGoal(null);
        _asking = false;
        _holdGoal = null;
        _p.Log?.Info(QuestTaskTracker.LogCategory, $"Task run resumed: {_task.Name}.");
        Read("the run resumed");
    }

    public void Stop() => Guarded(() => End(QuestTaskRunState.Stopped, "stopped by the player"), "stopping");

    // The loop engine stopped while the run hunted with it, and not because the run ended
    // the hunt.
    public void OnHuntEnded(string detail) => Guarded(() =>
    {
        if (_hunting is null) return;
        string? own = _onOwnLoop ? _hunting.Loop : null;
        _hunting = null;
        _onOwnLoop = false;
        _p.StopHunt(detail);
        Pause(own is not null
            ? $"your loop {own} stopped before the task was done ({detail})"
            : $"the hunt for {_goal} stopped before it was done ({detail})");
    }, "ending a hunt");

    public void OnPlayerDied() => Guarded(() =>
    {
        if (Running) Pause("the character died");
    }, "handling a death");

    // A dropped connection ends the walk and the hunt: the run holds for Resume.
    public void OnDisconnected() => Guarded(() =>
    {
        if (Running) Pause("the connection dropped");
    }, "handling a disconnect");

    public void OnIdentityChanged() => Guarded(() =>
    {
        if (Active && _p.Identity() != _identity) End(QuestTaskRunState.Stopped, "another character or game data was loaded");
    }, "handling a character change");

    // One line for the bug report.
    public string Describe() => _state == QuestTaskRunState.Idle
        ? "no task run"
        : $"{_state} {(_party ? "party " : "")}{_task?.Name} (stage {_stage}, goal {_goal ?? "none"}): {_doing}{(_reason is null ? "" : $"; {_reason}")}"
          + (_task is { } on && _tracker.LoopFor(on) is { } loop ? $"; steps: your loop {loop}" : "")
          + (_check != Check.None ? $"; checking the party: {_check}{(_checkGoal is null ? "" : $" {_checkGoal}")}" : "")
          + (_holdGoal is not null ? $"; kept at {_holdGoal} for the party" : "")
          + (_leftBehind.Count > 0 ? "; went on without " + string.Join(", ", _leftBehind.Select(kv => $"{kv.Key} ({kv.Value})")) : "")
          + (_silentMembers.Count > 0 ? "; no @quest task answer from " + string.Join(", ", _silentMembers) : "");

    // Taking the task, a goal's own command and the turn-in: in a party run each member
    // types it too, told by `.@party <command>` said in the room first
    // (PartyEssentialHandlers). A boss's call isn't relayed: one brings it for the party.
    // Nothing is said once no member is left to hear it.
    private bool RelaysToParty => _party && _p.PartyCopies() > 1;

    // ----- Party check ----------------------------------------------------------------------
    // A party run asks the members for their ledgers (`@quest task`) after each step the
    // leader has done, so the party doesn't go on with some of it a step behind:
    //   taken      a member without the task is told `ask` and `accept` again, which a
    //              member who has it is refused harmlessly (user, 2026-12-06);
    //   a goal     a kill or a boss counts only for those attacking it when it dies (user,
    //              2026-12-06), so the leader keeps at a goal some member is short of,
    //              hunting on or calling the boss again, asking every PartyRecheck, for up to
    //              PartyGoalWindow; a command or gather goal is named and left;
    //   turned in  a member still holding the task is named.
    // A member who gives no answer (no Query quests grant for the leader, or no MudPlay)
    // isn't waited for. Past each check the run goes on: the members are the leader's to
    // see to.
    private void StartCheck(Check check, string? goal)
    {
        _check = check;
        _checkGoal = goal;
        _checkSince = _holdGoal is not null && goal == _holdGoal ? _checkSince : _p.Now();
        if (_holdGoal is null) _checkTries = 0;
        _asking = false;
        _acceptDue = false;
        Wait(PartySettle, check switch
        {
            Check.Taken => "checking the party took the task",
            Check.Goal => $"checking the party has {goal}",
            _ => "checking the party turned the task in",
        });
        Arm(PartySettle);
    }

    private void PartyStep(QuestTask task, QuestTaskGiver giver)
    {
        if (_asking) return;
        if (!RelaysToParty)
        {
            EndCheck(task, "no member is left in the party");
            return;
        }
        if (_acceptDue)
        {
            _acceptDue = false;
            _p.Send(string.Create(CultureInfo.InvariantCulture, $".@party accept {task.Number}"));
            Wait(PartySettle, $"checking the party took {task.Name}");
            return;
        }
        _asking = true;
        _doing = "asking the party for their tasks (`@quest task`)";
        Publish();
        int tick = _tick;
        Check check = _check;
        _ = AskPartyAsync(task, giver, check, tick);
    }

    private async Task AskPartyAsync(QuestTask task, QuestTaskGiver giver, Check check, int tick)
    {
        Remote.PartyQuestProbe.Result<Remote.PartyQuestProbe.TaskAnswer> answers =
            await _p.PartyTasks(task.Kind, PartyAnswerWindow).ConfigureAwait(true);
        Guarded(() =>
        {
            _asking = false;
            if (!Running || _check != check || !ReferenceEquals(_task, task)) return;
            OnPartyAnswers(task, giver, answers);
            if (tick == _tick && Running) Arm(PollInterval);
        }, "reading the party's tasks");
    }

    private void OnPartyAnswers(QuestTask task, QuestTaskGiver giver, Remote.PartyQuestProbe.Result<Remote.PartyQuestProbe.TaskAnswer> answers)
    {
        foreach (string silent in answers.Unanswered)
            if (_silentMembers.Add(silent))
                _p.Log?.Warn(QuestTaskTracker.LogCategory, $"Task run: {silent} gave no answer to `@quest task` (no Query quests grant for you, "
                    + "or no MudPlay): the party run can't see their task, and doesn't wait for them.");
        bool Holds(Remote.PartyQuestProbe.TaskAnswer a) =>
            a.Under is { } under && under.Name.Equals(task.Name, StringComparison.OrdinalIgnoreCase);
        switch (_check)
        {
            case Check.Taken:
                _short = answers.Answers.Where(a => !Holds(a.Value)).Select(a => a.Key).ToList();
                if (_short.Count == 0)
                {
                    EndCheck(task, "every member who answered has taken it");
                    return;
                }
                if (_checkTries >= MaxPartyAsks)
                {
                    LeaveBehind(_short, "didn't take it");
                    EndCheck(task, $"{string.Join(", ", _short)} didn't take {task.Name}; going on without them", left: true);
                    return;
                }
                _checkTries++;
                _p.Log?.Info(QuestTaskTracker.LogCategory, $"Task run: {string.Join(", ", _short)} hasn't taken {task.Name}: asking the giver again for the party.");
                _p.Send($".@party ask {giver.Name.ToLowerInvariant()} {Kind(task)}");
                _acceptDue = true;
                Wait(AnswerWait, $"asking {giver.Name} again for {string.Join(", ", _short)}");
                return;
            case Check.Goal:
                string label = _checkGoal!;
                _short = answers.Answers.Where(a => Holds(a.Value) && a.Value.Under!.Goals
                        .FirstOrDefault(g => g.Label.Equals(label, StringComparison.OrdinalIgnoreCase)) is { } g && g.Done < g.Wanted)
                    .Select(a => a.Key).ToList();
                if (_short.Count == 0)
                {
                    _holdGoal = null;
                    EndCheck(task, $"every member who answered has {label}");
                    return;
                }
                QuestTaskGoalPlan? plan = task.Goals.FirstOrDefault(n => n.Label.Equals(label, StringComparison.OrdinalIgnoreCase)) is { } note
                    ? PlanOf(note) : null;
                bool keepAt = plan?.Kind is QuestTaskGoalKind.Kill or QuestTaskGoalKind.Boss;
                if (!keepAt || _p.Now() - _checkSince >= PartyGoalWindow)
                {
                    _holdGoal = null;
                    LeaveBehind(_short, label);
                    EndCheck(task, keepAt
                        ? string.Create(CultureInfo.InvariantCulture,
                            $"{string.Join(", ", _short)} still short of {label} after {PartyGoalWindow.TotalMinutes:0} minutes; going on without them")
                        : $"{string.Join(", ", _short)} short of {label}; going on without them", left: true);
                    return;
                }
                if (_holdGoal is null)
                    _p.Log?.Info(QuestTaskTracker.LogCategory, $"Task run: {string.Join(", ", _short)} short of {label}: keeping at it for the party.");
                _holdGoal = label;
                _holdCheckAt = _p.Now() + PartyRecheck;
                _check = Check.None;
                _checkGoal = null;
                // The goal is worked afresh for them: a boss is called again, a hunt started again.
                NewGoal(label);
                return;
            case Check.TurnedIn:
                _short = answers.Answers.Where(a => Holds(a.Value)).Select(a => a.Key).ToList();
                if (_short.Count > 0) LeaveBehind(_short, "still holds it after the turn-in");
                _check = Check.None;
                _p.Log?.Info(QuestTaskTracker.LogCategory, _short.Count == 0
                    ? "Task run: every member who answered turned it in."
                    : $"Task run: {string.Join(", ", _short)} still holds {task.Name} after the turn-in.");
                End(QuestTaskRunState.Done, null);
                return;
        }
    }

    private void EndCheck(QuestTask task, string outcome, bool left = false)
    {
        Check was = _check;
        _check = Check.None;
        _checkGoal = null;
        if (left) _p.Log?.Warn(QuestTaskTracker.LogCategory, $"Task run, {task.Name}: {outcome}.");
        else _p.Log?.Info(QuestTaskTracker.LogCategory, $"Task run, {task.Name}: {outcome}.");
        if (was == Check.TurnedIn) End(QuestTaskRunState.Done, null);
    }

    private void LeaveBehind(IEnumerable<string> members, string where)
    {
        foreach (string member in members) _leftBehind[member] = where;
    }

    private void SendStep(string command)
    {
        if (RelaysToParty)
        {
            _p.Log?.Info(QuestTaskTracker.LogCategory, $"Party run: relaying `{command}` to the party.");
            _p.Send($".@party {command}");
        }
        _p.Send(command);
    }

    // ----- The run ------------------------------------------------------------------------

    private void Read(string why)
    {
        _stage = Stage.Reading;
        _sentAt = _p.Now();
        _doing = "reading the task ledger";
        _tracker.Refresh(why);
        Publish();
        Arm(PollInterval);
    }

    private void Kick()
    {
        if (Running) Arm(TimeSpan.Zero);
    }

    private void Tick()
    {
        if (!Running || _task is not { } task || _giver is not { } giver) return;
        if (_p.Identity() != _identity)
        {
            End(QuestTaskRunState.Stopped, "another character or game data was loaded");
            return;
        }
        if (_p.Now() >= _waitUntil && (_hunting is not null || !Busy())) Step(task, giver);
        if (Running) Arm(PollInterval);
    }

    // Keeping alive comes first: the run sends nothing meanwhile. A hunt's loop sees to
    // its own fights and rests.
    private bool Busy()
    {
        if (_p.SurvivalBusy() is not { } busy) return false;
        _doing = $"waiting: {busy}";
        Publish();
        return true;
    }

    private void Step(QuestTask task, QuestTaskGiver giver)
    {
        if (_check != Check.None)
        {
            PartyStep(task, giver);
            return;
        }
        QuestTaskLedger? ledger = _tracker.Ledger();
        QuestTaskProgress? under = ledger is null ? null : task.Kind == QuestTaskKind.Daily ? ledger.Daily : ledger.Weekly;
        bool taken = under is not null && under.Name.Equals(task.Name, StringComparison.OrdinalIgnoreCase);
        switch (_stage)
        {
            case Stage.Reading:
                if (ledger?.ReadAt is { } read && read >= _sentAt)
                {
                    Begin(task, ledger, under, taken);
                    if (Running && _stage != Stage.Reading) Step(task, giver);
                }
                else if (_p.Now() - _sentAt > LedgerWait) Pause("the game didn't answer `quest`");
                break;
            case Stage.ToGiver:
                if (!At(giver.Room ?? task.TurnIn!.Value, giver.Name)) break;
                // The stage moves first: the giver's answer can come before Send returns.
                _stage = Stage.Accepting;
                _acceptSent = false;
                SendStep($"ask {giver.Name.ToLowerInvariant()} {Kind(task)}");
                Wait(AnswerWait, $"asking {giver.Name} for a {Kind(task)} task");
                break;
            case Stage.Accepting:
                if (taken)
                {
                    _p.Log?.Info(QuestTaskTracker.LogCategory, $"Task run: {task.Name} taken.");
                    _stage = Stage.Goals;
                    if (RelaysToParty) StartCheck(Check.Taken, null);
                    else Step(task, giver);
                }
                else if (!_acceptSent)
                {
                    SendStep(string.Create(CultureInfo.InvariantCulture, $"accept {task.Number}"));
                    _acceptSent = true;
                    _sentAt = _p.Now();
                    _doing = $"accepting {task.Name}";
                    Publish();
                }
                else if (_p.Now() - _sentAt > LedgerWait)
                    Pause($"`quest` doesn't show {task.Name} after `accept {task.Number}`; take it yourself and Resume");
                break;
            case Stage.Goals:
                if (!taken)
                {
                    End(QuestTaskRunState.Failed, $"{task.Name} is no longer under way");
                    break;
                }
                Goals(task, under!);
                break;
            case Stage.ToTurnIn:
                if (!At(task.TurnIn ?? giver.Room!.Value, giver.Name)) break;
                _turnInSent = true;
                _stage = Stage.TurningIn;
                _sentAt = _p.Now();
                SendStep("turn in");
                _doing = $"turning {task.Name} in";
                Publish();
                break;
            case Stage.TurningIn:
                // A read after the turn-in that no longer shows the task: a daily may be done
                // again the same day, so its name on the day's list proves nothing alone.
                if (ledger?.ReadAt >= _sentAt && !taken && TurnedIn(task, ledger))
                {
                    if (RelaysToParty) StartCheck(Check.TurnedIn, null);
                    else End(QuestTaskRunState.Done, null);
                }
                else if (_p.Now() - _sentAt > LedgerWait)
                    Pause($"`quest` still shows {task.Name} after `turn in`; turn it in yourself");
                break;
        }
    }

    // The ledger is read: take the task, carry on with it, or end the run for a spent slot.
    private void Begin(QuestTask task, QuestTaskLedger ledger, QuestTaskProgress? under, bool taken)
    {
        if (_turnInSent && !taken && TurnedIn(task, ledger))
        {
            End(QuestTaskRunState.Done, null);
            return;
        }
        if (taken)
        {
            _stage = Stage.Goals;
            return;
        }
        if (under is not null)
        {
            End(QuestTaskRunState.Failed, $"{under.Name} is under way; finish it or give it up first");
            return;
        }
        if (task.Kind == QuestTaskKind.Daily && ledger.DailiesLeft == 0)
        {
            End(QuestTaskRunState.Failed, "no dailies are left today");
            return;
        }
        if (task.Kind == QuestTaskKind.Weekly && (ledger.WeeklyDone ?? ledger.WeeklyAbandoned) is { } spent)
        {
            End(QuestTaskRunState.Failed, $"this week's weekly is spent ({spent})");
            return;
        }
        if ((_giver!.Room ?? task.TurnIn) is null)
        {
            End(QuestTaskRunState.Failed, $"the data gives no room for {task.Giver}");
            return;
        }
        _stage = Stage.ToGiver;
    }

    private static bool TurnedIn(QuestTask task, QuestTaskLedger? ledger) => ledger is not null && (task.Kind == QuestTaskKind.Daily
        ? ledger.DoneToday.Contains(task.Name, StringComparer.OrdinalIgnoreCase)
        : task.Name.Equals(ledger.WeeklyDone, StringComparison.OrdinalIgnoreCase));

    // The giver turned the run away: taking the task, the run ends with the giver's words
    // (five dailies done, the wrong level, a task already held); turning it in, it holds.
    private void OnRefused(string line)
    {
        if (!Running) return;
        if (_stage is Stage.Accepting) End(QuestTaskRunState.Failed, $"the giver refused: {line}");
        else if (_stage is Stage.TurningIn) Pause($"the giver refused the turn-in: {line}");
    }

    // ----- Goals --------------------------------------------------------------------------

    private void Goals(QuestTask task, QuestTaskProgress under)
    {
        QuestTaskGoal? next = under.Goals.FirstOrDefault(g => g.Done < g.Wanted);
        if (RelaysToParty)
        {
            // A goal the leader just finished is the party's only once every member has it.
            if (_holdGoal is null && _goal is { } finished && !finished.Equals(next?.Label, StringComparison.OrdinalIgnoreCase)
                && _settledGoals.Add(finished))
            {
                StartCheck(Check.Goal, finished);
                return;
            }
            if (_holdGoal is { } held)
            {
                if (_p.Now() >= _holdCheckAt)
                {
                    StartCheck(Check.Goal, held);
                    return;
                }
                next = under.Goals.FirstOrDefault(g => g.Label.Equals(held, StringComparison.OrdinalIgnoreCase)) ?? next;
            }
        }
        if (next is not { } goal)
        {
            NewGoal(null);
            _stage = Stage.ToTurnIn;
            _p.Log?.Info(QuestTaskTracker.LogCategory, $"Task run: every goal of {task.Name} done; turning it in.");
            Step(task, _giver!);
            return;
        }
        if (!goal.Label.Equals(_goal, StringComparison.OrdinalIgnoreCase)) NewGoal(goal.Label);
        if (_tracker.LoopFor(task) is { } own)
        {
            OwnLoop(task, own, goal);
            return;
        }
        if (task.Goals.FirstOrDefault(n => n.Label.Equals(goal.Label, StringComparison.OrdinalIgnoreCase)) is not { } note)
        {
            Pause($"the data has no directions for {goal.Label}; do it yourself and Resume");
            return;
        }
        QuestTaskGoalPlan plan = PlanOf(note);
        string count = string.Create(CultureInfo.InvariantCulture, $"{goal.Done} of {goal.Wanted}");
        switch (plan.Kind)
        {
            case QuestTaskGoalKind.Kill: Hunt(plan, count); break;
            case QuestTaskGoalKind.Boss: Boss(plan); break;
            case QuestTaskGoalKind.Interact: Interact(plan, count); break;
            case QuestTaskGoalKind.Gather: Gather(plan, goal, count); break;
            default: Pause($"{goal.Label} ({count}) is yours to do: {note.How} Resume when it's done."); break;
        }
    }

    private QuestTaskGoalPlan PlanOf(QuestTaskGoalNote note) =>
        QuestTaskGoalPlanner.Plan(note, _p.GameData, _p.RoomsNamed, m => _p.LairRooms(m).Concat(_p.MonsterRooms(m)));

    private void NewGoal(string? label)
    {
        // The player's loop does every goal: it runs on from one to the next, and ends
        // only once none is left, or the run stops, pauses or starts over.
        if (label is null || !_onOwnLoop) EndHunt("the goal changed");
        _goal = label;
        _calls = 0;
        _calledAt = _waitingSince = null;
        _bossSeen = false;
        _tried.Clear();
        _finalRead = false;
        _triedIn = null;
        _askedAt = null;
        _carryFetched = false;
        _carryItem = NoItems;
        _bare = _climbingIn = null;
        _gainedHere = false;
        _dryRooms = 0;
        if (label is not null) _p.Log?.Info(QuestTaskTracker.LogCategory, $"Task run: working on {label}.");
    }

    // The loop the player picked for the task runs in place of the run's own steps for
    // every goal (user, 2026-12-23): started once the task is taken, it runs on while the
    // ledger shows a goal left, and is ended for the turn-in. Each goal's count still
    // comes from the ledger, read as a hunt reads it.
    private void OwnLoop(QuestTask task, string loop, QuestTaskGoal goal)
    {
        string count = string.Create(CultureInfo.InvariantCulture, $"{goal.Done} of {goal.Wanted}");
        if (_hunting is not null)
        {
            _doing = $"running your loop {loop} ({goal.Label} {count})";
            Publish();
            if (_p.Now() >= _huntReadAt)
            {
                _huntReadAt = _p.Now() + HuntReadInterval;
                _tracker.Refresh("your loop's count");
            }
            return;
        }
        if (!_p.AutoCombatOn())
        {
            Pause($"turn Auto-combat on and Resume for the run to run your loop {loop}");
            return;
        }
        StopOwnWalk();
        if (_p.MovementBusy() is { } busy)
        {
            Pause($"movement belongs to {busy}");
            return;
        }
        List<int> prey = task.Goals.Select(PlanOf).Where(p => p.Kind is QuestTaskGoalKind.Kill or QuestTaskGoalKind.Boss)
            .SelectMany(p => p.Monsters).Distinct().ToList();
        QuestRunHunt hunt = new(0, 0, loop, $"{task.Name}: your loop {loop}") { Monsters = prey };
        if (_p.StartHunt(hunt) is { } refused)
        {
            Pause($"couldn't start your loop {loop}: {refused}");
            return;
        }
        _hunting = hunt;
        _onOwnLoop = true;
        _huntReadAt = _p.Now() + HuntReadInterval;
        _doing = $"running your loop {loop} ({goal.Label} {count})";
        _p.Log?.Info(QuestTaskTracker.LogCategory,
            $"Task run: running your loop '{loop}' for {task.Name} in place of the run's own steps, until the ledger shows every goal done.");
        Publish();
    }

    // A loop through the nearest rooms the kills count in, on the loop engine, until the
    // ledger shows the count reached.
    private void Hunt(QuestTaskGoalPlan plan, string count)
    {
        if (_hunting is not null)
        {
            _doing = $"hunting for {_goal} ({count})";
            Publish();
            if (_p.Now() >= _huntReadAt)
            {
                _huntReadAt = _p.Now() + HuntReadInterval;
                _tracker.Refresh("a hunt's count");
            }
            return;
        }
        if (!_p.AutoCombatOn())
        {
            Pause($"turn Auto-combat on and Resume for the run to hunt for {_goal}");
            return;
        }
        StopOwnWalk();
        if (_p.MovementBusy() is { } busy)
        {
            Pause($"movement belongs to {busy}");
            return;
        }
        List<RoomKey> rooms = plan.Rooms.Count > 0 ? plan.Rooms.ToList() : plan.Monsters.SelectMany(_p.MonsterRooms).Distinct().ToList();
        List<RoomKey> lairs = Lairs(plan, rooms);
        RoomKey? here = _p.CurrentRoom();
        IReadOnlyList<RoomKey> circuit = here is null ? Array.Empty<RoomKey>() : Circuit(here.Value, lairs, rooms);
        if (circuit.Count == 0)
        {
            Pause($"no rooms to hunt in for {_goal} that a walk reaches; {plan.Goal.How}");
            return;
        }
        QuestRunHunt hunt = new(0, 0, null, $"{_task!.Name}: {_goal}") { Circuit = circuit, Monsters = plan.Monsters };
        if (_p.StartHunt(hunt) is { } refused)
        {
            Pause($"couldn't start the hunt for {_goal}: {refused}");
            return;
        }
        _hunting = hunt;
        _huntReadAt = _p.Now() + HuntReadInterval;
        _doing = $"hunting for {_goal} ({count})";
        int lairsOnIt = circuit.Count(lairs.Contains);
        _p.Log?.Info(QuestTaskTracker.LogCategory,
            $"Task run: hunting for {_goal} on a loop through {circuit.Count} room(s), {lairsOnIt} of {lairs.Count} lair(s) ({string.Join(", ", circuit)}).");
        Publish();
    }

    // The hunt's loop: a lap through the lairs within reach of the character; else one laid
    // from the lair nearest it, when it starts far from them (the hill giants of Enemy
    // Intelligence lie more than 30 steps from Orthodox's room, and the run toured the 30
    // nearest rooms they roam instead, passing lairs beside them; user, 2026-12-23); else
    // the nearest rooms. The ways as things stand first, then those through a gate the
    // walk opens by fetching its item (the skeleton key's door into the Shadow Fist Temple).
    private IReadOnlyList<RoomKey> Circuit(RoomKey here, List<RoomKey> lairs, List<RoomKey> rooms)
    {
        foreach (Func<RoomKey, IReadOnlyCollection<RoomKey>, IReadOnlyDictionary<RoomKey, int>> distances in
                 new[] { _p.Distances, _p.DistancesThroughGates })
        {
            if (QuestKillLoop.LairLoop(here, lairs, distances) is { Count: > 0 } lap) return lap;
            if (QuestKillLoop.LairLoopNear(here, lairs, distances) is { Count: > 0 } far) return far;
            if (QuestKillLoop.Tour(here, rooms, QuestKillLoop.Rooms, distances) is { Count: > 0 } tour) return tour;
        }
        return Array.Empty<RoomKey>();
    }

    // The lairs a kill goal's loop runs through: those of its monsters, kept to the area the
    // note names; for "any monsters" in an area, every lair in it.
    private List<RoomKey> Lairs(QuestTaskGoalPlan plan, List<RoomKey> rooms)
    {
        if (plan.Monsters.Count == 0) return rooms.Where(_p.HasLair).ToList();
        IEnumerable<RoomKey> lairs = plan.Monsters.SelectMany(_p.LairRooms).Distinct();
        if (plan.Rooms.Count > 0)
        {
            HashSet<RoomKey> area = plan.Rooms.ToHashSet();
            lairs = lairs.Where(area.Contains);
        }
        return lairs.ToList();
    }

    // Where the data places a boss the note puts nowhere: the rooms most of its records
    // name. A name can be shared by an unrelated monster elsewhere: two of the three
    // "ancient sand dragon" records place it in Sandy Mountain Cave, the third is a 10%
    // spawn across the Ancient Fortress.
    private IReadOnlyList<RoomKey> PlacedRooms(IReadOnlyList<int> monsters)
    {
        List<IGrouping<RoomKey, RoomKey>> votes = monsters.SelectMany(m => _p.MonsterRooms(m).Distinct()).GroupBy(r => r).ToList();
        if (votes.Count == 0) return Array.Empty<RoomKey>();
        int most = votes.Max(g => g.Count());
        return votes.Where(g => g.Count() == most).Select(g => g.Key).ToList();
    }

    private void EndHunt(string reason)
    {
        if (_hunting is null) return;
        _hunting = null;
        _onOwnLoop = false;
        _p.StopHunt(reason);
    }

    // The boss's room, a call when it isn't there, and the fight. It gone from the room
    // after a fight, the ledger is read: dead, the goal is done; fled, it is called again.
    // A note that names no room leaves the boss where the data places it (Morukai's
    // ancient sand dragon sleeps in Sandy Mountain Cave, 6/1524).
    private void Boss(QuestTaskGoalPlan plan)
    {
        IReadOnlyList<RoomKey> rooms = plan.Rooms.Count > 0 ? plan.Rooms : PlacedRooms(plan.Monsters);
        if (!_p.AutoCombatOn())
        {
            Pause($"turn Auto-combat on and Resume for the run to fight for {_goal}");
            return;
        }
        if (plan.Monsters.Select(_p.MonsterHere).FirstOrDefault(n => n is not null) is { } boss)
        {
            if (!_bossSeen) _p.Engage(boss);
            _bossSeen = true;
            _doing = $"fighting {boss}";
            Publish();
            return;
        }
        if (_bossSeen)
        {
            _bossSeen = false;
            _calledAt = _waitingSince = null;
            if (_holdGoal is not null) _holdCheckAt = _p.Now() + PartySettle;
            _tracker.Refresh("the boss is gone");
            Wait(AnswerWait, "reading the ledger after the fight");
            return;
        }
        RoomKey? here = _p.CurrentRoom();
        if (here is null || !rooms.Contains(here.Value))
        {
            if (Nearest(rooms) is not { } room)
            {
                Pause($"no walk reaches the room for {_goal}; {plan.Goal.How}");
                return;
            }
            At(room, _goal!);
            return;
        }
        DateTimeOffset now = _p.Now();
        if (plan.Call is not { } call)
        {
            _waitingSince ??= now;
            if (now - _waitingSince > BossWait) Pause($"{_goal}: it isn't here and can't be called; Resume when it's back");
            else
            {
                _doing = $"waiting for {_goal}";
                Publish();
            }
            return;
        }
        if (_calledAt is { } at && now - at <= BossWait)
        {
            _doing = $"waiting for {_goal} after `{call}`";
            Publish();
            return;
        }
        if (_calls >= MaxCalls)
        {
            if (_holdGoal is { } held)
            {
                _p.Log?.Warn(QuestTaskTracker.LogCategory, string.Create(CultureInfo.InvariantCulture,
                    $"Task run: `{call}` sent {_calls} times for the party and nothing came for {held}; going on without {string.Join(", ", _short)}."));
                LeaveBehind(_short, held);
                _holdGoal = null;
                return;
            }
            Pause(string.Create(CultureInfo.InvariantCulture, $"`{call}` sent {_calls} times and nothing came for {_goal}"));
            return;
        }
        _p.Send(call);
        _calls++;
        _calledAt = now;
        _doing = $"waiting for {_goal} after `{call}`";
        Publish();
    }

    // The goal's command typed once in each of its rooms, nearest first, until the count
    // is reached. Every room tried, the ledger is read once more before the run gives up.
    private void Interact(QuestTaskGoalPlan plan, string count)
    {
        string command = plan.Command!;
        RoomKey? here = _p.CurrentRoom();
        if (here is { } room && plan.Rooms.Contains(room) && _tried.Add(room))
        {
            SendStep(command);
            Wait(AnswerWait, $"`{command}` for {_goal} ({count})");
            return;
        }
        List<RoomKey> left = plan.Rooms.Where(r => !_tried.Contains(r)).ToList();
        if (left.Count == 0)
        {
            if (_finalRead)
            {
                Pause($"`{command}` typed in every room for {_goal} and the count is {count}; finish it yourself and Resume");
                return;
            }
            _finalRead = true;
            _tracker.Refresh("every room tried");
            Wait(AnswerWait, "reading the ledger");
            return;
        }
        if (Nearest(left) is not { } next)
        {
            Pause($"no walk reaches the rooms left for {_goal}; {plan.Goal.How}");
            return;
        }
        At(next, $"the next room for {_goal}");
    }

    // The goal's command typed where the data says it hands things over, with what the
    // note says to buy in the pack. After each try the ledger is read (the game prints no
    // count for what is carried, only `quest` shows it). A try that didn't raise the count
    // sends the run to the nearest other room: a tree picked bare stays bare while you
    // stand there and fills again once you leave (GAME_MECHANICS "Woodard's Orchards apple
    // trees"), so the next tree, and later this one again, has apples. Rooms that give
    // nothing on arrival, DryRooms of them in a row, hold the run.
    private void Gather(QuestTaskGoalPlan plan, QuestTaskGoal goal, string count)
    {
        string command = plan.Command!;
        DateTimeOffset now = _p.Now();
        if (_triedIn is { } tried)
        {
            if (_askedAt is null)
            {
                if (now - _triedAt < GatherWait) return;
                _askedAt = now;
                _tracker.Refresh("what a gather gave");
                _doing = $"reading the count for {_goal} ({count})";
                Publish();
                return;
            }
            if (_tracker.Ledger()?.ReadAt is not { } read || read < _askedAt)
            {
                if (now - _askedAt > LedgerWait) Pause("the game didn't answer `quest`");
                return;
            }
            _triedIn = null;
            _askedAt = null;
            if (goal.Done > _countBefore)
            {
                _gainedHere = true;
                _dryRooms = 0;
            }
            else
            {
                _bare = tried;
                _dryRooms = _gainedHere ? 0 : _dryRooms + 1;
                _p.Log?.Info(QuestTaskTracker.LogCategory, $"Task run: `{command}` gave nothing more in {tried} ({count}); moving to the next room.");
                if (_dryRooms >= Math.Min(DryRooms, plan.Rooms.Count))
                {
                    Pause(string.Create(CultureInfo.InvariantCulture,
                        $"`{command}` gave nothing in {_dryRooms} room(s) in a row for {_goal} ({count}); finish it yourself and Resume"));
                    return;
                }
            }
        }
        if (!Carrying(plan, command)) return;
        RoomKey? here = _p.CurrentRoom();
        if (here is { } room && plan.Rooms.Contains(room) && room != _bare)
        {
            if (room != _climbingIn)
            {
                _climbingIn = room;
                _gainedHere = false;
            }
            _triedIn = room;
            _triedAt = now;
            _countBefore = goal.Done;
            SendStep(command);
            _doing = $"`{command}` for {_goal} ({count})";
            Publish();
            return;
        }
        List<RoomKey> others = plan.Rooms.Where(r => r != here).ToList();
        if (others.Count == 0)
        {
            Pause($"`{command}` gives nothing more in its one room for {_goal} ({count}); step out and back, then Resume");
            return;
        }
        if (Nearest(others) is not { } next)
        {
            Pause($"no walk reaches the rooms left for {_goal}; {plan.Goal.How}");
            return;
        }
        At(next, $"the next room for {_goal}");
    }

    // Whether the pack holds one of what the gather carries; if not, the walk to the
    // nearest other room of the gather buys it on the way, once.
    private bool Carrying(QuestTaskGoalPlan plan, string command)
    {
        if (plan.Carry.Count == 0 || plan.Carry.Any(i => _p.CarriedCount(i) > 0)) return true;
        string name = _p.ItemName(plan.Carry[0]) ?? "the item the note says to buy";
        if (!_p.InventoryLoaded())
        {
            _p.RefreshInventory();
            Wait(AnswerWait, "reading the inventory");
            return false;
        }
        if (_carryFetched && _walkingTo is null)
        {
            Pause($"{name} didn't come on the way; `{command}` needs it carried: bring one and Resume");
            return false;
        }
        if (_walkingTo is { } going)
        {
            At(going, $"the next room for {_goal}", _carryItem);
            return false;
        }
        if (plan.Carry.FirstOrDefault(_p.HasCertainSource) is not (> 0 and var item))
        {
            Pause($"no shop the client reaches always has {name}; `{command}` needs it carried: bring one and Resume");
            return false;
        }
        RoomKey? here = _p.CurrentRoom();
        List<RoomKey> others = plan.Rooms.Where(r => r != here).ToList();
        if (Nearest(others) is not { } to)
        {
            Pause($"`{command}` needs {name} carried: bring one and Resume");
            return false;
        }
        _carryFetched = true;
        _carryItem = new Dictionary<int, int> { [item] = 1 };
        _p.Log?.Info(QuestTaskTracker.LogCategory, $"Task run: {_goal} needs {name}; buying it on the way to {to}.");
        At(to, $"the next room for {_goal}, buying {name} on the way", _carryItem);
        return false;
    }

    // ----- Walking --------------------------------------------------------------------------

    private RoomKey? Nearest(IReadOnlyCollection<RoomKey> rooms)
    {
        if (_p.CurrentRoom() is not { } here) return null;
        IReadOnlyDictionary<RoomKey, int> steps = _p.Distances(here, rooms);
        return steps.Count == 0 ? null : steps.MinBy(kv => kv.Value).Key;
    }

    // Whether the character stands in the room; if not, the walk there is started, or is
    // under way. A walk that ends short is tried again, MaxWalkTries times.
    private bool At(RoomKey target, string what, IReadOnlyDictionary<int, int>? fetch = null)
    {
        if (_p.CurrentRoom() is not { } here)
        {
            Pause("the current room isn't known");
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
                Pause($"the walk to {where} keeps ending short");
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
            Pause($"movement belongs to {busy}");
            return false;
        }
        if (_p.WalkTo(target, fetch ?? NoItems, null, false) is { } refused)
        {
            Pause($"couldn't walk to {where}: {refused}");
            return false;
        }
        _walkingTo = target;
        _doing = $"walking to {where}";
        _p.Log?.Info(QuestTaskTracker.LogCategory, $"Task run: walking to {where}.");
        Publish();
        return false;
    }

    private void StopOwnWalk()
    {
        if (_walkingTo is { } to && (_p.WalkDestination() == to || _p.WalkJourney() == to)) _p.StopWalk("task run: walking elsewhere");
        _walkingTo = null;
    }

    // ----- State ----------------------------------------------------------------------------

    private void Wait(TimeSpan delay, string doing)
    {
        _waitUntil = _p.Now() + delay;
        _doing = doing;
        Publish();
    }

    private void Pause(string reason)
    {
        if (!Running) return;
        EndHunt(reason);
        StopOwnWalk();
        _state = QuestTaskRunState.Paused;
        _reason = reason;
        _tick++;
        _p.Log?.Info(QuestTaskTracker.LogCategory, $"Task run paused: {reason}.");
        Publish();
    }

    private void End(QuestTaskRunState state, string? reason)
    {
        if (!Active) return;
        EndHunt(reason ?? "the run ended");
        StopOwnWalk();
        _state = state;
        _reason = reason;
        _doing = state == QuestTaskRunState.Done ? $"{_task!.Name} turned in" : string.Empty;
        _tick++;
        _p.Log?.Info(QuestTaskTracker.LogCategory, $"Task run {state.ToString().ToLowerInvariant()}: {_task!.Name}{(reason is null ? "" : $" ({reason})")}.");
        Publish();
    }

    private void Publish()
    {
        Status = new QuestTaskRunStatus(_state, _task?.Name ?? string.Empty, _doing, _reason);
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
            _p.Log?.Error(QuestTaskTracker.LogCategory, $"Task run fault while {what}: {ex}");
            End(QuestTaskRunState.Failed, $"{what} failed ({ex.GetType().Name}: {ex.Message}); see the program log");
        }
    }

    private static string Kind(QuestTask task) => task.Kind == QuestTaskKind.Daily ? "daily" : "weekly";
}
