using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MudPlay.Services.Update;

// Runs a command-line tool (git, dotnet) to its end and keeps what it printed, for
// updating a source build. Null when the tool can't be started at all (not on PATH).
public static class ToolRun
{
    public readonly record struct Result(int ExitCode, string Output)
    {
        public bool Succeeded => ExitCode == 0;

        // The last lines printed, for a message or the log: a build's error is at its end.
        public string Tail(int lines = 12)
        {
            string[] all = Output.TrimEnd().Split('\n');
            return string.Join('\n', all[Math.Max(0, all.Length - lines)..]).Trim();
        }
    }

    public static async Task<Result?> RunAsync(string program, IEnumerable<string> args, string workingDirectory,
        TimeSpan timeout, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(program)
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string a in args) psi.ArgumentList.Add(a);
        // A tool must never stop to ask: git would wait on a password or an editor.
        psi.Environment["GIT_TERMINAL_PROMPT"] = "0";
        psi.Environment["GIT_EDITOR"] = "true";

        using var process = new Process { StartInfo = psi };
        var output = new StringBuilder();
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (output) output.AppendLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (output) output.AppendLine(e.Data); };
        try
        {
            if (!process.Start()) return null;
        }
        catch (Win32Exception)
        {
            return null;
        }
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(timeout);
        try
        {
            await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { /* it ended as it was stopped */ }
            ct.ThrowIfCancellationRequested();
            lock (output) return new Result(-1, output + $"\n(stopped after {timeout.TotalMinutes:0.#} minutes)");
        }
        lock (output) return new Result(process.ExitCode, output.ToString());
    }
}
