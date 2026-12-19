using MudPlay.Models.Settings;

namespace MudPlay.Services;

// A board read from BBS.INI, and the settings it had that MudPlay leaves behind.
public sealed record MegaMudBbsRead(BbsProfile Board, IReadOnlyList<string> LeftBehind);
