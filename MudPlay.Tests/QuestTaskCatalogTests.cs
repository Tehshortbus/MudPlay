using MudPlay.Game.Map;
using MudPlay.Game.Quests.Tasks;
using Xunit;

namespace MudPlay.Tests;

// Anomaly's task givers are read from their notes in the game data (GAME_MECHANICS
// "Anomaly daily and weekly tasks"): the dialogue block keys `daily`, `weekly` and each
// task to an empty block, and the note is the block before it.
public sealed class QuestTaskCatalogTests
{
    [Fact]
    public void AGiversNotes_AreItsTasks_InTheOrderItListsThem_WithGoalsTurnInAndReward()
    {
        using QuestTaskWorld world = new();

        QuestTaskGiver giver = Assert.Single(QuestTaskCatalog.Read(world.Cache));

        Assert.Equal(("Noble Paladin Winterhawk", new RoomKey(1, 254), 1, 14),
            (giver.Name, giver.Room!.Value, giver.LevelFrom, giver.LevelTo));
        Assert.Equal(new[] { (1, "Vermin Control"), (2, "Road Patrol"), (3, "Smuggler Investigation"), (4, "Healer's Supplies") },
            giver.Dailies.Select(t => (t.Number, t.Name)));
        QuestTask vermin = giver.Dailies[0];
        Assert.Equal(QuestTaskKind.Daily, vermin.Kind);
        Assert.Equal(new[] { ("giant rats killed", 25), ("Greater Rat defeated", 1) }, vermin.Goals.Select(g => (g.Label, g.Count)));
        Assert.StartsWith("Go to Sewer Tunnel, Dead End (1/756)", vermin.Goals[1].How);
        Assert.Equal(new RoomKey(1, 254), vermin.TurnIn);
        Assert.Equal("50 gold, 20% of a level in experience, a 20% chance of a wooden box", vermin.Reward);
        Assert.Equal(("Champion of the Labyrinth", QuestTaskKind.Weekly), (giver.Weekly!.Name, giver.Weekly.Kind));
        Assert.True(giver.IsFor(14));
        Assert.False(giver.IsFor(15));
    }

    // Stock's and Paradigm's data have no givers: no tasks, and the tracker stays idle.
    [Fact]
    public void DataWithNoGivers_HasNoTasks()
    {
        using QuestTaskWorld world = new(withTasks: false);

        Assert.Empty(QuestTaskCatalog.Read(world.Cache));
        Assert.False(world.Tracker.HasTasks);
        world.Tracker.Refresh("a test");
        Assert.Empty(world.Sent);
    }
}
