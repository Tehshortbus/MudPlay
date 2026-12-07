using System.Globalization;
using System.Text.RegularExpressions;

namespace MudPlay.Game;

// The time left a Paradigm line prints for a boss mark, a respawn or an active spell,
// rounded down: `126s` under 5 minutes, `42m` under an hour, `5h` under a day, and
// `6d 23h 14m` from a day up.
public static partial class EngineTimeLeft
{
    public static bool TryParse(string text, out TimeSpan left)
    {
        left = TimeSpan.Zero;
        Match m = Form().Match(text.Trim());
        if (!m.Success) return false;
        foreach (Capture part in m.Groups["part"].Captures)
        {
            string p = part.Value;
            if (!int.TryParse(p.AsSpan(0, p.Length - 1), NumberStyles.None, CultureInfo.InvariantCulture, out int n))
                return false;
            left += p[^1] switch
            {
                'd' => TimeSpan.FromDays(n),
                'h' => TimeSpan.FromHours(n),
                'm' => TimeSpan.FromMinutes(n),
                _ => TimeSpan.FromSeconds(n),
            };
        }
        return true;
    }

    [GeneratedRegex(@"^(?:(?<part>\d{1,6}[dhms])\s*)+$", RegexOptions.CultureInvariant)]
    private static partial Regex Form();
}
