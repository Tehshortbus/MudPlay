using System;
using System.Collections.Generic;

namespace MudPlay.ViewModels.CharacterWorkshop;

// One checkbox line of a quest's auto-draft (QuestTextFormatter.DraftLines). Order is
// the give-step it belongs to: the flag value that proves it done, and for a gather line
// the value of the step it fetches for. Line is its markdown.
//
// Commands is every way the data words the line's command: the one Line shows, the other
// words an NPC answers the same (`favour`, `favor`), and the commands of the steps the
// draft folded into this one, which set the same value or bring the same item (`cut
// mushrooms`, `harvest mushrooms`). A written guide may use any of them.
//
// Fetches is what a gather line brings: each item, the name a guide calls it by and how
// many the step it fetches for takes (0 when the data at hand doesn't say, and the pack
// can't show it fetched). A gather line moves no flag, so the pack is what shows it
// done. Takes is what a gather line hands over for those (a trade): the fetch of what
// it takes is done once this one is. Needs is what a step that moves the flag wants on
// hand, taken or only checked, written the same way.
internal sealed record QuestDraftLine(int Order, string Line)
{
    public IReadOnlyList<string> Commands { get; init; } = Array.Empty<string>();
    public IReadOnlyList<(int Item, string Name, int Count)> Fetches { get; init; } = Array.Empty<(int, string, int)>();
    public IReadOnlyList<int> Takes { get; init; } = Array.Empty<int>();
    public IReadOnlyList<(int Item, string Name, int Count)> Needs { get; init; } = Array.Empty<(int, string, int)>();
}
