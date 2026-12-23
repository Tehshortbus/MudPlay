namespace MudPlay.Models.Profile;

// One roost mark's value as last read (RoostMarks), where from (`GMCP`, `abil`,
// standing in the roost) and when.
public sealed record RoostMarkReading(int Value, string Source, DateTimeOffset ReadUtc);
