using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using MudPlay.Game.Quests;
using Xunit;

namespace MudPlay.Tests;

// On Stock nothing reads a quest flag without sys-god powers, so a quest's own responses
// keep the guide current (user, 2026-12-03): a response only one step prints records that
// step's value wherever it is seen; one several steps share counts only for the step a
// quest run expects. The table is the bundled seed generated from the 1.11p text file.
public sealed class StockQuestResponseWatcherTests
{
    private const string Unique = "You tell the guildmaster about what the messenger said.";
    private const string Shared = "The old sage strokes his beard and nods slowly.";

    private readonly List<IReadOnlyDictionary<int, int>> _recorded = new();
    private bool _onStock = true;

    private StockQuestResponseWatcher Watcher() => new(
        new QuestResponseTable(new (string, IReadOnlyList<(int, int)>)[]
        {
            (Unique, new[] { (126, 2) }),
            (Shared, new[] { (133, 3), (133, 5) }),
        }),
        onStock: () => _onStock, record: _recorded.Add);

    [Fact]
    public void AResponseOnlyOneStepPrints_RecordsThatStep_WithNoRunExpectingIt()
    {
        StockQuestResponseWatcher watcher = Watcher();

        watcher.OnLine("  " + Unique + " ");

        Assert.Equal(2, Assert.Single(_recorded)[126]);
    }

    [Fact]
    public void AResponseStepsShare_CountsOnlyForTheStepARunExpects()
    {
        StockQuestResponseWatcher watcher = Watcher();

        watcher.OnLine(Shared);
        Assert.Empty(_recorded);

        watcher.Expect(133, 4);                 // a step that prints something else
        watcher.OnLine(Shared);
        Assert.Empty(_recorded);

        watcher.Expect(133, 5);
        watcher.OnLine(Shared);
        Assert.Equal(5, Assert.Single(_recorded)[133]);

        watcher.Expect(0, 0);                   // the run's step is over
        watcher.OnLine(Shared);
        Assert.Single(_recorded);
    }

    [Fact]
    public void OffStock_NoResponseIsRecorded()
    {
        _onStock = false;
        StockQuestResponseWatcher watcher = Watcher();

        watcher.OnLine(Unique);

        Assert.Empty(_recorded);
    }

    [Fact]
    public void AMissingSeed_IsAnEmptyTable()
    {
        QuestResponseTable table = QuestResponseTable.Load(Path.Combine(Path.GetTempPath(), "no-such-" + Path.GetRandomFileName()));

        Assert.Equal(0, table.Count);
    }

    // The shipped seed: the wounded messenger's first words start the first good
    // alignment quest (126 to 1), the guildmaster's mark is its second step, and a line
    // that prints only a message is known by that message.
    [Fact]
    public void TheShippedSeed_KnowsStock111psAlignmentQuestResponses()
    {
        QuestResponseTable table = QuestResponseTable.Load(Path.Combine(RepoRoot(), "Defaults", "QuestResponses.stock.seed.json"));

        Assert.True(table.Count > 70, $"only {table.Count} responses");
        Assert.Equal(new[] { (126, 1) },
            table.StepsFor("The wounded messenger says, \"Indeed, I know not how I am going to complete this"));
        Assert.Equal(new[] { (126, 2) }, table.StepsFor(Unique));
        // A step that prints only a message: the third evil alignment tier's start.
        Assert.Equal(new[] { (128, 3) }, table.StepsFor("You renounce your past life, and begin a Life of Destruction!"));
    }

    private static string RepoRoot([CallerFilePath] string here = "") =>
        Path.GetDirectoryName(Path.GetDirectoryName(here)!)!;
}
