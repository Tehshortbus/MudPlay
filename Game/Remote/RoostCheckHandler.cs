using System.Globalization;
using MudPlay.Models.GameData;

namespace MudPlay.Game.Remote;

// The @roostcheck <mark> <fare> remote command: a leader at a roost asks whether this
// character can take the flight (PartyRoostCheck). The answer is `Roost <mark>: ok`, or
// what is lacking, comma-separated: `no mark` (the mark is known not held), `mark
// unknown` (never read), `short <copper>` or `purse unknown`. Mark 0 asks only about
// the fare. Party-whitelist gated (catalog None): the answer gives away one yes or no
// and whether the fare is covered. A malformed ask is dropped: the only sender is
// another MudPlay client.
public sealed class RoostCheckHandler : IDisposable
{
    private const string Command = "@roostcheck";

    private readonly RemoteCommandManager _engine;
    private readonly Func<int, int?> _markValue;
    private readonly Func<long?> _purse;
    private bool _disposed;

    // markValue: this character's known value of an ability (null when unknown);
    // purse: the copper they carry, null before the inventory is read.
    public RoostCheckHandler(RemoteCommandManager engine, Func<int, int?> markValue, Func<long?> purse)
    {
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _markValue = markValue ?? throw new ArgumentNullException(nameof(markValue));
        _purse = purse ?? throw new ArgumentNullException(nameof(purse));

        if (!RemoteCommandCatalog.TryGetCategory(Command, out PlayerRemoteControls category))
            throw new InvalidOperationException($"RemoteCommandCatalog missing entry for '{Command}'.");
        _engine.RegisterHandler(Command, category, OnRoostCheck);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _engine.UnregisterHandler(Command);
    }

    private void OnRoostCheck(RemoteCommandContext ctx)
    {
        if (ctx.Args.Count < 2
            || !int.TryParse(ctx.Args[0], NumberStyles.None, CultureInfo.InvariantCulture, out int mark)
            || !long.TryParse(ctx.Args[1], NumberStyles.None, CultureInfo.InvariantCulture, out long fare))
            return;
        ctx.Reply(string.Create(CultureInfo.InvariantCulture, $"Roost {mark}: {Answer(mark, fare)}"));
    }

    private string Answer(int mark, long fare)
    {
        List<string> lacking = new();
        if (mark > 0)
        {
            int? held = _markValue(mark);
            if (held is null) lacking.Add("mark unknown");
            else if (held < 1) lacking.Add("no mark");
        }
        if (fare > 0)
        {
            long? purse = _purse();
            if (purse is null) lacking.Add("purse unknown");
            else if (purse < fare) lacking.Add(string.Create(CultureInfo.InvariantCulture, $"short {fare - purse}"));
        }
        return lacking.Count == 0 ? "ok" : string.Join(", ", lacking);
    }
}
