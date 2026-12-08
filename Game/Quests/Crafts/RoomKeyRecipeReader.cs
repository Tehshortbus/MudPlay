using MudPlay.Game.GameData;
using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Crafts;

// Reads a RoomKeyRecipe from a room's command script. Such a script keeps how far the
// sequence has got as a marker item in the room: each line checks for one marker
// (`roomitem`), takes the item typed for (`takeitem`), clears that marker and gives the
// next (`giveitem`). The line that gives the key ends the sequence. Read back from it,
// each step is the one line that leads to the marker the next starts from, until a
// marker more than one line leads to: the start, which every item out of order resets
// to. TB 475 at the Unholy Temple door (Paradigm 1.9.1):
//   put white fang in slot:nomonsters 1093:checkitem 736 1182:roomitem 762:takeitem 736 1095:clearitem 762:message 1096:giveitem 758
//   put black fang in slot:nomonsters 1093:checkitem 737 1182:roomitem 762:takeitem 737 1097:clearitem 762:message 1096:giveitem 762
//   …
//   put red fang in slot:nomonsters 1093:checkitem 740 1182:roomitem 761:takeitem 740 1100:clearitem 761:message 1101:message 1096:giveitem 757:giveitem 762
public static class RoomKeyRecipeReader
{
    // The recipe for key from the rooms its "Obtained From" names a command in, the first
    // whose script makes it; null when none does. script gives a room's command script
    // (its CMD textblock's Action), null for a room with none.
    public static RoomKeyRecipe? Find(int key, string? obtainedFrom, Func<RoomKey, string?> script)
    {
        ArgumentNullException.ThrowIfNull(script);
        foreach (RoomCommandSource source in RoomCommandSourceParser.ParseCell(obtainedFrom))
            foreach ((int map, int number) in source.Rooms)
            {
                RoomKey room = new(map, number);
                if (script(room) is { Length: > 0 } action && Read(key, room, action) is { } recipe) return recipe;
            }
        return null;
    }

    // The recipe a room's script makes key by, or null when it makes it no such way.
    public static RoomKeyRecipe? Read(int key, RoomKey room, string action)
    {
        ArgumentNullException.ThrowIfNull(action);
        List<Move> moves = new();
        foreach (string raw in action.Split('\n'))
        {
            if (raw.Trim().Length == 0) continue;
            QuestScriptLine line = QuestScriptLine.Parse(raw);
            if (line.Command is not { Length: > 0 } command || line.TakenItems.Count != 1) continue;
            int from = line.Steps.Where(s => s.Verb == "roomitem").Select(s => s.Int(0) ?? 0).FirstOrDefault();
            List<int> gives = line.Steps.Where(s => s.Verb == "giveitem" && s.Int(0) is > 0).Select(s => s.Int(0)!.Value).ToList();
            moves.Add(new Move(from, line.TakenItems[0], command, gives, line.Steps.Any(s => s.Verb == "nomonsters")));
        }
        HashSet<int> markers = moves.Select(m => m.From).Where(m => m > 0).ToHashSet();
        int? To(Move m) => m.Gives.FirstOrDefault(markers.Contains) is > 0 and var to ? to : null;

        if (moves.FirstOrDefault(m => m.Gives.Contains(key) && !markers.Contains(key)) is not { } last) return null;
        List<Move> chain = new() { last };
        for (int at = last.From; at > 0 && chain.Count < MaxSteps;)
        {
            List<Move> into = moves.Where(m => To(m) == at && m.From != at)
                .DistinctBy(m => (m.From, m.Item)).ToList();
            if (into.Count != 1 || chain.Any(c => c.From == into[0].From)) break;
            chain.Insert(0, into[0]);
            at = into[0].From;
        }
        return new RoomKeyRecipe(key, room, chain.Select(m => new RoomKeyRecipeStep(m.Item, m.Command)).ToList(),
            chain.Any(m => m.NoMonsters));
    }

    // A sequence longer than this is no recipe a run makes: a script whose markers loop.
    private const int MaxSteps = 20;

    private sealed record Move(int From, int Item, string Command, IReadOnlyList<int> Gives, bool NoMonsters);
}
