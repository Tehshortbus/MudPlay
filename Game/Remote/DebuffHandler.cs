using MudPlay.Models.GameData;
using MudPlay.Services;

namespace MudPlay.Game.Remote;

// The @debuff <boss> command: a party member asks us to run the Debuff Watchdog's cycle
// on a boss, as the window's Run button would, from the room next to it. Started, it
// answers "debuffing <boss>" on the channel it came in on; the first step in goes on the
// next round. Refused (no such boss, not next to its room, nothing ticked, a cycle
// already running), it says why under the Warn setting.
//
// ExecuteCommands per the catalog, like @kill: an action on the sender's behalf, not a
// party signal. The cycle's own "@debuffing" party line is a different word, so it never
// reaches this handler.
public sealed class DebuffHandler : IDisposable
{
    private const string LogCategory = "RemoteCmd";
    public const string StartedReply = "debuffing {0}";

    private readonly RemoteCommandManager _engine;
    // Starts the cycle on the boss named: the boss's name, and why it didn't start (null
    // when it did).
    private readonly Func<string, (string Boss, string? Refusal)> _start;
    private readonly LogService? _log;
    private bool _disposed;

    public DebuffHandler(RemoteCommandManager engine, Func<string, (string Boss, string? Refusal)> start,
        LogService? log = null)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(start);
        _engine = engine;
        _start = start;
        _log = log;

        if (!RemoteCommandCatalog.TryGetCategory("@debuff", out PlayerRemoteControls category))
            throw new InvalidOperationException("RemoteCommandCatalog missing entry for '@debuff'.");
        _engine.RegisterHandler("@debuff", category, OnDebuff);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _engine.UnregisterHandler("@debuff");
    }

    private void OnDebuff(RemoteCommandContext ctx)
    {
        if (ctx.Args.Count == 0)
        {
            ctx.Refuse();
            return;
        }

        // Boss names run to several words ("ancient black dragon").
        string named = string.Join(' ', ctx.Args);
        (string boss, string? refusal) = _start(named);
        _log?.Log(LogSeverity.Info, LogCategory, refusal is null
            ? $"@debuff from {ctx.Sender}: cycle started on {boss}"
            : $"@debuff from {ctx.Sender}: '{named}' refused ({refusal})");
        if (refusal is not null) ctx.Refuse(refusal);
        else ctx.Reply(string.Format(System.Globalization.CultureInfo.InvariantCulture, StartedReply, boss));
    }
}
