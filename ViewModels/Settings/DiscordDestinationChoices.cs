using MudPlay.Models.Profile;
using MudPlay.Services;

namespace MudPlay.ViewModels.Settings;

// The destination picker the Trigger and Event editors show beside their Discord
// message: the loaded character's destinations by name, after the choice that
// leaves it to the Discord tab's Trigger and event messages row. A saved name the
// character no longer has stays listed, so opening and saving an editor never
// drops it; the post goes to the row's destination until the name exists again.
public static class DiscordDestinationChoices
{
    public const string RowDefault = "(the Discord tab's choice)";

    public static IReadOnlyList<string> NamesOf(CharacterProfile? profile) =>
        SettingsSection.Read<DiscordSettings>(profile, DiscordSectionViewModel.TabKey).Destinations
            .Select(d => d.Name.Trim()).Where(n => n.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public static IReadOnlyList<string> Options(IReadOnlyList<string>? names, string? saved)
    {
        List<string> options = [RowDefault, .. names ?? []];
        if (!string.IsNullOrWhiteSpace(saved) && !options.Contains(saved.Trim(), StringComparer.OrdinalIgnoreCase))
            options.Add(saved.Trim());
        return options;
    }

    public static string Selected(IReadOnlyList<string> options, string? saved) =>
        string.IsNullOrWhiteSpace(saved) ? RowDefault
        : options.FirstOrDefault(o => o.Equals(saved.Trim(), StringComparison.OrdinalIgnoreCase)) ?? RowDefault;

    public static string? ToSaved(string? selected) =>
        string.IsNullOrWhiteSpace(selected) || selected == RowDefault ? null : selected.Trim();
}
