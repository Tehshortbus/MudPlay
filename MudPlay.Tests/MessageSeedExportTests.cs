using System;
using System.Collections.Generic;
using System.IO;
using MudPlay.Game.Conditions;
using MudPlay.Models.GameData;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// The shipped message records carry the realm's own lines, as the game data exports them
// (Stock v1.11p, Paradigm 1.9.2), so a set exported without a Messages table reads
// the same conditions as one with it. Each case is a line the records once had wrong.
public sealed class MessageSeedExportTests : IDisposable
{
    private const string StockSeed = "Messages.stock.seed.json";
    private const string ParadigmSeed = "Messages.paradigm.seed.json";

    private readonly ServerFeed _feed = new();
    private readonly string _dir;

    public MessageSeedExportTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "mudplay-seed-export-" + Path.GetRandomFileName());
        AppPaths.ExtractEmbeddedSeeds(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* temp cleanup */ }
    }

    private ConditionTracker TrackerOver(string seedFile)
    {
        var store = new MessageStore();
        foreach (MessageRecord r in JsonStore.Load<List<MessageRecord>>(Path.Combine(_dir, seedFile)) ?? new())
            store.Messages.Add(r);
        var tracker = new ConditionTracker(store);
        tracker.AttachLineExtractor(_feed.Lines);
        return tracker;
    }

    // Runed cape (#867) prints the realm's own lines; its record had another wording
    // for both, so the cape's surge was never read.
    [Fact]
    public void TheRunedCape_IsReadFromItsSurgeToItsFade()
    {
        using ConditionTracker tracker = TrackerOver(StockSeed);

        _feed.Line("Eldritch power surges within you!");
        Assert.True(tracker.IsActiveByName("runed cape"));

        _feed.Line("The surge fades away!");
        Assert.False(tracker.IsActiveByName("runed cape"));
    }

    // The white potion carries protection from evil only; its record had a drug's
    // lines and a confusion.
    [Fact]
    public void TheWhitePotion_ProtectsFromEvil_AndConfusesNoOne()
    {
        using ConditionTracker tracker = TrackerOver(ParadigmSeed);

        _feed.Line("You are protected from evil!!");
        Assert.True(tracker.IsActiveByName("white potion"));
        Assert.False(tracker.IsConfused);

        _feed.Line("Your protection from evil returns to normal.");
        Assert.False(tracker.IsActiveByName("white potion"));
    }

    // Webstorm (#5139) is a hold the records had no lines for.
    [Fact]
    public void Webstorm_HoldsUs_UntilTheWebbingMeltsAway()
    {
        using ConditionTracker tracker = TrackerOver(ParadigmSeed);

        _feed.Line("You are entangled in dark webbing!");
        Assert.True(tracker.IsMovementPrevented);

        _feed.Line("The dark webbing melts away.");
        Assert.False(tracker.IsMovementPrevented);
    }
}
