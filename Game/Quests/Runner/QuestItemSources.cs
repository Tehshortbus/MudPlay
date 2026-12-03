using System.Globalization;
using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.Game.Quests.Runner;

// The hand-overs the game data holds for an item outside a quest's own lines, as sources
// a quest run can use (QuestItemSourceKind.Give): an NPC's keyword, asked where the NPC
// stands, or a room's command typed in its room. AppServices and the runner's test world
// bind QuestRunPorts.ItemGives to this.
//
// Left out: a give with no words to type (a greeting, a roll-table line), one that comes
// only on a roll, a purchase (its price isn't an item), one that also moves a quest flag
// (that quest's own step), one that checks for an item it doesn't take, and the
// export-only board and bounty keywords.
public static class QuestItemSources
{
    public static IReadOnlyList<QuestItemSource> Gives(int item, ItemSourceIndex index, Func<int, IReadOnlyList<RoomKey>> monsterRooms)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(monsterRooms);
        List<QuestItemSource> sources = new();
        foreach (ItemGiver giver in index.GiversOf(item))
        {
            string keyword = giver.Keyword.Trim();
            if (keyword.Length == 0 || QuestStepGraph.IsAutoShownKeyword(keyword)
                || int.TryParse(keyword, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)) continue;
            if (giver.Rolled || giver.NeededItems is { Count: > 0 }) continue;
            if (giver.TakenItemId == 0 && !giver.Deterministic) continue;

            string command = giver.Kind == ItemGiverKind.Monster ? $"ask {giver.Name.ToLowerInvariant()} {keyword}" : keyword;
            if (QuestRunPlanner.IsMirrorCommand(command)) continue;
            IReadOnlyList<RoomKey> rooms = giver.Kind == ItemGiverKind.Monster ? monsterRooms(giver.Number)
                : giver.Map > 0 && giver.Room > 0 ? new[] { new RoomKey(giver.Map, giver.Room) }
                : Array.Empty<RoomKey>();
            foreach (RoomKey room in rooms)
            {
                if (sources.Exists(s => s.Room == room && s.Command == command)) continue;
                sources.Add(new QuestItemSource(QuestItemSourceKind.Give, item, room, command, giver.Name,
                    TakesItemId: giver.TakenItemId, TakesCount: Math.Max(1, giver.TakenCount)) { AlsoTakes = giver.AlsoTaken });
            }
        }
        return sources;
    }
}
