using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Game.Spells;

namespace MudPlay.ViewModels.DebuffWatchdog;

// One debuff in the Apply to all bosses menu: ticked, it is turned on for every boss it
// can land on; unticked, it is turned off for every boss. LandsText says on how many of
// the bosses it can land.
public sealed partial class ApplyAllDebuffRowViewModel : ObservableObject
{
    public ApplyAllDebuffRowViewModel(BossDebuffSpell spell, bool on, int landsOn, int bosses)
    {
        Spell = spell;
        _on = on;
        LandsText = $"lands on {landsOn} of {bosses}";
    }

    public BossDebuffSpell Spell { get; }
    public string Label => string.Equals(Spell.Name, Spell.Code, StringComparison.OrdinalIgnoreCase)
        ? Spell.Code : $"{Spell.Name} ({Spell.Code})";
    public string LandsText { get; }

    [ObservableProperty] private bool _on;
}
