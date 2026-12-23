using System.Linq;
using MudPlay.Game.Map;
using MudPlay.Game.Quests.Tasks;
using Xunit;
using static MudPlay.Tests.QuestTaskWorld;

namespace MudPlay.Tests;

// How a task goal's directions, worded as Anomaly's notes word them, become what a run
// does: the monsters a kill counts and where, a boss's room and call, a command and its
// rooms, or nothing the run can do.
public sealed class QuestTaskGoalPlannerTests : System.IDisposable
{
    private readonly QuestTaskWorld _w = new();

    public void Dispose() => _w.Dispose();

    private QuestTaskGoalPlan Plan(string label, int count, string how) =>
        QuestTaskGoalPlanner.Plan(new QuestTaskGoalNote(label, count, how), _w.Cache, area =>
            _w.Graph.Rooms.Where(r => r.Name == area || r.Name.StartsWith(area + ",", System.StringComparison.Ordinal))
                .Select(r => r.Key).ToList());

    // "Kill thieves anywhere": the plural's monster, wherever it stands; a name the data
    // has no monster for (clawed beast men) is left out.
    [Fact]
    public void AKillAnywhere_CountsTheNamedMonsters_ByTheirSingular()
    {
        QuestTaskGoalPlan thieves = Plan("thieves killed", 15, "Kill thieves anywhere; most of them are in the smugglers' den under the Silvermere docks.");
        QuestTaskGoalPlan wolves = Plan("wolfmen and beast men killed", 20, "Kill wolfmen or clawed beast men anywhere; they hunt the Blackwood Forest south of Arlysia.");

        Assert.Equal(QuestTaskGoalKind.Kill, thieves.Kind);
        Assert.Equal(new[] { Thief }, thieves.Monsters);
        Assert.Empty(thieves.Rooms);
        Assert.Equal(new[] { Wolfman }, wolves.Monsters);
    }

    // "every <area> room counts": the hunt keeps to the area's rooms, "any monsters" counting.
    [Fact]
    public void AKillInAnArea_HuntsTheAreasRooms()
    {
        QuestTaskGoalPlan rats = Plan("giant rats killed", 25, "Kill giant rats anywhere in the sewers under Silvermere; every Sewer Tunnel room counts.");
        QuestTaskGoalPlan road = Plan("monsters killed on the Darkwood Forest main road", 25,
            "Kill any monsters on the main road through the Darkwood Forest, east of Silvermere's town gates; every Darkwood Forest, Main Road room counts.");

        Assert.Equal(new[] { GiantRat }, rats.Monsters);
        Assert.Equal(new[] { Sewer, SewerBend, SewerDrain, DeadEnd }, rats.Rooms.OrderBy(r => r.Room));
        Assert.Equal(QuestTaskGoalKind.Kill, road.Kind);
        Assert.Empty(road.Monsters);
        Assert.Equal(new[] { Road, RoadEast }, road.Rooms.OrderBy(r => r.Room));
    }

    // A boss: its room from the note, the call when there is one; a note naming no room
    // leaves the room to the data's placement of the boss, and no call.
    [Fact]
    public void ABoss_GoesToItsRoom_AndCallsItWhenTheNoteSaysHow()
    {
        QuestTaskGoalPlan rat = Plan("Greater Rat defeated", 1, "Go to Sewer Tunnel, Dead End (1/756); if it is not there, type CALL RAT. Defeat the Greater Rat.");
        QuestTaskGoalPlan champion = Plan("minotaur champion defeated", 1,
            "Find it at Crystal-Studded Cavern, Southern End (1/2124); it cannot be called. Defeat the minotaur champion.");
        QuestTaskGoalPlan nowhere = Plan("Greater Rat defeated", 1, "Defeat the Greater Rat. It sleeps in a cave - attack it to wake it. It cannot be called.");

        Assert.Equal((QuestTaskGoalKind.Boss, "call rat"), (rat.Kind, rat.Call));
        Assert.Equal(new[] { GreaterRat }, rat.Monsters);
        Assert.Equal(new[] { DeadEnd }, rat.Rooms);
        Assert.Equal((QuestTaskGoalKind.Boss, (string?)null), (champion.Kind, champion.Call));
        Assert.Equal(new[] { Cavern }, champion.Rooms);
        Assert.Equal((QuestTaskGoalKind.Boss, (string?)null), (nowhere.Kind, nowhere.Call));
        Assert.Equal(new[] { GreaterRat }, nowhere.Monsters);
        Assert.Empty(nowhere.Rooms);
    }

