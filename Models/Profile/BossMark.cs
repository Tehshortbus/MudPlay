namespace MudPlay.Models.Profile;

// A boss mark on a Paradigm realm with personal boss spawns: this character can't fight
// the monster until Until. Until is null when only the room's `(Petrified)` tag has
// shown the mark, which says nothing of how long it has left.
public sealed record BossMark(DateTimeOffset? Until, DateTimeOffset NotedUtc);
