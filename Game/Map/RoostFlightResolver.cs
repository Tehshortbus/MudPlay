using System.Collections.Generic;
using MudPlay.Services;

namespace MudPlay.Game.Map;

// Reads the gryphon flights a roost keeper's greet offers (GAME_MECHANICS "Gryphon
// roost flights"). A keeper lists `fly <roost>` keywords, each pointing at a block of
// one line: `checkability <mark> 1 <msg>:price <fare> <msg>:text …:delay 1:…:teleport
// <room> <map>`. The mark is the ability standing on that roost grants, so a
// character flies only to a roost they have stood on; the line from the roost the
// fares are free at has no `price`, and the line back to it no `checkability`.
//
// A line is read as a flight only when it carries nothing but those steps: any other
// directive (a monster alive somewhere, a random landing) makes the flight something
// else, which the greet-teleport reading handles or leaves out. A greet is a keeper's
// only when at least one of its flights asks for a mark, so an NPC whose plain
// `text:teleport` sends a character on (the greet teleports) is never read as one.
// The graph then keeps only flights that land on a roost (RoomGraphManager).
public static class RoostFlightResolver
{
    // One flight: the `ask <keeper> <keyword>` command, where it lands, the mark it
    // asks for (null for the way back to the free roost), its fare in copper and how
    // long the flight takes in seconds (its `delay` steps added up).
    public readonly record struct RoostFlight(
        string Command, RoomKey Landing, AbilityGate? Mark, long FareCopper, int TripSeconds);

    private const int MaxDepth = 40;

    public static IReadOnlyList<RoostFlight> Resolve(TBInfoStore store, int greetNumber, string? keeperName)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (greetNumber <= 0) return [];

        string noun = GuardDoorCommandResolver.AskTarget(keeperName);
        if (noun.Length == 0) return [];

        TBInfoEntry? greet = GuardDoorCommandResolver.ResolveGreetBlock(store, greetNumber, new HashSet<int>());
        if (greet is null || string.IsNullOrEmpty(greet.Action)) return [];

        List<RoostFlight> flights = new();
        HashSet<RoomKey> landings = new();
        Dictionary<int, RoostFlight?> byBlock = new();
        bool asksForAMark = false;

        foreach (string raw in greet.Action.Split('\n'))
        {
            string line = raw.Trim();
            int colon = line.IndexOf(':');
            if (colon < 0) continue;

            string keyword = GuardDoorCommandResolver.CleanKeyword(line[..colon]);
            if (keyword.Length == 0) continue;
            int pointer = GuardDoorCommandResolver.LeadingInt(line[(colon + 1)..]);
            if (pointer <= 0) continue;

            // A keeper lists a dozen aliases for each roost; the first keyword names it.
            if (!byBlock.TryGetValue(pointer, out RoostFlight? read))
                byBlock[pointer] = read = ReadFlight(store, pointer, $"ask {noun} {keyword}");
            if (read is not { } flight || !landings.Add(flight.Landing)) continue;

            flights.Add(flight);
            if (flight.Mark is not null) asksForAMark = true;
        }
        return asksForAMark ? flights : [];
    }

    private static RoostFlight? ReadFlight(TBInfoStore store, int number, string command)
    {
        HashSet<int> visited = new();
        int depth = 0;
        while (number > 0 && depth++ < MaxDepth && visited.Add(number))
        {
            TBInfoEntry? entry = store.GetEntry(number);
            if (entry is null) return null;
            if (string.IsNullOrEmpty(entry.Action))
            {
                number = entry.LinkTo;
                continue;
            }

            string[] lines = entry.Action.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return lines.Length == 1 ? ReadLine(lines[0], command) : null;
        }
        return null;
    }

    private static RoostFlight? ReadLine(string line, string command)
    {
        AbilityGate? mark = null;
        long fare = 0;
        int seconds = 0;
        RoomKey? landing = null;

        foreach (string raw in line.Split(':'))
        {
            string token = raw.Trim();
            if (token.Length == 0) continue;
            if (landing is not null) return null; // nothing may follow the teleport

            if (token.StartsWith("checkability ", StringComparison.OrdinalIgnoreCase))
            {
                string[] args = token[13..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (mark is not null || args.Length < 2
                    || !int.TryParse(args[0], out int ability) || !int.TryParse(args[1], out int min) || ability <= 0)
                    return null;
                mark = new AbilityGate(ability, min);
            }
            else if (token.StartsWith("price ", StringComparison.OrdinalIgnoreCase))
            {
                int amount = GuardDoorCommandResolver.FirstIntAfter(token, "price ");
                if (amount > 0) fare += amount * GreetTeleportResolver.CopperWorthOf(token);
            }
            else if (token.StartsWith("delay ", StringComparison.OrdinalIgnoreCase))
                seconds += GuardDoorCommandResolver.FirstIntAfter(token, "delay ");
            else if (token.StartsWith("text ", StringComparison.OrdinalIgnoreCase)) { }
            else if (TBInfoTeleportResolver.TryParseTeleport(token, out RoomKey dest))
                landing = dest;
            else
                return null;
        }
        return landing is { } at ? new RoostFlight(command, at, mark, fare, seconds) : null;
    }
}
