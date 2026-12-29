using System.Text;
using MudPlay.Game.Discord;
using MudPlay.Models.Profile;

namespace MudPlay.Services;

// The bug report's "Discord" section: what decides whether a moment posts and
// where — the switch, the destinations by name and whether each can be posted to,
// the moments ticked with their destinations, the watch list's size — and how the
// sender is doing. Never a webhook address, open or encrypted: one is a key to
// its channel, and reports are posted in public.
public static class BugReportDiscord
{
    public const string Heading = "Discord";

    public static string Build(AppServices svc)
    {
        ArgumentNullException.ThrowIfNull(svc);
        DiscordSettings settings = SettingsSection.Read<DiscordSettings>(svc.Profile.Current, ViewModels.Settings.DiscordSectionViewModel.TabKey);
        StringBuilder sb = new();
        sb.Append("Send to Discord: ").Append(settings.Enabled ? "on" : "OFF").Append('\n');

        IReadOnlyList<string> usable = svc.Discord.UsableDestinations;
        sb.Append("Destinations: ").Append(settings.Destinations.Count).Append('\n');
        foreach (DiscordDestinationSettings d in settings.Destinations)
        {
            string name = d.Name.Trim().Length > 0 ? d.Name.Trim() : "(unnamed)";
            sb.Append("  ").Append(name).Append(": ")
              .Append(string.IsNullOrEmpty(d.EncryptedWebhookUrl) ? "no address"
                  : usable.Contains(name, StringComparer.OrdinalIgnoreCase) ? "address set" : "address unreadable or not Discord's")
              .Append(d.MentionUserId.Trim().Length > 0 ? ", mentions a user" : string.Empty)
              .Append('\n');
        }

        List<string> on = new();
        foreach (DiscordEvent moment in DiscordEvents.All)
        {
            DiscordEventSettings set = DiscordNotifier.SettingFor(settings, moment);
            if (!set.Enabled) continue;
            string where = set.Destination.Trim().Length > 0 ? set.Destination.Trim() : "(first destination)";
            on.Add($"{moment.Id} → {where}{(set.Mention ? ", mention" : "")}{(moment.HasEvery ? $", every {set.Every}" : "")}");
        }
        sb.Append("Moments on: ").Append(on.Count == 0 ? "none" : string.Empty).Append('\n');
        foreach (string line in on) sb.Append("  ").Append(line).Append('\n');
        sb.Append("Watched items: ").Append(settings.WatchedItems.Count).Append('\n');
        sb.Append("Session summary owed: ").Append(svc.DiscordSessionLive ? "yes" : "no").Append('\n');

        global::MudPlay.Services.Discord.DiscordWebhookSender.Report report = svc.DiscordSender.Describe();
        sb.Append("Sender: ").Append(report.Pending).Append(" waiting, ").Append(report.Sent).Append(" sent, ")
          .Append(report.Dropped).Append(" dropped\n");
        sb.Append("Last failure: ").Append(report.LastFailure is { } failure
            ? $"{report.LastFailureAt:HH:mm:ss} {failure}" : "none").Append('\n');
        return sb.ToString();
    }
}
