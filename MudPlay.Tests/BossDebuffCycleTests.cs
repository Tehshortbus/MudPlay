using MudPlay.Game;
using MudPlay.Game.Map;
using MudPlay.Game.Spells;
using Xunit;

namespace MudPlay.Tests;

// The Debuff Watchdog's cycle, driven over the wire as the client runs it: the room
// tracker reads the game's room displays, casts go out through the cast coordinator,
// success lines and party lines come back as game text. The boss stands in 1/2; the
// cycle runs from 1/1, one exit east of it.
public sealed class BossDebuffCycleTests
{
    private static readonly RoomKey Outside = new(1, 1);
    private static readonly RoomKey BossRoom = new(1, 2);

    private static readonly BossDebuffSpell Slow =
        new("slow", "slow", AtRoom: false, TimeSpan.FromSeconds(60), "You cast slow on {target}!");
    private static readonly BossDebuffSpell Weaken =
        new("weak", "weaken", AtRoom: false, TimeSpan.FromSeconds(30), "You cast weaken on {target}!");
    private static readonly BossDebuffSpell Fog =
        new("fogs", "fog of sorrow", AtRoom: true, TimeSpan.FromSeconds(45), "A grey fog rolls over the room!");

    private sealed class Rig : IDisposable
    {
        public TrackerWireRig Wire { get; }
        public CastCoordinator Cast { get; }
        public PartyState Party { get; } = new();
        public PartyManager PartyManager { get; }
        public ChatRouter Chat { get; }
        public BossDebuffTimers Timers { get; }
        public BossDebuffCycle Cycle { get; }

        // Whether the condition tracker reads us as held.
        // The game's answer to `par`; null for none. A leader's party list after the
        // disband is the default.
        public string? ParAnswer { get; set; } = "You are not in a party at the present time.";

        // The players the room lists with us.
        public HashSet<string> PlayersHere { get; } = new(StringComparer.OrdinalIgnoreCase);
        public bool Held { get; set; }

        // Casts the game turns away: their success line never shows.
        public HashSet<string> Resisted { get; } = new(StringComparer.OrdinalIgnoreCase);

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
            Cast = new CastCoordinator(Wire.Router, Wire.Log, now: () => Wire.Clock.Now);
            Cast.SetWireSender(Wire.Send);
            PartyManager = new PartyManager(Wire.Router, Party, Wire.Log) { LocalCharacterName = "Raijin" };
            PartyManager.AttachLineExtractor(Wire.Lines);
            Chat = new ChatRouter(Wire.Router);
            Timers = new BossDebuffTimers(Wire.Router, () => Wire.Clock.Now, Wire.Log);
            Cycle = new BossDebuffCycle(Wire.Tracker, Cast, Timers, Party, Chat, Wire.Router, Wire.Graph.GetRoom,
                _ => Wire.Position == BossRoom ? "ancient dragon" : null, () => Wire.Clock.Now, Wire.Log, () => Held, () => PlayersHere);
            Cycle.SetWireSender(Wire.Send);
            Cycle.SetPartyListCheck(_ => { Wire.Send(System.Text.Encoding.Latin1.GetBytes("par\r")); return true; });
            PartyManager.ParReplyRead += Cycle.OnParReplyRead;
            Wire.GameAnswer = Answer;
        }

        private string? Answer(string command)
        {
            if (command == "par") return ParAnswer;
            foreach (BossDebuffSpell spell in new[] { Slow, Weaken, Fog })
            {
                if (!command.StartsWith(spell.Code, StringComparison.Ordinal)) continue;
                if (Resisted.Contains(spell.Code)) return "The ancient dragon resists your spell!";
                return spell.CasterMessage.Replace("{target}", "ancient dragon");
            }
            return null;
        }

        public string? Start(params BossDebuffSpell[] debuffs) =>
            Cycle.Start(101, "ancient dragon", new[] { BossRoom }, debuffs);

        // A combat round fires; the game answers everything sent.
        public void Round()
        {
            Wire.Clock.Advance(TimeSpan.FromSeconds(5.04));
            Cycle.OnCombatTick();
            Wire.Pump();
        }

        public List<string> SentSince(int from) => Wire.Sent.Skip(from).ToList();

