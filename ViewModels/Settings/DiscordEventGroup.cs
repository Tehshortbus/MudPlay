namespace MudPlay.ViewModels.Settings;

public sealed record DiscordEventGroup(string Title, IReadOnlyList<DiscordEventRowViewModel> Rows);
