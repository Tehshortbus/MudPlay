using MudPlay.Game.Spells;

namespace MudPlay.ViewModels.DebuffWatchdog;

// A debuff from the spell book the user can add to a boss's setup.
public sealed record DebuffChoice(BossDebuffSpell Spell)
{
    public string Text => $"{Spell.Name} ({Spell.Code}) — {(Spell.AtRoom ? "room" : "boss")}, {(int)Spell.Lasts.TotalSeconds}s";
}