    // A command: the words in capitals, typed in the rooms listed, or in the area's.
    [Fact]
    public void ACommand_IsTypedInItsRooms()
    {
        QuestTaskGoalPlan desk = Plan("smugglers' desk searched", 1, "Type SEARCH DESK in Large Office (9/223).");
        QuestTaskGoalPlan crates = Plan("warehouses searched", 2,
            "Type SEARCH CRATES in any of Large Office (9/223), Sleeping Quarters (9/218). Search the crates in five different warehouses.");
        QuestTaskGoalPlan scrape = Plan("fungus samples scraped", 3, "Type SCRAPE FUNGUS in different rooms of the sewers; every Sewer Tunnel room counts.");

        Assert.Equal((QuestTaskGoalKind.Interact, "search desk"), (desk.Kind, desk.Command));
        Assert.Equal(new[] { Office }, desk.Rooms);
        Assert.Equal(new[] { Office, Quarters }, crates.Rooms);
        Assert.Equal(("scrape fungus", 4), (scrape.Command, scrape.Rooms.Count));
    }

    // A count of what is carried: the command is typed in the rooms the Items table says
    // it gives in, with the item the note says to buy.
    [Fact]
    public void AGatherOfWhatIsCarried_IsTypedWhereTheDataSaysItGives()
    {
        QuestTaskGoalPlan apples = Plan("apples carried", 10,
            "Buy a wooden ladder at the General Store (1/334), carry it to Woodard's Orchards and type CLIMB APPLE TREE to pick apples.");

        Assert.Equal((QuestTaskGoalKind.Gather, "climb apple tree"), (apples.Kind, apples.Command));
        Assert.Equal(new[] { Orchard, OrchardEdge }, apples.Rooms);
        Assert.Equal(new[] { Ladder }, apples.Carry);
    }

    // With no data placing the command, or no command to type, the goal is the player's.
    [Fact]
    public void DirectionsWithNoWayToFollow_AreThePlayers()
    {
        using QuestTaskWorld bare = new(withOrchard: false);
        QuestTaskGoalPlan apples = QuestTaskGoalPlanner.Plan(new QuestTaskGoalNote("apples carried", 10,
            "Buy a wooden ladder at the General Store (1/334), carry it to Woodard's Orchards and type CLIMB APPLE TREE to pick apples."),
            bare.Cache, _ => System.Array.Empty<RoomKey>());
        QuestTaskGoalPlan pies = Plan("pies carried", 3, "Bake three pies for Mother Woodard.");

        Assert.Equal(QuestTaskGoalKind.Unsupported, apples.Kind);
        Assert.Equal(QuestTaskGoalKind.Unsupported, pies.Kind);
    }

    // Three records are named minotaur champion: the one the cavern places, its woken form
    // summoned there, and an unrelated one summoned on the road. A note that says where
    // they gather keeps those found there (Temple Intelligence's dark monks, one of whom
    // walks Rhudaur's streets; user, 2026-12-23); one that names no place, or a place none
    // of them is found in, keeps them all.
    [Fact]
    public void ANameSeveralRecordsShare_KeepsThoseWhereTheNoteSaysTheyGather()
    {
        System.Collections.Generic.IEnumerable<RoomKey> Found(int monster) => _w.Search.LairRooms(monster)
            .Concat(_w.Search.QuestKillRooms().TryGetValue(monster, out System.Collections.Generic.IReadOnlyList<RoomKey>? rooms) ? rooms : []);
        QuestTaskGoalPlan Kill(string how) =>
            QuestTaskGoalPlanner.Plan(new QuestTaskGoalNote("minotaur champions killed", 2, how), _w.Cache, area =>
                _w.Graph.Rooms.Where(r => r.Name == area || r.Name.StartsWith(area + ",", System.StringComparison.Ordinal))
                    .Select(r => r.Key).ToList(), Found);

        QuestTaskGoalPlan there = Kill("Kill minotaur champions anywhere; they gather in the Crystal-Studded Cavern beyond the main road.");
        QuestTaskGoalPlan nowhere = Kill("Kill minotaur champions anywhere.");
        QuestTaskGoalPlan elsewhere = Kill("Kill minotaur champions anywhere; they gather in the Silver Mines.");

        Assert.Equal(new[] { MinotaurChampion, WokenChampion }, there.Monsters.Order());
        Assert.Equal(new[] { MinotaurChampion, WokenChampion, StrayChampion }, nowhere.Monsters.Order());
        Assert.Equal(new[] { MinotaurChampion, WokenChampion, StrayChampion }, elsewhere.Monsters.Order());
    }
}
