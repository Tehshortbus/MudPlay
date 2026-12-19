namespace MudPlay.Services;

// Asks about each clash of one kind (a character, a setting, a loop) until the user
// answers Skip all or Replace all, then answers the rest of that kind the same way.
// ask is the prompt: title, body, the Replace button's word, how many are left.
public sealed class ImportConflicts(Func<string, string, string, int, Task<ImportConflictAnswer>> ask)
{
    private readonly Dictionary<string, bool> _forAll = new(StringComparer.Ordinal);

    public int Replaced { get; private set; }
    public int Skipped { get; private set; }

    // True to replace what MudPlay has.
    public async Task<bool> ReplaceAsync(string kind, string title, string body, string replaceLabel = "Replace", int remaining = 0)
    {
        if (!_forAll.TryGetValue(kind, out bool replace))
        {
            ImportConflictAnswer answer = await ask(title, body, replaceLabel, remaining);
            replace = answer is ImportConflictAnswer.Replace or ImportConflictAnswer.ReplaceAll;
            if (answer is ImportConflictAnswer.SkipAll or ImportConflictAnswer.ReplaceAll) _forAll[kind] = replace;
        }
        if (replace) Replaced++;
        else Skipped++;
        return replace;
    }
}
