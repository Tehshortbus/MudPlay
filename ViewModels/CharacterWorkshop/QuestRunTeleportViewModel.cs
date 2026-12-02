using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Game.Quests.Runner;

namespace MudPlay.ViewModels.CharacterWorkshop;

// One teleport a picked quest's run needs that automatic walks may not use: the
// player's to allow for this run, before Start. Ticking it changes nothing on
// Settings → Teleports.
public sealed partial class QuestRunTeleportViewModel : ObservableObject
{
    private readonly Action _changed;

    public QuestRunTeleportViewModel(QuestRunTeleport teleport, Action changed)
    {
        Teleport = teleport ?? throw new ArgumentNullException(nameof(teleport));
        _changed = changed ?? throw new ArgumentNullException(nameof(changed));
    }

    public QuestRunTeleport Teleport { get; }

    // "Allow for this run: Dragon's Teeth Hills (2/487) ⇄ Stone Tunnel, Hole Up (2/1306)".
    public string Label => $"Allow for this run: {Teleport.Title}";

    // "The way to 2/2518 (commander markus) uses it."
    public string For => Teleport.For.Length == 0 ? string.Empty : $"The way to {Teleport.For} uses it.";

    [ObservableProperty] private bool _isAllowed;

    partial void OnIsAllowedChanged(bool value) => _changed();
}
