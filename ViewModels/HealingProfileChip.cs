namespace MudPlay.ViewModels;

// One combat profile chip on the Party & Healing window's Healing tab; the lit one is
// the profile being edited.
public sealed record HealingProfileChip(int Index, string Name, bool IsActive);
