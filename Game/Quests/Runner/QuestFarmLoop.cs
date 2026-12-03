using MudPlay.Game.Map;

namespace MudPlay.Game.Quests.Runner;

// A loop of the game data's that farms an item: it is named for the item ("Elder Grove
// Darkwood Ring Loop", "Black Star Key Gather Loop") and its circuit passes through rooms
// the item's droppers turn up in. A quest run that has to hunt the item walks to the
// loop, hands the walking to the loop engine, and stops it once the item is in the pack
// (QuestRunner.FarmOn). Rooms is the circuit, any room of which is a place to join it.
// Droppers are the item's droppers the circuit meets, by name; DropPercent the best
// chance among them.
public sealed record QuestFarmLoop(string Name, IReadOnlyList<RoomKey> Rooms, IReadOnlyList<string> Droppers, int DropPercent)
{
    // The loops named for an item that pass where its droppers turn up, most of their
    // rooms first. The name has to hold the item's as whole words, so "Black Star Key Loop
    // 2" is the black star key's and no other key's. droppers gives each dropper's name,
    // its chance and the rooms it turns up in (lairs and the rooms it wanders).
    public static IReadOnlyList<QuestFarmLoop> Find(
        string itemName,
        IEnumerable<(string Name, IReadOnlyList<RoomKey> Rooms)> loops,
        IReadOnlyList<(string Name, int Percent, IReadOnlyCollection<RoomKey> Rooms)> droppers)
    {
        ArgumentNullException.ThrowIfNull(itemName);
        ArgumentNullException.ThrowIfNull(loops);
        ArgumentNullException.ThrowIfNull(droppers);
        List<(QuestFarmLoop Loop, int Met)> found = new();
        if (itemName.Trim().Length == 0) return Array.Empty<QuestFarmLoop>();
        foreach ((string name, IReadOnlyList<RoomKey> rooms) in loops)
        {
            if (!NamedFor(name, itemName) || rooms.Count == 0) continue;
            HashSet<RoomKey> circuit = rooms.ToHashSet();
            var met = droppers.Where(d => d.Percent > 0 && d.Rooms.Any(circuit.Contains)).ToList();
            if (met.Count == 0) continue;
            found.Add((new QuestFarmLoop(name, rooms.Distinct().ToList(),
                    met.Select(d => d.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList(), met.Max(d => d.Percent)),
                met.Sum(d => d.Rooms.Count(circuit.Contains))));
        }
        return found.OrderByDescending(f => f.Met).ThenBy(f => f.Loop.Name, StringComparer.OrdinalIgnoreCase).Select(f => f.Loop).ToList();
    }

    // Whether a loop's name holds an item's as whole words.
    public static bool NamedFor(string loopName, string itemName)
    {
        ArgumentNullException.ThrowIfNull(loopName);
        ArgumentNullException.ThrowIfNull(itemName);
        return itemName.Trim().Length > 0 && HasWords(loopName, itemName.Trim());
    }

    private static bool HasWords(string text, string words)
    {
        for (int at = text.IndexOf(words, StringComparison.OrdinalIgnoreCase); at >= 0;
             at = text.IndexOf(words, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            int end = at + words.Length;
            if ((at == 0 || !char.IsLetterOrDigit(text[at - 1])) && (end == text.Length || !char.IsLetterOrDigit(text[end])))
                return true;
        }
        return false;
    }
}
