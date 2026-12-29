using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MudPlay.Game;
using MudPlay.Game.Combat;
using MudPlay.Game.Discord;
using MudPlay.Game.Inventory;
using MudPlay.Models.GameData;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Services.Discord;
using MudPlay.Services.Patterns;
using MudPlay.ViewModels.GameData.Edit;
using MudPlay.ViewModels.Settings;
using Xunit;

namespace MudPlay.Tests;

// Discord posts, end to end: the player sets the Discord tab up as they would
// (a destination, the moments ticked, Save), the game's text arrives the way it
// does live, and what the client hands to Discord is read off the HTTP request it
// makes. Discord itself is a handler that records each request and answers as
// Discord would.
public sealed class DiscordNotifierTests
{
    private const string Webhook = "https://discord.com/api/webhooks/123456789012345678/secret-token";
    private const string Other = "https://discord.com/api/webhooks/223456789012345678/other-token";
    private const string UserId = "123456789012345678";

    // Stands in for Discord: every request is kept, and each is answered by the
    // next scripted reply, or 204 No Content (a webhook's success) when none is left.
    private sealed class FakeDiscord : HttpMessageHandler
    {
        private readonly object _lock = new();
        public readonly List<(string Url, JsonDocument Body)> Requests = new();
        public readonly Queue<HttpResponseMessage> Replies = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            string body = await request.Content!.ReadAsStringAsync(ct);
            lock (_lock)
            {
                Requests.Add((request.RequestUri!.ToString(), JsonDocument.Parse(body)));
                return Replies.Count > 0 ? Replies.Dequeue() : new HttpResponseMessage(HttpStatusCode.NoContent);
            }
        }
    }

    private sealed class Rig
    {
        public MessageRouter Router { get; } = new();
        public ServerFeed Feed { get; }
        public ProfileService Profile { get; } = TestProfiles.Loaded();
        public FakeDiscord Discord { get; } = new();
        public List<TimeSpan> Waits { get; } = new();
        public ManualTimers Timers { get; } = new();
        public DiscordWebhookSender Sender { get; }
        public DiscordNotifier Notifier { get; }
        public DiscordSectionViewModel Tab { get; }
        public TriggerEngine Triggers { get; }

        public Rig()
        {
            DefaultPatterns.Seed(Router);
            Feed = new ServerFeed(Router);
            PasswordProtector protector = new(Path.Combine(AppPaths.DataRoot, $"test-credkey-{Guid.NewGuid():N}"));
            Sender = new DiscordWebhookSender(handler: Discord, delay: wait =>
            {
                lock (Waits) Waits.Add(wait);
                return Task.CompletedTask;
            });
            Notifier = new DiscordNotifier(
                () => SettingsSection.Read<DiscordSettings>(Profile.Current, DiscordSectionViewModel.TabKey),
                protector.Unprotect, Sender.Enqueue, () => new DiscordNotifier.Identity("Fujin", "Test BBS:Stock"),
                Timers.Arm);
            Tab = new DiscordSectionViewModel(Profile, protector.Protect, protector.Unprotect, Sender.SendNowAsync,
                () => new DiscordNotifier.Identity("Fujin", "Test BBS:Stock"), Notifier.Invalidate);

            ChatRouter chat = new(Router);
            InventoryManager inventory = new();
            inventory.AttachLineExtractor(Feed.Lines);
            Triggers = new TriggerEngine(Profile, chat, new LogService(), onUiThread: act => act());
            Triggers.AttachLineExtractor(Feed.Lines);
            Triggers.SetSender(_ => { });
            DiscordGameSignals.Attach(Notifier, Router, new DeathLineWatcher(Router), inventory, chat, Triggers);
        }

        // Add destination, paste the address, and the optional mention, on the tab.
        public DiscordDestinationRowViewModel AddDestination(string url, string name = "Alerts", string mention = "")
        {
            Tab.AddDestinationCommand.Execute(null);
            DiscordDestinationRowViewModel row = Tab.Destinations[^1];
            row.Name = name;
            row.WebhookUrl = url;
            row.MentionUserId = mention;
            return row;
        }

        public DiscordEventRowViewModel Moment(string id) =>
            Tab.Groups.SelectMany(g => g.Rows).Single(r => r.Event.Id == id);

        public void Tick(string id, string? destination = null, bool mention = false)
        {
            DiscordEventRowViewModel row = Moment(id);
            row.Enabled = true;
            row.Destination = destination;
            row.Mention = mention;
        }

        public async Task<List<(string Url, JsonDocument Body)>> Posted()
        {
            await Sender.WhenIdleAsync();
            lock (Discord) return Discord.Requests.ToList();
        }
    }

    private static JsonElement Embed(JsonDocument body) => body.RootElement.GetProperty("embeds")[0];

    [Fact]
    public async Task Death_PostsToTheChosenDestination_AndPingsTheUser()
    {
        Rig rig = new();
        rig.AddDestination(Webhook, "Alerts", UserId);
        rig.AddDestination(Other, "Chat");
        rig.Tick(DiscordEvents.Death, destination: "Alerts", mention: true);
        rig.Tab.Apply();

        rig.Feed.Line("You have been killed!");

        (string url, JsonDocument body) = Assert.Single(await rig.Posted());
        Assert.Equal(Webhook, url);
        Assert.Equal($"<@{UserId}>", body.RootElement.GetProperty("content").GetString());
        Assert.Equal(UserId, body.RootElement.GetProperty("allowed_mentions").GetProperty("users")[0].GetString());
        Assert.Equal("Fujin", body.RootElement.GetProperty("username").GetString());
        Assert.Equal("You died", Embed(body).GetProperty("title").GetString());
        Assert.Equal("Fujin · Test BBS:Stock", Embed(body).GetProperty("footer").GetProperty("text").GetString());
    }

    [Fact]
    public async Task NothingPosts_UntilAMomentIsTicked_OrWithTheMasterSwitchOff()
    {
        Rig rig = new();
        rig.AddDestination(Webhook);
        rig.Tab.Apply();
        rig.Feed.Line("You have been killed!");
        Assert.Empty(await rig.Posted());

        rig.Tick(DiscordEvents.Death);
        rig.Tab.DiscordEnabled = false;
        rig.Tab.Apply();
        rig.Feed.Line("You have been killed!");
        Assert.Empty(await rig.Posted());

        rig.Tab.DiscordEnabled = true;
        rig.Tab.Apply();
        rig.Feed.Line("You have been killed!");
        Assert.Single(await rig.Posted());
    }

    [Fact]
    public async Task ALevelTrained_NamesTheLevel_AndGoesToTheFirstDestinationWhenNoneIsPicked()
    {
        Rig rig = new();
        rig.AddDestination(Webhook, "First");
        rig.AddDestination(Other, "Second");
        rig.Tick(DiscordEvents.LevelUp);
        rig.Tab.Apply();

        rig.Feed.Line("You hand over 1 gold crown and you receive training to attain level 3.");

        (string url, JsonDocument body) = Assert.Single(await rig.Posted());
        Assert.Equal(Webhook, url);
        Assert.Equal("Reached level 3", Embed(body).GetProperty("title").GetString());
        Assert.False(body.RootElement.TryGetProperty("content", out _));
    }

    [Fact]
    public async Task WatchedItems_PostOnlyTheItemsOnTheList()
    {
        Rig rig = new();
        rig.AddDestination(Webhook);
        rig.Tick(DiscordEvents.WatchedItem);
        rig.Tab.WatchedItemsText = "*dagger\nsilver ring";
        rig.Tab.Apply();

        rig.Feed.Line("You took torch.");
        rig.Feed.Line("You took rusty dagger.");
        rig.Feed.Line("You took Silver Ring.");

        List<(string Url, JsonDocument Body)> posted = await rig.Posted();
        Assert.Equal(new[] { "rusty dagger", "Silver Ring" }, posted.Select(p => Embed(p.Body).GetProperty("title").GetString()));
        Assert.Equal("Picked up.", Embed(posted[0].Body).GetProperty("description").GetString());
    }

    [Fact]
    public async Task ChatLines_InTheWindow_AreOnePost_AndPingNobody()
    {
        Rig rig = new();
        rig.AddDestination(Webhook);
        rig.Tick(DiscordEvents.Gossip);
        rig.Tab.Apply();

        rig.Feed.Line("Bob gossips: anyone selling a *silver ring*?");
        rig.Feed.Line("Ann gossips: @everyone look");
        Assert.Empty(await rig.Posted());

        rig.Timers.Advance(DiscordNotifier.ChatBatchWindow);

        (_, JsonDocument body) = Assert.Single(await rig.Posted());
        Assert.Equal("**Bob**: anyone selling a \\*silver ring\\*?\n**Ann**: @everyone look",
            Embed(body).GetProperty("description").GetString());
        Assert.Equal(0, body.RootElement.GetProperty("allowed_mentions").GetProperty("parse").GetArrayLength());
    }

    [Fact]
    public async Task ARateLimitedPost_IsSentAgain_AfterTheWaitDiscordAsksFor()
    {
        Rig rig = new();
        rig.AddDestination(Webhook);
        rig.Tick(DiscordEvents.Death);
        rig.Tab.Apply();
        rig.Discord.Replies.Enqueue(new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Content = new StringContent("{\"message\":\"You are being rate limited.\",\"retry_after\":1.5,\"global\":false}",
                Encoding.UTF8, "application/json"),
        });

        rig.Feed.Line("You have been killed!");

        Assert.Equal(2, (await rig.Posted()).Count);
        Assert.Equal(new[] { TimeSpan.FromSeconds(1.5) }, rig.Waits);
        Assert.Equal(1, rig.Sender.Describe().Sent);
        Assert.Null(rig.Sender.Describe().LastFailure);
    }

    [Fact]
    public async Task ATriggersDiscordMessage_PostsWithItsWildcardsFilledIn_ToTheDestinationItNames()
    {
        Rig rig = new();
        rig.AddDestination(Webhook, "Alerts");
        rig.AddDestination(Other, "Chat");
        rig.Tick(DiscordEvents.TriggersAndEvents, destination: "Alerts");
        rig.Tab.Apply();

        TriggerEditDialogViewModel editor = new(
            new Trigger("", true, TriggerScope.GameMessages, TriggerMatchType.Literal, "", ""), isNew: true,
            discordDestinations: DiscordDestinationChoices.NamesOf(rig.Profile.Current));
        Trigger? saved = null;
        editor.CloseRequested += t => saved = t;
        editor.Name = "visitor";
        editor.Pattern = "{who} enters the room.";
        editor.DiscordMessage = "{who} came by";
        editor.DiscordDestination = "Chat";
        editor.SaveCommand.Execute(null);
        rig.Triggers.Add(saved!);

        rig.Feed.Line("Joe enters the room.");

        (string url, JsonDocument body) = Assert.Single(await rig.Posted());
        Assert.Equal(Other, url);
        Assert.Equal("visitor", Embed(body).GetProperty("title").GetString());
        Assert.Equal("Joe came by", Embed(body).GetProperty("description").GetString());
    }

    [Fact]
    public async Task RenamingADestination_KeepsTheMomentsThatGoThere()
    {
        Rig rig = new();
        rig.AddDestination(Webhook, "First");
        DiscordDestinationRowViewModel second = rig.AddDestination(Other, "Second");
        rig.Tick(DiscordEvents.Death, destination: "Second");
        second.Name = "Deaths";
        rig.Tab.Apply();

        rig.Feed.Line("You have been killed!");

        Assert.Equal("Deaths", rig.Moment(DiscordEvents.Death).Destination);
        Assert.Equal(Other, Assert.Single(await rig.Posted()).Url);
    }

    [Fact]
    public void TheWebhookAddress_IsSavedEncrypted_AndReadBackOnTheTab()
    {
        Rig rig = new();
        rig.AddDestination(Webhook);
        rig.Tab.Apply();

        string stored = rig.Profile.Current!.Settings![DiscordSectionViewModel.TabKey].GetRawText();
        Assert.DoesNotContain("secret-token", stored, StringComparison.Ordinal);
        Assert.DoesNotContain("discord.com", stored, StringComparison.Ordinal);

        rig.Tab.Discard();
        Assert.Equal(Webhook, Assert.Single(rig.Tab.Destinations).WebhookUrl);
    }

    [Fact]
    public async Task AnAddressThatIsntDiscords_IsNeverPostedTo()
    {
        Rig rig = new();
        DiscordDestinationRowViewModel row = rig.AddDestination("https://example.com/api/webhooks/1/x");
        rig.Tick(DiscordEvents.Death);
        Assert.NotNull(rig.Tab.SaveWarning);
        Assert.False(row.SendTestCommand.CanExecute(null));
        rig.Tab.Apply();

        rig.Feed.Line("You have been killed!");

        Assert.Empty(await rig.Posted());
    }

    [Fact]
    public async Task SendTest_PostsStraightAway_AndSaysWhatDiscordAnswered()
    {
        Rig rig = new();
        DiscordDestinationRowViewModel row = rig.AddDestination(Webhook, mention: UserId);
        rig.Discord.Replies.Enqueue(new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent("{\"message\":\"Unknown Webhook\",\"code\":10015}", Encoding.UTF8, "application/json"),
        });

        await row.SendTestCommand.ExecuteAsync(null);
        Assert.Equal("Discord answered 404 Not Found (Unknown Webhook)", row.TestResult);

        await row.SendTestCommand.ExecuteAsync(null);
        Assert.Equal("Sent. Look in the channel.", row.TestResult);
        Assert.Equal($"<@{UserId}>", rig.Discord.Requests[^1].Body.RootElement.GetProperty("content").GetString());
    }

    [Fact]
    public async Task AnErrorPageInsteadOfDiscordsAnswer_IsSaidInWords_AndLaterPostsStillGo()
    {
        Rig rig = new();
        DiscordDestinationRowViewModel row = rig.AddDestination(Webhook);
        rig.Tick(DiscordEvents.Death);
        rig.Tab.Apply();
        rig.Discord.Replies.Enqueue(new HttpResponseMessage(HttpStatusCode.BadGateway)
        {
            Content = new StringContent("<html><body>502 Bad Gateway</body></html>", Encoding.UTF8, "text/html"),
        });

        await row.SendTestCommand.ExecuteAsync(null);
        Assert.Equal("Discord answered 502 Bad Gateway", row.TestResult);

        rig.Feed.Line("You have been killed!");
        Assert.Equal("You died", Embed((await rig.Posted())[^1].Body).GetProperty("title").GetString());
    }

    [Fact]
    public async Task APostAsNameDiscordRefuses_IsFlagged_AndPostsGoOutUnderTheCharactersName()
    {
        Rig rig = new();
        DiscordDestinationRowViewModel row = rig.AddDestination(Webhook);
        row.PostAs = "Discord alerts";
        Assert.Contains("discord", row.UrlProblem, StringComparison.Ordinal);
        rig.Tick(DiscordEvents.Death);
        rig.Tab.Apply();

        rig.Feed.Line("You have been killed!");

        Assert.Equal("Fujin", Assert.Single(await rig.Posted()).Body.RootElement.GetProperty("username").GetString());
    }

    [Fact]
    public async Task TwoDestinationsWithOneName_AreFlagged_AndRenamingOneLeavesTheMomentsWhereTheyWere()
    {
        Rig rig = new();
        DiscordDestinationRowViewModel first = rig.AddDestination(Webhook, "Alerts");
        DiscordDestinationRowViewModel second = rig.AddDestination(Other, "Alerts");
        rig.Tick(DiscordEvents.Death, destination: "Alerts");
        Assert.True(first.HasUrlProblem && second.HasUrlProblem);
        Assert.NotNull(rig.Tab.SaveWarning);

        second.Name = "Chat";
        Assert.False(first.HasUrlProblem || second.HasUrlProblem);
        Assert.Null(rig.Tab.SaveWarning);
        rig.Tab.Apply();

        rig.Feed.Line("You have been killed!");

        Assert.Equal("Alerts", rig.Moment(DiscordEvents.Death).Destination);
        Assert.Equal(Webhook, Assert.Single(await rig.Posted()).Url);
    }
}
