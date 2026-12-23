using System;
using System.IO;

namespace MudPlay.Services.Update;

// A MudPlay built from its source rather than a published release: the program runs
// from <checkout>/bin/<configuration>/<framework>[/<rid>]/, beside the checkout's
// MudPlay.csproj, as `dotnet run` and `dotnet build` leave it. A release can't be
// swapped in over that folder (the next build puts the source's own back), so the
// update window offers to bring the source forward and rebuild it, or to switch to the
// published build in a folder of its own.
public sealed record SourceCheckout(string Root, string Project, string Configuration, string OutputDirectory)
{
    public const string ProjectFile = "MudPlay.csproj";

    // A git clone; a source ZIP has no history to bring forward.
    public bool IsGitClone => Directory.Exists(Path.Combine(Root, ".git")) || File.Exists(Path.Combine(Root, ".git"));

    // The program the build leaves, started after the rebuild; the assembly when the
    // build makes no apphost.
    public string AppHost => Path.Combine(OutputDirectory, OperatingSystem.IsWindows() ? "MudPlay.exe" : "MudPlay");
    public string Assembly => Path.Combine(OutputDirectory, "MudPlay.dll");

    // The checkout the running build came from, or null when it isn't a build-output
    // folder of one (a published release, wherever it sits).
    public static SourceCheckout? Find(string? baseDirectory = null)
    {
        string dir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(baseDirectory ?? AppContext.BaseDirectory));
        DirectoryInfo? at = new(dir);
        // <configuration> is the folder right under bin/: up to the framework and RID
        // folders below it.
        for (int up = 0; at is not null && up < 3; up++, at = at.Parent)
        {
            if (at.Parent is not { } bin || !bin.Name.Equals("bin", StringComparison.OrdinalIgnoreCase)) continue;
            if (bin.Parent is not { } root || !File.Exists(Path.Combine(root.FullName, ProjectFile))) return null;
            return new SourceCheckout(root.FullName, Path.Combine(root.FullName, ProjectFile), at.Name, dir);
        }
        return null;
    }
}
