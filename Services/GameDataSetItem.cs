namespace MudPlay.Services;

// One thing Manage Game Data Sets can copy or move on its own: a loop file (or an
// empty nav folder), a message edit, one record's Game Data Browser edit at one
// tier, a discovered item or monster, or a set's discovered rooms or shops. Group
// is how the dialog gathers them (a loop's folder, an edit's table); Key says what
// GameDataSetManager takes across and is read only by it.
public sealed record GameDataSetItem(GameDataSetPart Part, string Group, string Label, string Key);
