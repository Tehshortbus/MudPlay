using System;
using System.Collections.Generic;
using System.IO;
using MudPlay.Game.Conditions;
using MudPlay.Models.GameData;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// The weeping horror's wail (Paradigm #5601) against the shipped message records. Its
// applied line holds the paralysis line "You are paralyzed", so with no record of its
// own it latched paralyzed (#327, #5110) and yellow fungus (#249), which also stop
// attacks: the priest's between-round heals were held through the fear and the
// party died (death logs 2026-12-20). The wail carries HoldPerson, accuracy and
// spellcasting abilities only, so it holds and stops nothing else.
public sealed class WailSeedTests : IDisposable
{
    private const string ParadigmSeed = "Messages.paradigm.seed.json";

    // The game's output, fed the way the client receives it.
    private readonly ServerFeed _feed = new();

    private readonly string _dir;

    public WailSeedTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "mudplay-wail-seed-" + Path.GetRandomFileName());
        AppPaths.ExtractEmbeddedSeeds(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* temp cleanup */ }
    }

    private ConditionTracker TrackerOver(string seedFile, out List<MessageRecord> applied)
    {
        var store = new MessageStore();
        foreach (MessageRecord r in JsonStore.Load<List<MessageRecord>>(Path.Combine(_dir, seedFile)) ?? new())
            store.Messages.Add(r);
        var tracker = new ConditionTracker(store);
        tracker.AttachLineExtractor(_feed.Lines);
        List<MessageRecord> seen = new();
        tracker.ConditionApplied += seen.Add;
        applied = seen;
        return tracker;
    }

    [Fact]
    public void TheWeepingHorrorsWail_HoldsUs_WithoutStoppingAttacks_UntilTheFearPasses()
    {
        using ConditionTracker tracker = TrackerOver(ParadigmSeed, out List<MessageRecord> applied);

        _feed.Line("The big weeping horror shrieks mournfully!");
        _feed.Line("You are paralyzed with fear!");

        Assert.True(tracker.IsMovementPrevented);
        Assert.False(tracker.IsAttackPrevented);
        MessageRecord wail = Assert.Single(applied);
        Assert.Equal("wail", wail.Name);
        Assert.Contains(wail.Links!, l => l.Table == "Spells" && l.Number == 5601);

        _feed.Line("You don't feel quite so afraid anymore.");

        Assert.False(tracker.IsMovementPrevented);
        Assert.False(tracker.IsActiveByName("wail"));
    }

    // The paralysis line on its own is still a paralysis: the wail's longer line
    // shadows it only where it is part of that line.
    [Fact]
    public void ThePlainParalysisLine_StillHoldsAndStopsAttacks()
    {
        using ConditionTracker tracker = TrackerOver(ParadigmSeed, out List<MessageRecord> applied);

        _feed.Line("Your muscles begin to seize up!");
        _feed.Line("You are paralyzed!");

        Assert.True(tracker.IsMovementPrevented);
        Assert.True(tracker.IsAttackPrevented);
        Assert.DoesNotContain(applied, r => r.Name == "wail");
    }
}
