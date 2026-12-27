using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace MudPlay.Tests;

// A StaticResource whose key no dictionary defines throws while its window loads, so
// the window crashes the client the moment it opens. One inside a template only
// throws once that template is built, which can be long after the typo shipped, as a
// party member's WAIT chip was. Every key a view takes by StaticResource is defined
// by an x:Key in the client's XAML.
public sealed class StaticResourceKeysTests
{
    [Fact]
    public void EveryStaticResourceKey_IsDefined()
    {
        string root = RepoRoot();
        string[] xaml = new[] { "Views", "Controls", "Themes" }
            .Select(folder => Path.Combine(root, folder))
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.GetFiles(folder, "*.axaml", SearchOption.AllDirectories))
            .Append(Path.Combine(root, "App.axaml"))
            .Where(File.Exists)
            .ToArray();

        Regex defined = new("x:Key=\"([^\"]+)\"");
        Regex used = new(@"\{StaticResource\s+([A-Za-z0-9_.]+)\s*\}");
        HashSet<string> keys = new(StringComparer.Ordinal);
        foreach (string file in xaml)
            foreach (Match m in defined.Matches(File.ReadAllText(file)))
                keys.Add(m.Groups[1].Value);

        List<string> missing = new();
        foreach (string file in xaml)
            foreach (Match m in used.Matches(File.ReadAllText(file)))
                if (!keys.Contains(m.Groups[1].Value))
                    missing.Add($"{Path.GetRelativePath(root, file).Replace('\\', '/')}: {m.Groups[1].Value}");

        Assert.Empty(missing.Distinct());
        Assert.Contains("AccentCyanBrush", keys);
    }

    private static string RepoRoot([CallerFilePath] string here = "") =>
        Path.GetDirectoryName(Path.GetDirectoryName(here)!)!;
}
