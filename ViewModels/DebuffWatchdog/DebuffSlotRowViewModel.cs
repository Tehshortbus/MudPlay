using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Game.Spells;

namespace MudPlay.ViewModels.DebuffWatchdog;

// One debuff of the selected boss's list: every debuff in the spell book is one. Ticking
// it on or off saves the choice for this boss at once (toggled). Blocked says why it
// can't land on this boss (its spell immunity): it is shown struck through, can't be
// ticked, and is never cast.
public sealed partial class DebuffSlotRowViewModel : ObservableObject
{
    private readonly Action<string, bool> _toggled;

    public DebuffSlotRowViewModel(BossDebuffOption option, Action<string, bool> toggled)
    {
        Spell = option.Spell;
        Blocked = option.Blocked;
        _toggled = toggled;
        _enabled = option.Enabled;
    }

    public BossDebuffSpell Spell { get; }
    public string Name => Spell.Name;
    public string Code => Spell.Code;
    public string? Blocked { get; }
    public bool IsBlocked => Blocked is not null;
    public bool CanCast => Blocked is null;
    public bool Used => Enabled && CanCast;
    public string? BlockedTip => Blocked is { } why ? $"Can't be cast on this boss: {why}." : null;
    public string AimText => Spell.AtRoom ? "room" : "boss";
    public string LastsText => $"{(int)Spell.Lasts.TotalSeconds}s";
    public TimeSpan Lasts => Spell.Lasts;

    [ObservableProperty] private bool _enabled;

    partial void OnEnabledChanged(bool value) => _toggled(Code, value);
}
