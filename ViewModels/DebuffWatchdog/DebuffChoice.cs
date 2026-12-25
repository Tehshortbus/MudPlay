using MudPlay.Game.Spells;

namespace MudPlay.ViewModels.DebuffWatchdog;

// A debuff from the spell book the user can add to a boss's setup. Blocked says why it
// can't land on this boss (its spell immunity), null when it can; a blocked one is
// listed struck through and can't be picked.
public sealed record DebuffChoice(BossDebuffSpell Spell, string? Blocked = null)
{
    public string Text => $"{Spell.Name} ({Spell.Code}) — {(Spell.AtRoom ? "room" : "boss")}, {(int)Spell.Lasts.TotalSeconds}s";
    public bool CanAdd => Blocked is null;
    public string Tip => Blocked is { } why ? $"Can't be cast on this boss: {why}." : "Lands on this boss.";
}
