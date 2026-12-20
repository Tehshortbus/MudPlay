using System.IO;

namespace MudPlay.Tests;

// Reads a log file the client still holds open for writing. The log writers let
// others read but keep write access, and File.ReadAllText asks that nobody write
// meanwhile, which Windows enforces and Linux doesn't, so a plain read fails there.
internal static class SharedRead
{
    public static string Text(string path)
    {
        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using StreamReader reader = new(stream);
        return reader.ReadToEnd();
    }

    public static string[] Lines(string path)
    {
        List<string> lines = [];
        using StringReader reader = new(Text(path));
        while (reader.ReadLine() is { } line) lines.Add(line);
        return [.. lines];
    }
}
