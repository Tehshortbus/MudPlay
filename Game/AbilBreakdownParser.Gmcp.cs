using System.Text.Json;

namespace MudPlay.Game;

// The server's ability breakdowns (Anomaly.Char.Abilities): raised as the same
// BreakdownParsed the text read raises, for each ability that changed and, with no
// contributions, for each one that's gone.
public sealed partial class AbilBreakdownParser
{
    public Func<bool>? GmcpOwnsAbilities { get; set; }
    private readonly Dictionary<int, JsonElement> _serverAbilities = new();
    // What the character was granted of each ability on the server's list; null while
    // no list is held. Swapped in whole with every list and never changed after: routes
    // are planned off the UI thread too, and read it there (MovementFilter).
    private volatile IReadOnlyDictionary<int, int>? _serverGranted;

    // Whether the server's own list of the character's abilities is held. It goes when
    // the server stops owning it (the link dropped, another character came in), and
    // until the next one nothing is known.
    public bool ServerListHeld => _serverGranted is not null;

    // What the character was granted of an ability, by the server's own list: a quest's
    // flag is such a grant, and it is the value the game's ability checks read
    // (GAME_MECHANICS "Quest-gated exits"). 0 for an ability the list leaves out or
    // that only a worn item or a spell gives; null while no list is held.
    public int? ServerGranted(int ability) =>
        _serverGranted is { } granted ? granted.GetValueOrDefault(ability) : null;

    public void ApplyGmcpAbilities(JsonElement? value)
    {
        if (value is null)
        {
            _serverAbilities.Clear();
            _serverGranted = null;
            return;
        }
        Dictionary<int, int> grantedNow = new();
        foreach (JsonElement row in value.Value.GetProperty("abilities").EnumerateArray())
            grantedNow[row.GetProperty("id").GetInt32()] =
                row.GetProperty("sources").TryGetProperty("granted", out JsonElement granted)
                && granted.ValueKind == JsonValueKind.Number ? granted.GetInt32() : 0;
        _serverGranted = grantedNow;

        HashSet<int> present = new();
        foreach (JsonElement row in value.Value.GetProperty("abilities").EnumerateArray())
        {
            int id = row.GetProperty("id").GetInt32();
            present.Add(id);
            if (_serverAbilities.TryGetValue(id, out JsonElement previous) && JsonElement.DeepEquals(previous, row)) continue;
            _serverAbilities[id] = row.Clone();
            // A null source isn't a contribution; a zero one is.
            List<AbilContribution> sources = new();
            foreach (JsonProperty source in row.GetProperty("sources").EnumerateObject())
                if (source.Value.ValueKind != JsonValueKind.Null) sources.Add(new(source.Name, source.Value.GetInt32()));
            BreakdownParsed?.Invoke(new(id, sources, row.GetProperty("total").GetInt32(), row.GetProperty("aggregation").GetString()!));
        }

        foreach (int absent in _serverAbilities.Keys.Where(id => !present.Contains(id)).ToArray())
        {
            _serverAbilities.Remove(absent);
            BreakdownParsed?.Invoke(new(absent, Array.Empty<AbilContribution>(), 0));
        }
    }
}
