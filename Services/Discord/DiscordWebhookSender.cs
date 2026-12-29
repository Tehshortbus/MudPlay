using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace MudPlay.Services.Discord;

// Posts to Discord webhooks off the UI thread. Posts wait in one queue and go out
// in order, one at a time: Discord holds a webhook to a few posts a second and
// answers 429 with how long to wait, which is waited out and the post retried, so
// a burst arrives late rather than lost. The queue is capped; past the cap the
// oldest waiting post is dropped, with a warning, so a webhook that never answers
// can't grow it without end.
//
// A webhook address is a key to its channel, so it is never logged or put in an
// error: the log and the bug report name the destination instead.
//
// One for the client's lifetime. Closing the client waits a moment on
// WhenIdleAsync, so a session summary queued as it closes gets out.
public sealed class DiscordWebhookSender
{
    public const int QueueCap = 50;
    private const int RetriesOn429 = 3;
    private static readonly TimeSpan LongestRetryWait = TimeSpan.FromMinutes(1);

    private readonly HttpClient _http;
    private readonly LogService? _log;
    private readonly Func<TimeSpan, Task> _delay;
    private readonly Func<DateTimeOffset> _clock;
    private readonly Channel<Item> _queue;

    // Guards the counts and the idle signal, which the pump and the UI thread share.
    private readonly object _stateLock = new();
    private int _pending;
    private TaskCompletionSource _idle = Completed();
    private int _sent;
    private int _dropped;
    private string? _lastFailure;
    private DateTimeOffset? _lastFailureAt;

    private readonly record struct Item(string Destination, string Url, DiscordPost Post);

    // handler is the HTTP stack (a test's stands in for Discord); delay waits out a
    // 429, a test's returns at once.
    public DiscordWebhookSender(LogService? log = null, HttpMessageHandler? handler = null,
        Func<TimeSpan, Task>? delay = null, Func<DateTimeOffset>? clock = null)
    {
        _log = log;
        _http = handler is null ? new HttpClient() : new HttpClient(handler);
        _http.Timeout = TimeSpan.FromSeconds(15);
        _delay = delay ?? (static wait => Task.Delay(wait));
        _clock = clock ?? (static () => DateTimeOffset.Now);
        _queue = Channel.CreateBounded<Item>(
            new BoundedChannelOptions(QueueCap) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true },
            OnDropped);
        _ = Task.Run(PumpAsync);
    }

    // Only Discord's own webhook addresses are posted to: a pasted address that
    // points anywhere else is refused, so a settings file can't send the client's
    // reports to someone's server.
    public static bool IsWebhookUrl(string? url) =>
        Uri.TryCreate(url?.Trim(), UriKind.Absolute, out Uri? uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.Host is "discord.com" or "discordapp.com" or "ptb.discord.com" or "canary.discord.com"
        && uri.AbsolutePath.StartsWith("/api/webhooks/", StringComparison.Ordinal);

    public void Enqueue(string destination, string url, DiscordPost post)
    {
        if (!IsWebhookUrl(url)) return;
        lock (_stateLock)
        {
            if (_pending++ == 0) _idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        if (!_queue.Writer.TryWrite(new Item(destination, url.Trim(), post)))
            Settle();
    }

    // The tab's Send test: straight out, not queued, and the answer handed back —
    // null when Discord took it, else what went wrong in words.
    public Task<string?> SendNowAsync(string destination, string url, DiscordPost post) =>
        IsWebhookUrl(url)
            ? PostAsync(new Item(destination, url.Trim(), post))
            : Task.FromResult<string?>("That isn't a Discord webhook address (https://discord.com/api/webhooks/…).");

    // Completes once every post queued so far has gone out or been given up.
    public Task WhenIdleAsync()
    {
        lock (_stateLock) return _idle.Task;
    }

    public readonly record struct Report(int Pending, int Sent, int Dropped, string? LastFailure, DateTimeOffset? LastFailureAt);

    public Report Describe()
    {
        lock (_stateLock) return new Report(_pending, _sent, _dropped, _lastFailure, _lastFailureAt);
    }

    private async Task PumpAsync()
    {
        await foreach (Item item in _queue.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            await PostAsync(item).ConfigureAwait(false);
            Settle();
        }
    }

    // Never throws: a throw would stop the pump, leaving every later post queued for
    // good, and would reach the tab's Send test button as a crash. What went wrong is
    // handed back in words instead.
    private async Task<string?> PostAsync(Item item)
    {
        for (int attempt = 0; ; attempt++)
        {
            string? error;
            try
            {
                string json = item.Post.ToJson();
                using HttpRequestMessage request = new(HttpMethod.Post, item.Url)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json"),
                };
                using HttpResponseMessage response = await _http.SendAsync(request).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    lock (_stateLock) _sent++;
                    return null;
                }
                string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.TooManyRequests && attempt < RetriesOn429)
                {
                    TimeSpan wait = RetryAfter(response, body);
                    _log?.Info("Discord", $"{item.Destination}: Discord asked the client to wait {wait.TotalSeconds:0.#} s; the post goes after it.");
                    await _delay(wait).ConfigureAwait(false);
                    continue;
                }
                error = $"Discord answered {(int)response.StatusCode} {response.ReasonPhrase}" + DiscordMessage(body);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                // A TaskCanceledException here is the HTTP timeout. The exception's
                // text can quote the address it was posting to.
                error = "Discord could not be reached: " + ex.Message.Replace(item.Url, "[webhook]", StringComparison.Ordinal);
            }
            catch (Exception ex)
            {
                // Only the type: the message could quote the address.
                error = $"The post could not be sent ({ex.GetType().Name}).";
            }
            lock (_stateLock)
            {
                _lastFailure = $"{item.Destination}: {error}";
                _lastFailureAt = _clock();
            }
            _log?.Warn("Discord", $"{item.Destination}: post not sent. {error}");
            return error;
        }
    }

    // Discord says how long in the body's retry_after (seconds) and the
    // Retry-After header; a wait past a minute is held to one.
    private static TimeSpan RetryAfter(HttpResponseMessage response, string body)
    {
        double seconds = 1;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("retry_after", out JsonElement after)
                && after.ValueKind == JsonValueKind.Number && after.TryGetDouble(out double s))
                seconds = s;
        }
        catch (JsonException)
        {
            if (response.Headers.RetryAfter?.Delta is { } delta) seconds = delta.TotalSeconds;
        }
        TimeSpan wait = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return wait > LongestRetryWait ? LongestRetryWait : wait;
    }

    private static string DiscordMessage(string body)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(body);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("message", out JsonElement m)
                && m.ValueKind == JsonValueKind.String && m.GetString() is { Length: > 0 } text
                ? $" ({text})" : string.Empty;
        }
        catch (JsonException)
        {
            return string.Empty;
        }
    }

    private void OnDropped(Item item)
    {
        lock (_stateLock) _dropped++;
        _log?.Warn("Discord", $"{item.Destination}: too many posts waiting; the oldest was dropped.");
        Settle();
    }

    private void Settle()
    {
        lock (_stateLock)
        {
            if (_pending > 0 && --_pending == 0) _idle.TrySetResult();
        }
    }

    private static TaskCompletionSource Completed()
    {
        TaskCompletionSource done = new();
        done.SetResult();
        return done;
    }
}
