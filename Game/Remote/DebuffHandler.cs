using MudPlay.Game.GameData;
using MudPlay.Game.Spells;
using MudPlay.Models.GameData;
using MudPlay.Services;

namespace MudPlay.Game.Remote;

// The @debuff command: a party member runs our Debuff Watchdog from afar.
//
//   @debuff <boss>                                 — run the cycle on the boss, as the
//       window's Run does, from the room next to it; answers "debuffing <boss>".
//   @debuff config <boss>                          — the debuffs we can cast on the boss,
//       numbered, each on (the cycle uses it) or off.
//   @debuff config <boss> <debuff or number> [on|off] — ticks or unticks one for the boss,
//       saved as a tick in the window is; with neither word it flips (user, 2026-12-27).
//
// A name several bosses share (the two Nahrs) is ticked for each of them, listed for the
// first, and run on the one whose room we stand next to. Refusals (no such boss or
// debuff, not next to its room, nothing ticked, a cycle already running) say why under
// the Warn setting.
//
// ExecuteCommands per the catalog, like @kill: an action on the sender's behalf, not a
// party signal. The cycle's own "@debuffing" party line is a different word, so it never
// reaches this handler.
public sealed class DebuffHandler : IDisposable
{
    private const string LogCategory = "RemoteCmd";
    public const string StartedReply = "debuffing {0}";

    private readonly RemoteCommandManager _engine;
    private readonly BossDebuffChoices _choices;
    private readonly BossDebuffRunner _runner;
    private readonly LogService? _log;
    private bool _disposed;

    public DebuffHandler(RemoteCommandManager engine, BossDebuffChoices choices, BossDebuffRunner runner,
        LogService? log = null)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(runner);
        _engine = engine;
        _choices = choices;
        _runner = runner;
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
        if (ctx.Args[0].Equals("config", StringComparison.OrdinalIgnoreCase))
        {
            if (ctx.Args.Count < 2) ctx.Refuse();
            else Config(ctx, ctx.Args.Skip(1).ToList());
            return;
        }
        Run(ctx, string.Join(' ', ctx.Args));
    }

    private void Run(RemoteCommandContext ctx, string named)
    {
        (IReadOnlyList<BossCandidate> bosses, string? refusal) = _choices.Find(named);
        string boss = bosses.FirstOrDefault()?.Name ?? named;
        foreach (BossCandidate b in bosses)
        {
            refusal = _runner.Start(b);
            boss = b.Name;
            if (refusal is null) break;
        }
        _log?.Log(LogSeverity.Info, LogCategory, refusal is null
            ? $"@debuff from {ctx.Sender}: cycle started on {boss}"
            : $"@debuff from {ctx.Sender}: '{named}' refused ({refusal})");
        if (refusal is not null) ctx.Refuse(refusal);
        else ctx.Reply(string.Format(System.Globalization.CultureInfo.InvariantCulture, StartedReply, boss));
    }

    // Boss names and debuff names both run to several words ("ancient black dragon",
    // "fog of sorrow"), so the words are read as the whole boss name first, then as the
    // longest boss name that leaves a debuff after it.
    private void Config(RemoteCommandContext ctx, IReadOnlyList<string> words)
    {
        string all = string.Join(' ', words);
        if (_choices.Find(all) is { Refusal: null } whole)
        {
            List(ctx, whole.Bosses);
            return;
        }
        bool? set = words[^1].ToLowerInvariant() switch { "on" => true, "off" => false, _ => null };
        int debuffEnd = set is null ? words.Count : words.Count - 1;
        string? firstRefusal = null;
        for (int split = debuffEnd - 1; split >= 1; split--)
        {
            (IReadOnlyList<BossCandidate> bosses, string? refusal) = _choices.Find(string.Join(' ', words.Take(split)));
            if (refusal is not null)
            {
                firstRefusal ??= refusal;
                continue;
            }
            string debuff = string.Join(' ', words.Skip(split).Take(debuffEnd - split));
            if (Usable(bosses[0]).Count == 0)
            {
                Refuse(ctx, $"no debuffs I can cast on {bosses[0].Name}");
                return;
            }
            if (Match(Usable(bosses[0]), debuff) is not { } option)
            {
                Refuse(ctx, $"no debuff '{debuff}' I can cast on {bosses[0].Name}");
                return;
            }
            bool on = set ?? !option.Enabled;
            foreach (BossCandidate b in bosses)
                _choices.SetEnabled(b.Number, b.Name, option.Spell.Code, on, $"@debuff from {ctx.Sender}");
            ctx.Reply($"{bosses[0].Name}: {Label(option.Spell)} {(on ? "on" : "off")}");
            return;
        }
        Refuse(ctx, firstRefusal ?? $"no boss named {all}");
    }

    private void List(RemoteCommandContext ctx, IReadOnlyList<BossCandidate> bosses)
    {
        BossCandidate boss = bosses[0];
        _log?.Log(LogSeverity.Info, LogCategory, $"@debuff config from {ctx.Sender}: {boss.Name}");
        IReadOnlyList<BossDebuffOption> usable = Usable(boss);
        if (usable.Count == 0)
        {
            ctx.Reply($"no debuffs I can cast on {boss.Name}");
            return;
        }
        InventoryQueryHandler.ReplyChunked(ctx, boss.Name,
            usable.Select((o, i) => $"{i + 1} {Label(o.Spell)} {(o.Enabled ? "on" : "off")}").ToList());
    }

    // The debuffs that land on the boss, in the window's order, which the numbers follow.
    private List<BossDebuffOption> Usable(BossCandidate boss) =>
        _choices.OptionsFor(boss.Number).Where(o => o.CanCast).ToList();

    // A debuff by its number in the list, its cast code, its name, or the one name that
    // holds what was sent.
    private static BossDebuffOption? Match(List<BossDebuffOption> usable, string debuff)
    {
        if (int.TryParse(debuff, out int n)) return n >= 1 && n <= usable.Count ? usable[n - 1] : null;
        foreach (BossDebuffOption o in usable)
            if (string.Equals(o.Spell.Code, debuff, StringComparison.OrdinalIgnoreCase)
                || string.Equals(o.Spell.Name, debuff, StringComparison.OrdinalIgnoreCase))
                return o;
        List<BossDebuffOption> holding = usable
            .Where(o => o.Spell.Name.Contains(debuff, StringComparison.OrdinalIgnoreCase)).ToList();
        return holding.Count == 1 ? holding[0] : null;
    }

    private static string Label(BossDebuffSpell spell) =>
        string.Equals(spell.Code, spell.Name, StringComparison.OrdinalIgnoreCase) ? spell.Code : $"{spell.Name} ({spell.Code})";

    private void Refuse(RemoteCommandContext ctx, string reason)
    {
        _log?.Log(LogSeverity.Info, LogCategory, $"@debuff config from {ctx.Sender}: refused ({reason})");
        ctx.Refuse(reason);
    }
}
