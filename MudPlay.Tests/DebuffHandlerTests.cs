using System.Text;
using MudPlay.Game;
using MudPlay.Game.Remote;
using MudPlay.Models.GameData;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using Xunit;

namespace MudPlay.Tests;

// DebuffHandler: @debuff <boss> starts the Debuff Watchdog's cycle on a boss, as the
// window's Run does. Pins the boss name handed on (several words joined), the
// "debuffing <boss>" answer on the channel it came in on, the refusal under the Warn
// setting, the ExecuteCommands gate, and that the cycle's own "@debuffing" line is
// never taken for it.
public sealed class DebuffHandlerTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc);

    private sealed class Setup : IDisposable
    {
        public RemoteCommandManager Engine { get; }
        public MessageRouter Router { get; }
        public List<byte[]> Sent { get; } = new();
        public DebuffHandler Handler { get; }
        public PlayerDatabase Players { get; }
        public List<string> Started { get; } = new();

        // Why the cycle wouldn't start; null (it did) by default.
        public string? Refusal { get; set; }

        public Setup()
        {
            Router = new MessageRouter();
            DefaultPatterns.Seed(Router);
            ChatRouter chat = new(Router);
            Players = new PlayerDatabase(new ProfileService(), () => null);
            Engine = new RemoteCommandManager(chat, new PartyState(), Players);
            Engine.SetWireSender(Sent.Add);
            Handler = new DebuffHandler(Engine, named =>
            {
                Started.Add(named);
                return ("Ancient Dragon", Refusal);
            });
        }

        public string LastSent => Encoding.Latin1.GetString(Sent[^1]);

        public void Dispose() => Handler.Dispose();
    }

    private static ChatLine Telepath(string sender, string msg) => new(ChatChannel.TelepathIncoming, sender, msg);

    private static void Allow(PlayerDatabase db, string name, PlayerRemoteControls controls)
    {
        db.RecordObservation(name, null, null, null, null, null, null, Now);
        db.EditCustomization(name, new PlayerCustomization(RemoteControls: controls));
    }

    [Fact]
    public void Debuff_StartsTheCycle_AndSaysSo()
    {
        using Setup s = new();
        Allow(s.Players, "Tank", PlayerRemoteControls.ExecuteCommands);

        ChatLines.Hear(s.Router, Telepath("Tank", "@debuff ancient dragon"));

        Assert.Equal(new[] { "ancient dragon" }, s.Started);
        Assert.Contains("debuffing Ancient Dragon", s.LastSent);
        Assert.StartsWith("/Tank", s.LastSent);
    }

    [Fact]
    public void Debuff_NotStarted_SaysWhy_UnderTheWarnSetting()
    {
        using Setup s = new() { Refusal = "you aren't in a room next to Ancient Dragon's" };
        Allow(s.Players, "Tank", PlayerRemoteControls.ExecuteCommands);

        ChatLines.Hear(s.Router, Telepath("Tank", "@debuff ancient dragon"));
        Assert.Contains("you aren't in a room next to Ancient Dragon's", s.LastSent);

        s.Sent.Clear();
        s.Engine.WarnOnDenial = false;
        ChatLines.Hear(s.Router, Telepath("Tank", "@debuff ancient dragon"));
        Assert.Empty(s.Sent);
    }

    [Fact]
    public void Debuff_WithNoBoss_IsRefused()
    {
        using Setup s = new();
        Allow(s.Players, "Tank", PlayerRemoteControls.ExecuteCommands);
        s.Engine.WarnOnDenial = true;

        ChatLines.Hear(s.Router, Telepath("Tank", "@debuff"));

        Assert.Empty(s.Started);
        Assert.Contains(s.Engine.FailureMessage, s.LastSent);
    }

    [Fact]
    public void Debuff_WithoutExecutePermission_StartsNothing()
    {
        using Setup s = new();
        Allow(s.Players, "Rando", PlayerRemoteControls.QueryHealthStatus);

        ChatLines.Hear(s.Router, Telepath("Rando", "@debuff ancient dragon"));

        Assert.Empty(s.Started);
    }

    // A party member's cycle says "@debuffing" in the room as it starts; that is its own
    // word, not a request to debuff.
    [Fact]
    public void TheCyclesOwnDebuffingLine_IsNotADebuffRequest()
    {
        using Setup s = new();
        Allow(s.Players, "Tank", PlayerRemoteControls.ExecuteCommands);

        ChatLines.Hear(s.Router, Telepath("Tank", "@debuffing"));

        Assert.Empty(s.Started);
    }
}
