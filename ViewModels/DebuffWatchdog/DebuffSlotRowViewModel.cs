using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Game.Spells;
using MudPlay.Models.Profile;

namespace MudPlay.ViewModels.DebuffWatchdog;

// One debuff of the selected boss's setup. Ticking it on or off saves at once (saved).
// Blocked says why it can't land on this boss (set up before its immunity was read, or
// from another boss's copy): it is shown struck through and never cast.
public sealed partial class DebuffSlotRowViewModel : ObservableObject
{
    private readonly Action _saved;

    // spell: what the spell book makes of it, null when this character can't cast it.
    public DebuffSlotRowViewModel(BossDebuffSlot slot, BossDebuffSpell? spell, Action saved, string? blocked = null)
    {
        Blocked = blocked;
        Slot = slot;
        Spell = spell;
        _saved = saved;
        _enabled = slot.Enabled;
    }

    public BossDebuffSlot Slot { get; }
    public BossDebuffSpell? Spell { get; }
    public string Name => Spell?.Name ?? Slot.Spell;
    public string Code => Slot.Spell;
    public string? Blocked { get; }
    public bool IsBlocked => Blocked is not null;
    public bool CanCast => Spell is not null && Blocked is null;
    public string? BlockedTip => Blocked is { } why ? $"Can't be cast on this boss: {why}." : null;
    public string AimText => Spell is not { } s ? "—" : s.AtRoom ? "room" : "boss";
    public string LastsText => Spell is not { } s ? "not known" : $"{(int)s.Lasts.TotalSeconds}s";
    public TimeSpan Lasts => Spell?.Lasts ?? TimeSpan.Zero;

    [ObservableProperty] private bool _enabled;

    partial void OnEnabledChanged(bool value)
    {
        if (Slot.Enabled == value) return;
        Slot.Enabled = value;
        _saved();
    }
}
