using System.Text.RegularExpressions;

namespace MudPlay.Game.Combat;

// What a damage line says the dealer did, for the Combat Round Meter's per-attack
// figures: the line with its two sides and its damage taken out. "Bob slashes the
// orc for 12 damage!" is "slashes"; "You cast a fireball at the orc" is "cast a
// fireball at"; "Acid sears the orc" (our own spell, naming no caster) is "Acid sears".
// The game words every weapon's and spell's hit its own way, so the words it leaves
// are what tells one attack from another.
public static partial class DamageAttackLabel
{
    private const int MaxLength = 40;

    [GeneratedRegex(@"^(?<pre>.+?) for \d+ (?:points )?damage[!.]\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex ForDamage();

    [GeneratedRegex(@",? (?:causing|doing|does|taking) (?:you )?\d+ damage(?: to your foes)?[!.]\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex EffectTail();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();

    // source and target are the names as the line carries them (DamageLineAttributor's
    // reading, before any display name); DamageLineAttributor.Self is "you".
    public static string Of(string line, string? source, string? target)
    {
        ArgumentNullException.ThrowIfNull(line);
        string text = line.Trim();
        string pre = ForDamage().Match(text) is { Success: true } m ? m.Groups["pre"].Value
            : EffectTail().Replace(text, string.Empty);
        foreach (string? side in new[] { source, target })
        {
            if (string.IsNullOrWhiteSpace(side)) continue;
            string name = side == DamageLineAttributor.Self ? "you" : side;
            pre = Regex.Replace(pre, $@"\b(?:the )?{Regex.Escape(name)}\b(?!')", " ",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
        string label = Spaces().Replace(pre, " ").Trim(' ', ',', '.', '!');
        if (label.Length == 0) return "hit";
        return label.Length > MaxLength ? label[..MaxLength].TrimEnd() + "…" : label;
    }
}
