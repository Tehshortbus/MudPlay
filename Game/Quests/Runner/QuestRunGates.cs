using MudPlay.Services;

namespace MudPlay.Game.Quests.Runner;

// What a quest run gets before a walk whose only way crosses gates (QuestRunPorts
// .GateWays): each item gate's own item, carried or not, and for a room hazard on
// that way one counter that something gives for certain (the gnomish fish-helm for the
// Black Moat: a gnome hands one over, and a shop sells it), so the walk fetches it and
// its plan may cross the room. Empty when a hazard there has no such counter, or none
// at all: a walk planned through every gate would walk into it unprotected, so the
// walk is asked for as it is, and the walker's refusal names the hazard.
public static class QuestRunGates
{
    public static IReadOnlyList<int> Of(IReadOnlyList<RouteRequirement> requirements, Func<int, bool> certainSource)
    {
        ArgumentNullException.ThrowIfNull(requirements);
        ArgumentNullException.ThrowIfNull(certainSource);
        List<int> items = new();
        foreach (RouteRequirement requirement in requirements)
        {
            if (requirement.Kind != RouteRequirementKind.HazardProtection)
            {
                items.AddRange(requirement.ItemIds.Where(id => id > 0));
                continue;
            }
            if (requirement.Carried) continue;
            int counter = requirement.NoProtection ? 0 : requirement.ItemIds.FirstOrDefault(id => id > 0 && certainSource(id));
            if (counter <= 0) return Array.Empty<int>();
            items.Add(counter);
        }
        return items.Distinct().ToList();
    }

    // The ways a route search found with none open as things stand: the one it would
    // walk, which goes round every gate another way avoids, and the shorter one it set
    // aside as a shortcut when there is one. The search judges a gate avoidable by
    // there being a way round it, whatever that way wants instead: from the Large Hole
    // under the dark-elf city it goes round the hole's rope and grapple by a way that
    // wants a gate key, a glowing key and the slavers' amber talisman (a scratch-realm
    // run, 2026-12-04). A run takes the way whose items it can get (QuestRunner.ChooseWay).
    public static IReadOnlyList<QuestRunWay> Ways(RouteChoice route, Func<int, bool> certainSource)
    {
        ArgumentNullException.ThrowIfNull(route);
        List<QuestRunWay> ways = new();
        if (Of(route.Requirements, certainSource) is { Count: > 0 } items)
            ways.Add(new QuestRunWay(items, route.ClosedGateItems ?? Array.Empty<int>()));
        if (route.ShortcutRequirements is { } shortcut && Of(shortcut, certainSource) is { Count: > 0 } quick)
            ways.Add(new QuestRunWay(quick, Array.Empty<int>()));
        return ways;
    }
}
