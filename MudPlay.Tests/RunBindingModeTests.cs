using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace MudPlay.Tests;

// A Run's Text binds two-way unless told otherwise. With a StringFormat the text it
// shows differs from its source, so Avalonia writes it back, reads the source again,
// formats it again, and never stops: the Daily chip in Quest Status froze the client
// that way (Hang-20261203-205305; a real-click probe ended in a stack overflow). Every
// formatted Run in the client's XAML binds one-way.
public sealed partial class RunBindingModeTests
{
    [Fact]
    public void EveryFormattedRun_BindsOneWay()
    {
        string root = RepoRoot();
        string[] offenders = new[] { "Views", "Controls" }
            .SelectMany(d => Directory.GetFiles(Path.Combine(root, d), "*.axaml", SearchOption.AllDirectories))
            .SelectMany(file => FormattedRun().Matches(File.ReadAllText(file))
                .Where(m => !m.Value.Contains("Mode=OneWay"))
                .Select(m => $"{Path.GetRelativePath(root, file)}: {m.Value}"))
            .ToArray();

        Assert.Empty(offenders);
    }

    [GeneratedRegex(@"<Run\b[^>]*?Text=""\{Binding [^""]*StringFormat[^""]*""")]
    private static partial Regex FormattedRun();

    private static string RepoRoot([CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, ".."));
}
