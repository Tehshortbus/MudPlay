using MudPlay.Game.Combat;
using MudPlay.Game.Inventory;
using MudPlay.Game.Remote;
using MudPlay.Services;
using MudPlay.Services.Patterns;

namespace MudPlay.Game.Discord;

// The moments read straight off the game's text, hooked to the notifier in one
// place so the client and its tests wire them the same way: the death line, a
// level trained, an item reaching the pack, chat, remote commands and the trigger
// messages. Moments that come from the client's own engines (a loop lap, a flee, a
// boss timer) are hooked where those engines are built.
public static class DiscordGameSignals
{
    public static void Attach(DiscordNotifier discord, MessageRouter router, DeathLineWatcher deaths,
        InventoryManager inventory, ChatRouter chat, TriggerEngine? triggers = null, RemoteCommandManager? remote = null)
    {
        ArgumentNullException.ThrowIfNull(discord);
        deaths.PlayerDied += () => discord.Notify(DiscordEvents.Death, "You died", "The game says you have been killed.");
        router.Subscribe(KnownPatterns.TrainAttainLevel, m =>
            discord.Notify(DiscordEvents.LevelUp, m.Groups.Count > 0 ? $"Reached level {m.Groups[0]}" : "Trained a level"));
        router.Subscribe(KnownPatterns.TrainAttainNextLevel, _ => discord.Notify(DiscordEvents.LevelUp, "Trained a level"));

        inventory.ItemTaken += (name, count) => discord.ItemObtained(name, count, "picked up");
        inventory.ItemBought += (name, count, _) => discord.ItemObtained(name, count, "bought");
        inventory.ItemReceived += (name, giver) => discord.ItemObtained(name, 1, $"handed over by {giver}");

        chat.EntryClassified += discord.ChatHeard;
        if (triggers is not null) triggers.PostToDiscord = (name, text, destination) => discord.Message(name, text, destination);
        if (remote is not null) remote.CommandHeard += discord.RemoteCommandHeard;
    }
}
