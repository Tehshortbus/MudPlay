using MudPlay.Game;
using MudPlay.Game.GameData;
using MudPlay.Game.Map;
using MudPlay.Game.Remote;
using MudPlay.Game.Spells;
using MudPlay.Models.GameData;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// @debuff as a party member uses it: their telepath comes in as game text, and our
// client answers and acts on the wire. The cycle it starts is the Debuff Watchdog's own
// (room moves read by the room tracker, casts through the cast coordinator, success lines
// fed back as game text), started the way the window's Run starts it (BossDebuffRunner),
// and `@debuff config` ticks the same per-boss choices the window does. The dragon stands
// in 1/2 and is spell-immune below level 10; we wait in 1/1, one exit west of it.
public sealed class DebuffHandlerTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc);
    private static readonly RoomKey Outside = new(1, 1);
    private static readonly RoomKey BossRoom = new(1, 2);
    private static readonly RoomKey Tunnel = new(1, 3);

    private static readonly BossDebuffSpell Slow =
        new("slow", "slow", AtRoom: false, TimeSpan.FromSeconds(90), "You cast slow on {target}!", ReqLevel: 30);
    private static readonly BossDebuffSpell Fog =
        new("fogs", "fog of sorrow", AtRoom: true, TimeSpan.FromSeconds(60), "A grey fog rolls over the room!");
    private static readonly BossDebuffSpell Hex =
        new("hex", "quick hex", AtRoom: false, TimeSpan.FromSeconds(20), "You hex {target}!", ReqLevel: 5);

    private static readonly BossCandidate Dragon = new(101, "Ancient Dragon", 12, 100000, new[] { "1/2" }, "Room 1/2");
    // Immune to nothing, so quick hex lands on it.
    private static readonly BossCandidate Giant = new(102, "Frost Giant", 6, 50000, new[] { "1/3" }, "Room 1/3");

    private sealed class Rig : IDisposable
    {
        public TrackerWireRig Wire { get; }
        public CastCoordinator Cast { get; }
        public ChatRouter Chat { get; }
        public BossDebuffTimers Timers { get; }
        public BossDebuffCycle Cycle { get; }
        public BossDebuffKeepUp KeepUp { get; }
        public RemoteCommandManager Engine { get; }
        public PlayerDatabase Players { get; }
        public ProfileService Profile { get; } = TestProfiles.Loaded();
        public DebuffHandler Handler { get; }
        public BossDebuffChoices Choices { get; }
        public bool Fighting { get; set; }

        public Rig()
        {
            Wire = new TrackerWireRig(TrackerWireRig.Rooms(new[]
            {
                TrackerWireRig.Room(1, 1, "Cave Mouth", ("E", "1/2"), ("W", "1/3")),
                TrackerWireRig.Room(1, 2, "Dragon Lair", ("W", "1/1")),
                TrackerWireRig.Room(1, 3, "Tunnel", ("E", "1/1")),
            }));
            Wire.Position = Outside;
            Wire.ShowRoom();
            PartyState party = new();
            Cast = new CastCoordinator(Wire.Router, Wire.Log, now: () => Wire.Clock.Now);
            Cast.SetWireSender(Wire.Send);
            Chat = new ChatRouter(Wire.Router);
            Timers = new BossDebuffTimers(Wire.Router, () => Wire.Clock.Now, Wire.Log);
            Func<int, string?> bossHere = _ => Wire.Position == BossRoom ? "ancient dragon" : null;
            Cycle = new BossDebuffCycle(Wire.Tracker, Cast, Timers, party, Chat, Wire.Router, Wire.Graph.GetRoom,
                bossHere, () => Wire.Clock.Now, Wire.Log);
            Cycle.SetWireSender(Wire.Send);
            BossDebuffChoices choices = new(() => Profile.Current, () => Profile.Save(), () => new[] { Slow, Fog, Hex },
                n => n == 101 ? 10 : 0, () => new[] { Dragon, Giant }, Wire.Log);
            Choices = choices;
            KeepUp = new BossDebuffKeepUp(Timers, choices.SetupFor, choices.Known, bossHere, () => Fighting,
                () => Cycle.Active, Wire.Log, n => n == 101 ? 10 : 0);
            Players = new PlayerDatabase(new ProfileService(), () => null);
            Engine = new RemoteCommandManager(Chat, party, Players);
            Engine.SetWireSender(Wire.Send);
            Handler = new DebuffHandler(Engine, choices, new BossDebuffRunner(Cycle, KeepUp, choices, Wire.Log), Wire.Log);
            Wire.GameAnswer = Answer;
            Grant("Tank", PlayerRemoteControls.ExecuteCommands);
        }

        private static string? Answer(string command)
        {
            foreach (BossDebuffSpell spell in new[] { Slow, Fog, Hex })
                if (command.StartsWith(spell.Code, StringComparison.Ordinal))
                    return spell.CasterMessage.Replace("{target}", "ancient dragon");
            return null;
        }

        public void Grant(string player, PlayerRemoteControls controls)
        {
            Players.RecordObservation(player, null, null, null, null, null, null, Now);
            Players.EditCustomization(player, new PlayerCustomization(RemoteControls: controls));
        }

        // A party member telepaths us.
        public void Hear(string message, string from = "Tank") =>
            ChatLines.Hear(Wire.Router, new ChatLine(ChatChannel.TelepathIncoming, from, message));

        // What we telepathed back to Tank since the given point on the wire.
        public List<string> RepliesSince(int from) =>
            Wire.Sent.Skip(from).Where(s => s.StartsWith("/Tank ", StringComparison.Ordinal)).ToList();

        public List<string> MovesAndCastsSince(int from) =>
            Wire.Sent.Skip(from).Where(s => !s.StartsWith('/')).ToList();

        // A combat round fires; the game answers everything sent.
        public void Round()
        {
            Wire.Clock.Advance(TimeSpan.FromSeconds(5.04));
            Cycle.OnCombatTick();
            Wire.Pump();
        }

        public void Dispose()
        {
            Handler.Dispose();
            Cycle.Dispose();
            Timers.Dispose();
            Chat.Dispose();
            Cast.Dispose();
            Wire.Dispose();
        }
    }

    // From next door: the answer, then the cycle as Run would play it, longest first, the
    // debuff the boss is immune to left out.
    [Fact]
    public void Debuff_RunsTheCycle_AsRunWould()
    {
        using Rig rig = new();
        int from = rig.Wire.Sent.Count;

        rig.Hear("@debuff ancient dragon");
        Assert.Equal(new[] { "/Tank {debuffing Ancient Dragon}" }, rig.RepliesSince(from));

        rig.Round();
        rig.Round();
        rig.Round();

        Assert.Equal(new[] { "e", "slow ancient dragon", "w", "e", "fogs", "w" }, rig.MovesAndCastsSince(from));
        Assert.False(rig.Cycle.Active);
    }

    // Away from the boss's room the cycle can't start, and the sender is told why.
    [Fact]
    public void Debuff_AwayFromTheBoss_SaysWhy()
    {
        using Rig rig = new();
        rig.Wire.Do("w");
        Assert.Equal(Tunnel, rig.Wire.Believed);
        int from = rig.Wire.Sent.Count;

        rig.Hear("@debuff dragon");
        rig.Round();

        Assert.Equal(new[] { "/Tank {you aren't in a room next to Ancient Dragon's}" }, rig.RepliesSince(from));
        Assert.Empty(rig.MovesAndCastsSince(from));
    }

    [Fact]
    public void Config_ListsWhatLands_NumberedOnOrOff()
    {
        using Rig rig = new();
        int from = rig.Wire.Sent.Count;

        rig.Hear("@debuff config ancient dragon");

        Assert.Equal(new[] { "/Tank {Ancient Dragon: 1 slow on, 2 fog of sorrow (fogs) on}" }, rig.RepliesSince(from));
    }

    // A debuff turned off by number is left out of the next cycle; turned on again by
    // name, it's back.
    [Fact]
    public void Config_Off_LeavesItOutOfTheCycle()
    {
        using Rig rig = new();
        int from = rig.Wire.Sent.Count;

        rig.Hear("@debuff config ancient dragon 2 off");
        rig.Hear("@debuff config ancient dragon");
        rig.Hear("@debuff ancient dragon");
        rig.Round();
        rig.Round();

        Assert.Equal(new[]
        {
            "/Tank {Ancient Dragon: fog of sorrow (fogs) off}",
            "/Tank {Ancient Dragon: 1 slow on, 2 fog of sorrow (fogs) off}",
            "/Tank {debuffing Ancient Dragon}",
        }, rig.RepliesSince(from));
        Assert.Equal(new[] { "e", "slow ancient dragon", "w" }, rig.MovesAndCastsSince(from));

        int again = rig.Wire.Sent.Count;
        rig.Hear("@debuff config ancient dragon fog of sorrow on");
        Assert.Equal(new[] { "/Tank {Ancient Dragon: fog of sorrow (fogs) on}" }, rig.RepliesSince(again));
    }

    // With neither on nor off, the debuff flips.
    [Fact]
    public void Config_WithNoOnOrOff_Flips()
    {
        using Rig rig = new();
        int from = rig.Wire.Sent.Count;

        rig.Hear("@debuff config dragon slow");
        rig.Hear("@debuff config dragon slow");

        Assert.Equal(new[] { "/Tank {Ancient Dragon: slow off}", "/Tank {Ancient Dragon: slow on}" }, rig.RepliesSince(from));
    }

    [Fact]
    public void Config_ADebuffThatDoesntLand_IsRefused()
    {
        using Rig rig = new();
        int from = rig.Wire.Sent.Count;

        rig.Hear("@debuff config ancient dragon hex on");

        Assert.Equal(new[] { "/Tank {no debuff 'hex' I can cast on Ancient Dragon}" }, rig.RepliesSince(from));
    }

    // The fight after a cycle @debuff started keeps the debuffs up, as after Run.
    [Fact]
    public void AfterRemoteDebuff_TheFightKeepsThemUp()
    {
        using Rig rig = new();
        Assert.Null(rig.KeepUp.Pick());

        rig.Hear("@debuff ancient dragon");
        rig.Round();
        rig.Round();
        rig.Round();
        rig.Wire.Do("e");
        rig.Fighting = true;
        rig.Wire.Clock.Advance(TimeSpan.FromSeconds(50));

        Assert.Equal(("fogs", (string?)null), rig.KeepUp.Pick());
    }

    [Fact]
    public void Debuff_WithNothingAfterIt_IsRefused()
    {
        using Rig rig = new();
        int from = rig.Wire.Sent.Count;

        rig.Hear("@debuff");
        rig.Hear("@debuff config");

        Assert.Equal(2, rig.RepliesSince(from).Count);
        Assert.All(rig.RepliesSince(from), r => Assert.Contains(rig.Engine.FailureMessage, r));
        Assert.False(rig.Cycle.Active);
    }

    [Fact]
    public void Debuff_WithoutExecutePermission_DoesNothing()
    {
        using Rig rig = new();
        rig.Grant("Rando", PlayerRemoteControls.QueryHealthStatus);
        int from = rig.Wire.Sent.Count;

        rig.Hear("@debuff config ancient dragon slow off", from: "Rando");
        rig.Hear("@debuff ancient dragon", from: "Rando");
        rig.Round();

        Assert.Empty(rig.MovesAndCastsSince(from));
        rig.Hear("@debuff config ancient dragon");
        Assert.Equal("/Tank {Ancient Dragon: 1 slow on, 2 fog of sorrow (fogs) on}", rig.RepliesSince(from)[^1]);
    }

    // A party member's own cycle says "@debuffing" in the room as it starts; that never
    // starts ours.
    [Fact]
    public void APartyMembersDebuffingLine_StartsNothing()
    {
        using Rig rig = new();
        int from = rig.Wire.Sent.Count;

        ChatLines.Hear(rig.Wire.Router, new ChatLine(ChatChannel.Local, "Tank", BossDebuffCycle.DebuffingSignal));
        rig.Round();

        Assert.Empty(rig.Wire.Sent.Skip(from));
        Assert.False(rig.Cycle.Active);
    }

    // The window's Apply to all bosses, with slow unticked and fog and hex ticked: every
    // boss has slow off and fog on, and hex on only for the giant, since it can't land on
    // the dragon. Read back with config, and the dragon's next cycle casts fog alone.
    [Fact]
    public void ApplyToAll_TicksWhereItLands_UnticksEverywhere()
    {
        using Rig rig = new();
        int from = rig.Wire.Sent.Count;

        Assert.Equal(2, rig.Choices.ApplyToAll(new Dictionary<string, bool> { ["slow"] = false, ["fogs"] = true, ["hex"] = true }));

        rig.Hear("@debuff config ancient dragon");
        rig.Hear("@debuff config frost giant");
        Assert.Equal(new[]
        {
            "/Tank {Ancient Dragon: 1 slow off, 2 fog of sorrow (fogs) on}",
            "/Tank {Frost Giant: 1 slow off, 2 fog of sorrow (fogs) on, 3 quick hex (hex) on}",
        }, rig.RepliesSince(from));
        Assert.Equal(new[] { "fogs" }, rig.Choices.UsedOn(101).Select(s => s.Code));
        Assert.False(rig.Choices.SetupFor(101)!.Debuffs.Single(d => d.Spell == "hex").Enabled);
    }
}
