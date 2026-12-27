namespace MudPlay.ViewModels;

// A click the Party & Healing simulation plays on its next round. Target null is the
// whole party; Cures names the ailment a chip click cures ("held", "poisoned", …).
public sealed record SimulatedClick(PartyFrameRowViewModel? Target, string Spell, string What, string? Cures = null);
