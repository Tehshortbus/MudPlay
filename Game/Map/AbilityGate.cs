namespace MudPlay.Game.Map;

// The window a character's own value of an ability has to lie in for a way to be open to
// them. A quest's flag is such an ability: the Small Pyramid's entrance asks for the
// Sunstone flag at 2 or more (`(Ability: 134 w/value 2 to 999)`), and its spoken passage
// for 9 or more (`checkability 134 9` ahead of the room command's `remoteaction`). The
// game checks the value the character was granted, not what a worn item or a spell adds
// (GAME_MECHANICS "Quest-gated exits"). Max is int.MaxValue with no cap.
public readonly record struct AbilityGate(int Ability, int Min, int Max = int.MaxValue)
{
    public bool Admits(int value) => value >= Min && value <= Max;

    // "at 9 or more", "at 1 to 2", "at exactly 999", "at 2 or less".
    public string Describe() =>
        Max == int.MaxValue ? $"at {Min} or more"
        : Min == Max ? $"at exactly {Min}"
        : Min <= 0 ? $"at {Max} or less"
        : $"at {Min} to {Max}";
}
