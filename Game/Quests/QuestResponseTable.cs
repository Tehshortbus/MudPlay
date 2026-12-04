using System.IO;
using System.Text.Json;

namespace MudPlay.Game.Quests;

// The first line of each Stock quest response, with the quest steps (flag, value) whose
// lines print it. Stock's imported textblocks keep a quest line's `text N` but not the
// words, which only the engine's own text file holds, so the words come from the
// bundled seed generated from the 1.11p text file (Defaults/QuestResponses.stock.seed.json;
// GAME_MECHANICS "Quest responses on Stock").
public sealed class QuestResponseTable
{
    private readonly Dictionary<string, IReadOnlyList<(int Flag, int Value)>> _byLine;

    public QuestResponseTable(IEnumerable<(string Line, IReadOnlyList<(int Flag, int Value)> Steps)> responses)
    {
        ArgumentNullException.ThrowIfNull(responses);
        _byLine = new(StringComparer.Ordinal);
        foreach ((string line, IReadOnlyList<(int Flag, int Value)> steps) in responses)
            if (line.Trim() is { Length: > 0 } key && steps.Count > 0) _byLine[key] = steps;
    }

    public int Count => _byLine.Count;

    // The steps whose response starts with this line; empty for any other line.
    public IReadOnlyList<(int Flag, int Value)> StepsFor(string line) =>
        _byLine.TryGetValue(line.Trim(), out IReadOnlyList<(int Flag, int Value)>? steps) ? steps : Array.Empty<(int, int)>();

    // The seed file: [{ "Line": …, "Steps": [{ "Flag": …, "Value": … }] }]. An empty
    // table when the file is missing or unreadable: recognising responses is a help to
    // a Stock run, never a condition of one.
    public static QuestResponseTable Load(string path)
    {
        List<(string, IReadOnlyList<(int, int)>)> rows = new();
        try
        {
            using FileStream file = File.OpenRead(path);
            using JsonDocument doc = JsonDocument.Parse(file);
            foreach (JsonElement row in doc.RootElement.EnumerateArray())
            {
                if (row.GetProperty("Line").GetString() is not { } line) continue;
                List<(int, int)> steps = new();
                foreach (JsonElement step in row.GetProperty("Steps").EnumerateArray())
                    steps.Add((step.GetProperty("Flag").GetInt32(), step.GetProperty("Value").GetInt32()));
                rows.Add((line, steps));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
                                       or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            // The responses read before the fault stand; a missing seed is an empty table.
        }
        return new QuestResponseTable(rows);
    }
}
