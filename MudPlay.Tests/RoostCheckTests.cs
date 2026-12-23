using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using MudPlay.Game;
using MudPlay.Game.Map;
using MudPlay.Game.Remote;
using MudPlay.Models.GameData;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using Xunit;

namespace MudPlay.Tests;

// A party at a roost: each follower answers `@roostcheck <mark> <fare>` from their own
// marks and purse (RoostCheckHandler), and the leader flies only when all of them can
// (PartyRoostCheck), naming each member who can't and what they lack.
public sealed class RoostCheckTests
{
    private static readonly BoatPassage Flight = new(new RoomKey(1, 2), "Roost B", "ask roost keeper fly sigrun",
        new RoomKey(1, 10), MinLevel: 0, FareCopper: 200_000, RequiresCheckability: false,
        Kind: PassageKind.Flight, Requires: new AbilityGate(249, 1), TripSeconds: 6);

    private sealed class Member
    {
        private readonly MessageRouter _router = new();
        public readonly List<byte[]> Wire = new();
        public int? Mark;
        public long? Purse;

        public Member()
        {
            DefaultPatterns.Seed(_router);
            PartyState party = new() { IsInParty = true };
            party.Members.Add(new PartyMember { Name = "Me", IsSelf = true });
            party.Members.Add(new PartyMember { Name = "Lea Dawn" });
            RemoteCommandManager engine = new(new ChatRouter(_router), party, new PlayerDatabase(new ProfileService(), () => null));
            engine.SetWireSender(Wire.Add);
            _ = new RoostCheckHandler(engine, markValue: m => m == 249 ? Mark : null, purse: () => Purse);
        }

        public string Ask(string args)
        {
            Wire.Clear();
            ChatLines.Hear(_router, ChatChannel.TelepathIncoming, "Lea", "@roostcheck " + args);
            string w = Encoding.Latin1.GetString(Assert.Single(Wire)).TrimEnd('\r');
            return w[(w.IndexOf('{') + 1)..w.LastIndexOf('}')];
        }
    }

    [Fact]
    public void AMember_AnswersFromTheirOwnMarkAndPurse()
    {
        Member m = new() { Mark = 1, Purse = 250_000 };
        Assert.Equal("Roost 249: ok", m.Ask("249 200000"));

        m.Mark = 0;
        m.Purse = 160_000;
        Assert.Equal("Roost 249: no mark, short 40000", m.Ask("249 200000"));

        m.Mark = null;
        m.Purse = null;
        Assert.Equal("Roost 249: mark unknown, purse unknown", m.Ask("249 200000"));

        // Mark 0 asks only about the fare; a free flight only about the mark.
        Assert.Equal("Roost 0: purse unknown", m.Ask("0 200000"));
        m.Mark = 1;
        Assert.Equal("Roost 249: ok", m.Ask("249 0"));
    }

    private sealed class Leader
    {
        private readonly MessageRouter _router = new();
        private readonly PartyState _party = new() { IsInParty = true };
        public readonly List<string> Wire = new();
        public readonly List<Action> Windows = new();
        public readonly List<string> Notices = new();
        public readonly List<string> Gate = new();
        public readonly TaskCompletionSource Cleared = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly PartyRoostCheck Check;

        public Leader()
        {
            DefaultPatterns.Seed(_router);
            PartyBroadcaster broadcaster = new(_party);
            broadcaster.SetWireSender(b => Wire.Add(Encoding.Latin1.GetString(b)));
            PartyQuestProbe probe = new(broadcaster, new ChatRouter(_router), _party,
                armWindow: (_, elapsed) => Windows.Add(elapsed), log: null);
            _party.Members.Add(new PartyMember { Name = "Lea", IsSelf = true });
            _party.Members.Add(new PartyMember { Name = "Bo Smith" });
            _party.Members.Add(new PartyMember { Name = "Cy" });
            Check = new PartyRoostCheck(probe, followers: () => ["Bo", "Cy"],
                assertGate: Gate.Add, clearGate: why => { Gate.Add("cleared"); Cleared.TrySetResult(); },
                roomName: _ => null)
            {
                Notice = Notices.Add,
            };
        }

        public void Reply(string sender, string message) =>
            ChatLines.Hear(_router, ChatChannel.TelepathIncoming, sender, "{" + message + "}");

        public async Task<PartyTollGate.StepVerdict> AnsweredAsync()
        {
            await Cleared.Task.WaitAsync(TimeSpan.FromSeconds(10));
            return Check.BeforeFlight(in Flight);
        }
    }

    [Fact]
    public async Task EveryMemberOk_ThePartyFlies()
    {
        Leader l = new();

        Assert.Equal(PartyTollGate.StepVerdict.Hold, l.Check.BeforeFlight(in Flight));
        Assert.Equal(new[] { "/Bo @roostcheck 249 200000\r", "/Cy @roostcheck 249 200000\r" }, l.Wire);
        Assert.Equal(PartyTollGate.StepVerdict.Hold, l.Check.BeforeFlight(in Flight));   // still asking
        l.Reply("Bo", "Roost 249: ok");
        l.Reply("Cy", "Roost 249: ok");

        Assert.Equal(PartyTollGate.StepVerdict.Go, await l.AnsweredAsync());
        Assert.Empty(l.Notices);
        Assert.Equal(2, l.Gate.Count);   // raised once, cleared once
    }

    // One member lacking the mark or the fare, and one who never answers: the flight is
    // closed, and the notice names each with what they lack.
    [Fact]
    public async Task AMemberLacking_OrSilent_ClosesTheFlight_AndIsNamed()
    {
        Leader l = new();
        l.Check.BeforeFlight(in Flight);
        l.Reply("Bo", "Roost 249: no mark, short 40000");
        l.Windows.Single()();

        Assert.Equal(PartyTollGate.StepVerdict.Closed, await l.AnsweredAsync());
        string notice = Assert.Single(l.Notices);
        Assert.Contains("Bo: hasn't stood on Roost B, short 4 platinum", notice);
        Assert.Contains("Cy: no answer", notice);
    }

    [Fact]
    public void Alone_OrOnAFreeUnmarkedFlight_NobodyIsAsked()
    {
        Leader l = new();
        BoatPassage freeBack = Flight with { Requires = null, FareCopper = 0 };
        Assert.Equal(PartyTollGate.StepVerdict.Go, l.Check.BeforeFlight(in freeBack));
        Assert.Empty(l.Wire);
    }
}
