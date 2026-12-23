using System.Globalization;
using System.Threading.Tasks;
using MudPlay.Game.Cash;
using MudPlay.Game.Remote;
using MudPlay.Services;

namespace MudPlay.Game.Map;

// A gryphon carries one character, so a leader's party flies only when every member
// can: each asks the keeper themselves, and the keeper refuses one who hasn't stood on
// the roost they ask for or can't pay (GAME_MECHANICS "Gryphon roost flights"). At the
// roost, before the flight is asked for, each follower is asked `@roostcheck <mark>
// <fare>` (RoostCheckHandler answers it). The step is held while they answer; when
// every one says `ok` the party flies, and otherwise the flight is closed to the walk,
// which plans on without it, and the notice names each member and what they lack. A
// member who doesn't answer in the window counts as lacking: flying without them
// would leave them at the roost.
public sealed class PartyRoostCheck
{
    public const string LogCategory = "PartyRoost";

    // Long enough for a member's client to read the line, check and telepath back.
    public static readonly TimeSpan ReplyWindow = TimeSpan.FromSeconds(6);

    private readonly PartyQuestProbe _probe;
    private readonly Func<IReadOnlyList<string>> _followers;
    private readonly Action<string> _assertGate;
    private readonly Action<string> _clearGate;
    private readonly Func<RoomKey, string?> _roomName;
    private readonly LogService? _log;

    private (RoomKey From, RoomKey To)? _asking;
    private readonly Dictionary<(RoomKey From, RoomKey To), PartyTollGate.StepVerdict> _answered = new();

    // Shown in the terminal when a flight is turned down for the party.
    public Action<string>? Notice { get; set; }

    // The last check's outcome, for a bug report.
    public string? LastResult { get; private set; }

    // followers: the joined members a leader takes along; empty when not leading any.
    public PartyRoostCheck(PartyQuestProbe probe, Func<IReadOnlyList<string>> followers,
        Action<string> assertGate, Action<string> clearGate, Func<RoomKey, string?> roomName, LogService? log = null)
    {
        _probe = probe ?? throw new ArgumentNullException(nameof(probe));
        _followers = followers ?? throw new ArgumentNullException(nameof(followers));
        _assertGate = assertGate ?? throw new ArgumentNullException(nameof(assertGate));
        _clearGate = clearGate ?? throw new ArgumentNullException(nameof(clearGate));
        _roomName = roomName ?? throw new ArgumentNullException(nameof(roomName));
        _log = log;
    }

    public string? DescribePending() => _asking is { } a ? $"asking the party about the flight {a.From} → {a.To}" : null;

    // At the step that asks for the flight. Hold while the party is asked (the gate is
    // up; its clearing re-drives the step, which then gets the answer).
    public PartyTollGate.StepVerdict BeforeFlight(in BoatPassage flight)
    {
        if (!flight.IsFlight) return PartyTollGate.StepVerdict.Go;
        (RoomKey, RoomKey) key = (flight.DockRoom, flight.ArrivalRoom);
        if (_answered.Remove(key, out PartyTollGate.StepVerdict answer)) return answer;
        if (_asking is not null) return PartyTollGate.StepVerdict.Hold;

        IReadOnlyList<string> followers = _followers();
        if (followers.Count == 0) return PartyTollGate.StepVerdict.Go;
        if (flight.Requires is null && flight.FareCopper <= 0) return PartyTollGate.StepVerdict.Go;

        _asking = key;
        string place = PlaceOf(in flight);
        int mark = flight.Requires?.Ability ?? 0;
        _log?.Info(LogCategory, $"asking {string.Join(", ", followers)} whether they can fly to {place} "
            + $"(@roostcheck {mark} {flight.FareCopper})");
        _assertGate($"asking the party whether they can fly to {place}");
        _ = AskAsync(key, mark, flight.FareCopper, place);
        return PartyTollGate.StepVerdict.Hold;
    }

    private async Task AskAsync((RoomKey From, RoomKey To) key, int mark, long fare, string place)
    {
        PartyTollGate.StepVerdict verdict = PartyTollGate.StepVerdict.Closed;
        try
        {
            PartyQuestProbe.Result<string> result = await _probe.QueryRoostAsync(mark, fare, ReplyWindow).ConfigureAwait(true);
            List<string> lacking = new();
            foreach ((string member, string said) in result.Answers)
                if (!said.Equals("ok", StringComparison.OrdinalIgnoreCase))
                    lacking.Add($"{member}: {Lack(said, place)}");
            foreach (string member in result.Unanswered)
                lacking.Add($"{member}: no answer");

            if (lacking.Count == 0)
            {
                verdict = PartyTollGate.StepVerdict.Go;
                LastResult = $"flight to {place}: every member can take it";
            }
            else
            {
                LastResult = $"flight to {place} not taken: {string.Join("; ", lacking)}";
                Notice?.Invoke(LastResult);
            }
            _log?.Info(LogCategory, LastResult);
        }
        catch (Exception ex)
        {
            LastResult = $"flight to {place}: the check failed ({ex.Message}); not taken";
            _log?.Warn(LogCategory, LastResult);
        }
        finally
        {
            _answered[key] = verdict;
            _asking = null;
            _clearGate("the party answered the roost check");
        }
    }

    // A member's answer as the notice words it: "hasn't stood on <roost>", "short 4 platinum".
    private static string Lack(string said, string place) =>
        string.Join(", ", said.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => part switch
            {
                "no mark" => $"hasn't stood on {place}",
                "mark unknown" => $"their mark for {place} isn't known",
                "purse unknown" => "their purse isn't known",
                _ when part.StartsWith("short ", StringComparison.Ordinal)
                    && long.TryParse(part[6..], NumberStyles.None, CultureInfo.InvariantCulture, out long copper)
                    => $"short {CurrencyFormat.Full(copper)}",
                _ => part,
            }));

    private string PlaceOf(in BoatPassage flight) =>
        flight.Place.Length > 0 ? flight.Place : _roomName(flight.ArrivalRoom) ?? flight.ArrivalRoom.ToString();
}