        public void Dispose()
        {
            Cycle.Dispose();
            Timers.Dispose();
            Chat.Dispose();
            PartyManager.Dispose();
            Cast.Dispose();
            Wire.Dispose();
        }
    }

    // Each round: step in, cast the longest-lasting debuff not up, step out. When every
    // one is up the cycle ends without stepping in again.
    [Fact]
    public void Solo_CastsLongestFirst_OneARound_StepsOutEachTime_AndEnds()
    {
        using Rig rig = new();
        Assert.Null(rig.Start(Weaken, Slow));
        int from = rig.Wire.Sent.Count;

        rig.Round();
        rig.Round();
        rig.Round();

        Assert.Equal(new[] { "e", "slow ancient dragon", "w", "e", "weak ancient dragon", "w" }, rig.SentSince(from));
        Assert.False(rig.Cycle.Active);
        Assert.Equal(Outside, rig.Wire.Position);
        Assert.NotNull(rig.Timers.Remaining("ancient dragon", "slow"));
        Assert.NotNull(rig.Timers.Remaining("ancient dragon", "weak"));
    }

    // A room spell is cast at the room, with no target.
    [Fact]
    public void RoomSpell_IsCastWithNoTarget()
    {
        using Rig rig = new();
        rig.Start(Fog);
        int from = rig.Wire.Sent.Count;

        rig.Round();

        Assert.Equal(new[] { "e", "fogs", "w" }, rig.SentSince(from));
        Assert.NotNull(rig.Timers.Remaining("ancient dragon", "fogs"));
    }

    // No success line: the debuff isn't up, so it is cast again on a later round, and
    // after MaxCastTries the cycle leaves it off and ends.
    [Fact]
    public void NoSuccessLine_IsTriedAgain_ThenLeftOff()
    {
        using Rig rig = new();
        rig.Resisted.Add("slow");
        rig.Start(Slow);
        int from = rig.Wire.Sent.Count;

        for (int i = 0; i < BossDebuffCycle.MaxCastTries + 1; i++) rig.Round();

        Assert.Equal(BossDebuffCycle.MaxCastTries, rig.SentSince(from).Count(c => c == "slow ancient dragon"));
        Assert.False(rig.Cycle.Active);
        Assert.Null(rig.Timers.Remaining("ancient dragon", "slow"));
        Assert.True(rig.Timers.TimerFor("ancient dragon", "slow").LastCastFailed);
        Assert.Contains("never landed", rig.Cycle.Status);
    }

    // A debuff still up from an earlier cycle is skipped.
    [Fact]
    public void DebuffStillUp_IsSkipped()
    {
        using Rig rig = new();
        rig.Start(Slow);
        rig.Round();
        rig.Round();
        Assert.False(rig.Cycle.Active);
        int from = rig.Wire.Sent.Count;

        rig.Start(Slow, Weaken);
        rig.Round();

        Assert.Equal(new[] { "e", "weak ancient dragon", "w" }, rig.SentSince(from));
    }

    // Held in the boss's room with no condition read: the step out is refused, and a
    // round later the cycle gives up rather than step out again, so the usual casts go.
    [Fact]
    public void HeldInTheRoom_AbandonsTheCycleNextRound()
    {
        using Rig rig = new();
        rig.Start(Slow);
        rig.Wire.Clock.Advance(TimeSpan.FromSeconds(5.04));
        rig.Cycle.OnCombatTick();
        // The step in, then the cast; the step out is refused.
        rig.Wire.Pump(limit: 2);
        rig.Wire.NextAnswers.Enqueue("You can't seem to move anywhere!");
        rig.Wire.Pump();
        Assert.Equal(BossRoom, rig.Wire.Position);
        int from = rig.Wire.Sent.Count;

        rig.Round();

        Assert.Empty(rig.SentSince(from));
        Assert.False(rig.Cycle.Active);
        Assert.Contains("held", rig.Cycle.Status);
    }

    // The condition tracker reads a hold while we stand in the boss's room: the cycle
    // ends there and then, without waiting for the round.
    [Fact]
    public void HoldReadInTheRoom_AbandonsAtOnce()
    {
        using Rig rig = new();
        rig.Start(Slow);
        rig.Wire.Clock.Advance(TimeSpan.FromSeconds(5.04));
        rig.Cycle.OnCombatTick();
        rig.Wire.Pump(limit: 1);
        Assert.Equal(BossRoom, rig.Wire.Position);

        rig.Held = true;
        rig.Cycle.CheckHeld();

        Assert.False(rig.Cycle.Active);
        Assert.Contains("held", rig.Cycle.Status);
    }

    // A hold read outside the boss's room isn't the boss's doing: the cycle carries on.
    [Fact]
    public void HoldReadOutside_LeavesTheCycleRunning()
    {
        using Rig rig = new();
        rig.Start(Slow);
        rig.Held = true;
        rig.Cycle.CheckHeld();

        Assert.True(rig.Cycle.Active);
    }

    // The cycle won't start away from the boss's room.
    [Fact]
    public void NotNextToTheBoss_IsRefused()
    {
        using Rig rig = new();
        rig.Wire.Do("w");

        string? refused = rig.Start(Slow);

        Assert.Contains("next to", refused);
        Assert.False(rig.Cycle.Active);
    }

    // Walking off mid-cycle stops it.
    [Fact]
    public void WalkingAway_StopsTheCycle()
    {
        using Rig rig = new();
        rig.Start(Slow, Weaken);
        rig.Round();

        rig.Wire.Do("w");

        Assert.False(rig.Cycle.Active);
        Assert.Contains("away from", rig.Cycle.Status);
    }

    // A leader disbands before stepping in, and re-invites the party when done.
    [Fact]
    public void Leader_Disbands_ThenReinvitesTheParty()
    {
        using Rig rig = new();
        rig.Wire.Show("Bob started to follow you.");
        rig.PlayersHere.Add("Bob");
        Assert.True(rig.Party.SelfIsLeader);
        int from = rig.Wire.Sent.Count;

        rig.Start(Slow);
        Assert.Equal(BossDebuffPartyRole.Leader, rig.Cycle.Role);
        Assert.Equal(new[] { "disband party", ".@debuffing" }, rig.SentSince(from));
        rig.Round();
        rig.Round();

        Assert.Equal(new[] { ".Debuffing complete.", "par", "invite Bob", "/Bob @join" }, rig.SentSince(from).TakeLast(4));
    }

    // A member who says it is cycling too is left to ask for its own invite, unless it
    // was done first; an invite asked of the leader mid-cycle is held to the end.
    [Fact]
    public void Leader_LeavesAMemberStillCyclingToAsk()
    {
        using Rig rig = new();
        rig.Wire.Show("Bob started to follow you.");
        rig.Wire.Show("Ann started to follow you.");
        rig.PlayersHere.UnionWith(new[] { "Bob", "Ann" });
        rig.Start(Slow);
        ChatLines.Hear(rig.Wire.Router, ChatChannel.Local, "Bob", "@debuffing");
        ChatLines.Hear(rig.Wire.Router, ChatChannel.Local, "Ann", "@debuffing");
        ChatLines.Hear(rig.Wire.Router, ChatChannel.Local, "Ann", "Debuffing complete.");
        Assert.True(rig.Cycle.HoldsInvite("Ann"));
        int from = rig.Wire.Sent.Count;

        rig.Round();
        rig.Round();

        List<string> sent = rig.SentSince(from);
        Assert.Contains("invite Ann", sent);
        Assert.DoesNotContain("invite Bob", sent);
        Assert.False(rig.Cycle.HoldsInvite("Bob"));
    }

    // A follower whose leader has just disbanded still counts as the leader's: it asks
    // for a re-invite when done, and joins when the invite comes.
    [Fact]
    public void Follower_AsksForAReinvite_AndJoins()
    {
        using Rig rig = new();
        rig.Wire.Show("You are now following Lead.");
        Assert.True(rig.Party.IsInParty);
        rig.Wire.Show("You are not in a party at the present time.");
        Assert.False(rig.Party.IsInParty);
        int from = rig.Wire.Sent.Count;

        rig.Start(Slow);
        Assert.Equal(BossDebuffPartyRole.Follower, rig.Cycle.Role);
        rig.Round();
        rig.Round();
        Assert.Equal(new[] { ".Debuffing complete.", "/Lead @invite" }, rig.SentSince(from).TakeLast(2));

        rig.Wire.Show("Lead has invited you to follow him.");

        Assert.Equal("join Lead", rig.Wire.Sent[^1]);
    }

    // Stopped by the user, a leader still re-invites and says it stopped.
    [Fact]
    public void Stop_SaysStopped_AndReinvites()
    {
        using Rig rig = new();
        rig.Wire.Show("Bob started to follow you.");
        rig.PlayersHere.Add("Bob");
        rig.Start(Slow);
        int from = rig.Wire.Sent.Count;

        rig.Cycle.Stop();
        rig.Wire.Pump();

        Assert.Equal(new[] { ".Debuffing stopped.", "par", "invite Bob", "/Bob @join" }, rig.SentSince(from));
        Assert.False(rig.Cycle.Active);
    }

    // The game invites only a player in the same room: done, a member who isn't here is
    // left to the user, not invited, not later either.
    [Fact]
    public void Leader_InvitesOnlyTheMembersInTheRoom()
    {
        using Rig rig = new();
        rig.Wire.Show("Bob started to follow you.");
        rig.Wire.Show("Ann started to follow you.");
        rig.PlayersHere.Add("Bob");
        rig.Start(Slow);
        int from = rig.Wire.Sent.Count;

        rig.Round();
        rig.Round();
        rig.PlayersHere.Add("Ann");
        rig.Cycle.OnRoomRoster();

        List<string> sent = rig.SentSince(from);
        Assert.Contains("invite Bob", sent);
        Assert.DoesNotContain("invite Ann", sent);
    }

    // Held in the boss's room, the leader invites no one away from it; each member is
    // invited once they come into the room, and only once.
    [Fact]
    public void HeldInTheRoom_InvitesEachMemberAsTheyComeIn()
    {
        using Rig rig = new();
        rig.Wire.Show("Bob started to follow you.");
        rig.Wire.Show("Ann started to follow you.");
        rig.Start(Slow);
        rig.Wire.Clock.Advance(TimeSpan.FromSeconds(5.04));
        rig.Cycle.OnCombatTick();
        rig.Wire.Pump(limit: 3);
        Assert.Equal(BossRoom, rig.Wire.Position);
        int from = rig.Wire.Sent.Count;

        rig.Held = true;
        rig.Cycle.CheckHeld();
        rig.Wire.Pump();
        Assert.False(rig.Cycle.Active);
        Assert.DoesNotContain(rig.SentSince(from), c => c.StartsWith("invite ", StringComparison.Ordinal));

        rig.PlayersHere.Add("Bob");
        rig.Cycle.OnRoomRoster();
        rig.Cycle.OnRoomRoster();

        List<string> sent = rig.SentSince(from);
        Assert.Single(sent, c => c == "invite Bob");
        Assert.DoesNotContain("invite Ann", sent);
        Assert.Contains("Ann", rig.Cycle.Describe());
    }

    // Before it invites, a leader asks `par`: a member the list already holds (here
    // invited and not yet joined) isn't invited and told to join again.
    [Fact]
    public void Leader_AsksParFirst_AndLeavesAMemberAlreadyListed()
    {
        using Rig rig = new();
        rig.Wire.Show("Bob started to follow you.");
        rig.Wire.Show("Ann started to follow you.");
        rig.PlayersHere.UnionWith(new[] { "Bob", "Ann" });
        // The rig's prompt isn't read as a statline, so a blank line closes the list.
        rig.ParAnswer = "The following people are in your travel party:\r\n"
            + $"  {"Bob",-30} {"(Warrior)",-12} [Invited]\r\n"
            + $"  {"Raijin",-30} {"(Mage)",-12}          [H:100%]  - Frontrank\r\n";
        rig.Start(Slow);
        int from = rig.Wire.Sent.Count;

        rig.Round();
        rig.Round();

        List<string> sent = rig.SentSince(from);
        Assert.True(sent.IndexOf("par") < sent.IndexOf("invite Ann"));
        Assert.Contains("/Ann @join", sent);
        Assert.DoesNotContain("invite Bob", sent);
        Assert.DoesNotContain("/Bob @join", sent);
    }

    // A `par` that never comes back doesn't strand the party: after the wait the
    // members in the room are invited, once.
    [Fact]
    public void NoParReply_InvitesTheMembersInTheRoomAfterTheWait_Once()
    {
        using Rig rig = new();
        rig.Wire.Show("Bob started to follow you.");
        rig.PlayersHere.Add("Bob");
        rig.ParAnswer = null;
        rig.Start(Slow);
        rig.Round();
        rig.Round();
        Assert.False(rig.Cycle.Active);
        Assert.DoesNotContain("invite Bob", rig.Wire.Sent);

        rig.Wire.Clock.Advance(BossDebuffCycle.ParAnswerWait);
        rig.Cycle.OnCombatTick();
        rig.Cycle.OnCombatTick();
        rig.Cycle.OnRoomRoster();

        Assert.Single(rig.Wire.Sent, c => c == "invite Bob");
    }
}
