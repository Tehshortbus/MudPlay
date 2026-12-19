using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// The Skip / Replace / Skip all / Replace all prompt behind every import clash.
public sealed class ImportConflictsTests
{
    [Fact]
    public async Task AnAllAnswer_AnswersTheRestOfItsKind_WithoutAsking()
    {
        Queue<ImportConflictAnswer> answers = new([ImportConflictAnswer.Skip, ImportConflictAnswer.ReplaceAll, ImportConflictAnswer.SkipAll]);
        List<string> asked = new();
        ImportConflicts conflicts = new((title, body, replace, remaining) =>
        {
            asked.Add(body);
            return Task.FromResult(answers.Dequeue());
        });

        bool[] results =
        [
            await conflicts.ReplaceAsync("loop", "t", "loop 1"),
            await conflicts.ReplaceAsync("loop", "t", "loop 2"),
            await conflicts.ReplaceAsync("loop", "t", "loop 3"),
            await conflicts.ReplaceAsync("setting", "t", "setting 1"),
            await conflicts.ReplaceAsync("setting", "t", "setting 2"),
        ];

        Assert.Equal(new[] { false, true, true, false, false }, results);
        Assert.Equal(new[] { "loop 1", "loop 2", "setting 1" }, asked);
        Assert.Equal((2, 3), (conflicts.Replaced, conflicts.Skipped));
    }
}
