using System;
using System.Collections.Generic;
using MudPlay.Game.Quests;
using Xunit;

namespace MudPlay.Tests;

// The Quest Status tab's shelves (user, 2026-12-02): Available, Not yet (a level, an
// item to start), Locked out (a quest that shuts this one was started, or one not for
// the character the user chose to list) and Done.
public sealed class QuestShelvingTests
{
    private readonly Dictionary<int, int> _reads = new();

    private QuestShelving Shelve(bool complete = false, bool ineligible = false, IReadOnlyList<int>? lockedBy = null,
        int requiredLevel = 0, int level = 20, IReadOnlyList<string>? startItems = null, string? carried = null) =>
        QuestShelving.Classify(126, complete, ineligible, ineligible ? "not for your class" : null, lockedBy,
            flag => _reads.TryGetValue(flag, out int v) ? v : null, flag => $"Flag{flag}",
            requiredLevel, level, startItems ?? Array.Empty<string>(),
            item => string.Equals(item, carried, StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void ADoneQuestIsDone_WhateverElseHolds()
    {
        _reads[127] = 3;
        Assert.Equal(QuestShelf.Done, Shelve(complete: true, ineligible: true, lockedBy: [127], requiredLevel: 90).Shelf);
    }

    // The alignment paths: starting Neutral (127) shuts Good (126), but only on a read
    // of the flag that shows it held, and never for a Good quest already started.
    [Fact]
    public void AHeldLockingFlag_LocksTheQuestOut_UnlessItsOwnFlagIsStarted()
    {
        Assert.Equal(QuestShelf.Available, Shelve(lockedBy: [127, 128]).Shelf);

        _reads[127] = 0;
        Assert.Equal(QuestShelf.Available, Shelve(lockedBy: [127, 128]).Shelf);

        _reads[127] = 4;
        QuestShelving locked = Shelve(lockedBy: [127, 128]);
        Assert.Equal(QuestShelf.LockedOut, locked.Shelf);
        Assert.Equal(["Flag127 started"], locked.Reasons);

        _reads[126] = 2;
        Assert.Equal(QuestShelf.Available, Shelve(lockedBy: [127, 128]).Shelf);
    }

    [Fact]
    public void AQuestNotForTheCharacter_IsLockedOut_WithWhy()
    {
        QuestShelving s = Shelve(ineligible: true);
        Assert.Equal(QuestShelf.LockedOut, s.Shelf);
        Assert.Equal(["not for your class"], s.Reasons);
    }

    [Fact]
    public void ALevelAboveTheCharacters_IsNotYet_AndAnUnknownLevelGatesNothing()
    {
        QuestShelving s = Shelve(requiredLevel: 40, level: 20);
        Assert.Equal(QuestShelf.NotYet, s.Shelf);
        Assert.Equal(["level 40"], s.Reasons);
        Assert.Equal(QuestShelf.Available, Shelve(requiredLevel: 40, level: 40).Shelf);
        Assert.Equal(QuestShelf.Available, Shelve(requiredLevel: 40, level: 0).Shelf);
    }

    // An item the first step needs is only wanted to start: carried, or the quest
    // already under way, it holds nothing back.
    [Fact]
    public void AStartItemNotCarried_IsNotYet_UntilCarriedOrStarted()
    {
        QuestShelving s = Shelve(startItems: ["quest token"]);
        Assert.Equal(QuestShelf.NotYet, s.Shelf);
        Assert.Equal(["needs quest token to start"], s.Reasons);
        Assert.Equal(QuestShelf.Available, Shelve(startItems: ["quest token"], carried: "Quest Token").Shelf);

        _reads[126] = 1;
        Assert.Equal(QuestShelf.Available, Shelve(startItems: ["quest token"]).Shelf);
    }
}
