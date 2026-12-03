using MudPlay.Game.Quests;
using MudPlay.Models.Profile;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// A board's published quest names (Anomaly's quest book, shipped as
// QuestNames.seed.json): a set exported for that board reads its quests by them,
// below the user's names and the realm's live ones and above the shipped guides'.
public sealed class QuestBoardNamesTests : IDisposable
{
    private readonly string _scratch = Path.Combine(Path.GetTempPath(), "questboard-" + Path.GetRandomFileName());
    private readonly List<string> _sets = new();

    public QuestBoardNamesTests()
    {
        ScratchRoot.Require();
        Directory.CreateDirectory(_scratch);
    }

    public void Dispose()
    {
        foreach (string set in _sets)
        {
            string folder = AppPaths.GameDataSetDir(set);
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        if (Directory.Exists(_scratch)) Directory.Delete(_scratch, recursive: true);
    }

    // A game-data set whose Info names the board it was exported for.
    private string SetFor(string board)
    {
        string set = "board-" + Path.GetRandomFileName();
        _sets.Add(set);
        string folder = AppPaths.GameDataSetDir(set);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Info.json"), $$"""[ { "Custom": "{{board}}", "Legit": 2 } ]""");
        return set;
    }

    private QuestStore StoreOn(string set, QuestDefinition[]? seed = null, string? boardNames = null)
    {
        string seedPath = Path.Combine(_scratch, "seed.json");
        JsonStore.Save(seedPath, (seed ?? Array.Empty<QuestDefinition>()).ToList());
        string namesPath = boardNames ?? Path.Combine(_scratch, "names.json");
        if (boardNames is null)
            File.WriteAllText(namesPath, """
                { "Anomaly": [
                    { "Flag": 126, "From": 1, "To": 5, "Name": "1st Alignment Quest" },
                    { "Flag": 126, "From": 6, "To": 7, "Name": "2nd Alignment Quest" },
                    { "Flag": 210, "From": 0, "To": null, "Name": "Corwick's Job" } ] }
                """);
        QuestStore store = new(seedPath: seedPath, boardNamesPath: namesPath);
        store.OnActiveSetChanged(set);
        return store;
    }

    [Fact]
    public void ABoardsSet_ReadsItsQuestsByTheBoardsNames_ByTheFlagValueTheyStartAt()
    {
        QuestStore store = StoreOn(SetFor("Anomaly"), seed: [new QuestDefinition(210, 0, "TarlChain Seeded")]);

        Assert.Equal("Corwick's Job", store.DisplayName(210, 0, 0));
        Assert.Equal("1st Alignment Quest", store.DisplayName(126, 10, 1));
        Assert.Equal("2nd Alignment Quest", store.DisplayName(126, 20, 6));
        Assert.Equal("", store.DisplayName(126, 30, 8));
        Assert.Equal("Corwick's Job", store.FlagName(210, []));
        Assert.Contains((210, "Corwick's Job"), store.NamedQuests());
    }

    [Fact]
    public void TheRealmsLiveNames_AndTheUsers_RankAboveTheBoards()
    {
        QuestStore store = StoreOn(SetFor("Anomaly"));

        store.ApplyServerNames([new ServerQuestName(210, 0, null, "Corwick's Errand")]);
        Assert.Equal("Corwick's Errand", store.DisplayName(210, 0, 0));
        store.ApplyServerNames([]);
        Assert.Equal("Corwick's Job", store.DisplayName(210, 0, 0));

        store.Save([new QuestDefinition(210, 0, "My Thief Job")]);
        Assert.Equal("My Thief Job", store.DisplayName(210, 0, 0));
    }

    [Fact]
    public void AnotherBoardsSet_TakesNoneOfThem()
    {
        QuestStore store = StoreOn(SetFor("Paradigm"), seed: [new QuestDefinition(210, 0, "Tarl's Chain")]);

        Assert.Equal("Tarl's Chain", store.DisplayName(210, 0, 0));
        Assert.Equal("", store.DisplayName(126, 10, 1));
    }

    // The shipped file, as the client unpacks it, loads and names Anomaly's quests.
    [Fact]
    public void TheShippedNames_LoadForAnomaly()
    {
        string bundled = Path.Combine(_scratch, "bundled");
        AppPaths.ExtractEmbeddedSeeds(bundled);
        QuestStore store = StoreOn(SetFor("Anomaly"), boardNames: Path.Combine(bundled, "QuestNames.seed.json"));

        Assert.Equal("Corwick's Job", store.DisplayName(210, 0, 0));
        Assert.Equal("Kotar: The Price of an Open Gate", store.DisplayName(224, 0, 0));
        Assert.Equal("The Prison Seal", store.DisplayName(127, 60, 31));
        Assert.Equal("Witchunter Badge 2", store.DisplayName(189, 60, 2));
    }
}
