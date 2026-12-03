using System;
using System.Collections.Generic;

namespace MudPlay.Game.Quests;

// A quest's shelf and what put it there, in words for the card ("level 40",
// "needs quest token to start", "EvilQuest started").
public sealed record QuestShelving(QuestShelf Shelf, IReadOnlyList<string> Reasons)
{
    // complete: the quest is marked done. ineligible: the character's class, race or
    // alignment-path choice rules it out (QuestEligibilityResolver), with why.
    // lockedBy: the flags whose holder can't start it (CrawledQuest.LockedBy).
    // flagValue: the character's last read of a flag (null when never read), so a lock
    // counts only on a flag the game has shown the character holds, and a quest whose
    // own flag is already set has been started and can't be locked out of.
    // startItems: what the quest's first step needs on hand, with carried telling
    // whether the character has it. level 0 is an unknown level and gates nothing.
    public static QuestShelving Classify(
        int flag,
        bool complete,
        bool ineligible,
        string? ineligibleWhy,
        IReadOnlyList<int>? lockedBy,
        Func<int, int?> flagValue,
        Func<int, string> flagName,
        int requiredLevel,
        int level,
        IReadOnlyList<string> startItems,
        Func<string, bool> carried)
    {
        ArgumentNullException.ThrowIfNull(flagValue);
        ArgumentNullException.ThrowIfNull(flagName);
        ArgumentNullException.ThrowIfNull(startItems);
        ArgumentNullException.ThrowIfNull(carried);

        if (complete) return new QuestShelving(QuestShelf.Done, Array.Empty<string>());

        var locked = new List<string>();
        if (ineligible) locked.Add(string.IsNullOrWhiteSpace(ineligibleWhy) ? "not for this character" : ineligibleWhy);
        bool started = flagValue(flag) is > 0;
        if (!started && lockedBy is not null)
            foreach (int other in lockedBy)
                if (flagValue(other) is > 0) locked.Add($"{flagName(other)} started");
        if (locked.Count > 0) return new QuestShelving(QuestShelf.LockedOut, locked);

        var notYet = new List<string>();
        if (level > 0 && requiredLevel > level) notYet.Add($"level {requiredLevel}");
        if (!started)
            foreach (string item in startItems)
                if (!carried(item)) notYet.Add($"needs {item} to start");
        return notYet.Count > 0
            ? new QuestShelving(QuestShelf.NotYet, notYet)
            : new QuestShelving(QuestShelf.Available, Array.Empty<string>());
    }
}
