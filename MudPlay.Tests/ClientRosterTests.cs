using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MudPlay.Services.Update;
using Xunit;

namespace MudPlay.Tests;

// An update closes every client running from its folder and the new build reopens
// them (user, 2026-12-23). The other clients are real processes here, each on the
// roster through its own ClientRoster as a client registers itself, and each answers
// the close request as a client does (AnswerClose, then exiting), so the request, the
// wait for the processes to end and the reopen list all run as they do between clients.
public sealed class ClientRosterTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mudplay-roster-" + Path.GetRandomFileName());
    private readonly List<Process> _processes = [];

    public ClientRosterTests() => Directory.CreateDirectory(_root);

    private string Roster => Path.Combine(_root, "Clients");
    private string Install => Directory.CreateDirectory(Path.Combine(_root, "MudPlay")).FullName;

    public void Dispose()
    {
        foreach (Process p in _processes)
        {
            try { if (!p.HasExited) p.Kill(); }
            catch (InvalidOperationException) { /* already gone */ }
            p.Dispose();
        }
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { /* best-effort cleanup of a temp folder */ }
    }

    // The clients an update closes are the others up and running from its own folder:
    // not itself, not a copy of MudPlay in another folder, and not a client that ended
    // without taking itself off, whose entry is cleared.
    [Fact]
    public void TheOthers_AreTheLiveClientsInThisFolder()
    {
        Process self = Client(Install);
        Process peer = Client(Install);
        Client(Path.Combine(_root, "Other copy"));
        Process gone = Client(Install);
        gone.Kill();
        gone.WaitForExit();

        IReadOnlyList<ClientRoster.Peer> others = new ClientRoster(Roster).Others(self.Id, Install);

        Assert.Equal(new[] { peer.Id }, others.Select(o => o.Pid));
        Assert.False(File.Exists(Path.Combine(Roster, $"{gone.Id}.client")));
    }

    // Each other client is asked to close, answers with its session, and exits; the
    // update waits for them, and the next build takes their sessions once.
    [Fact]
    public async Task TheOthers_CloseForTheUpdate_AndTheNextBuildTakesTheirSessionsOnce()
    {
        Process self = Client(Install);
        Process connected = Client(Install);
        Process idle = Client(Install);
        Process noProfile = Client(Install);
        Task answers = Task.WhenAll(
            Answer(connected, new UpdateRelaunch("Some BBS/Bob the Bard", Reconnect: true)),
            Answer(idle, new UpdateRelaunch("Board/Char", Reconnect: false)),
            Answer(noProfile, new UpdateRelaunch(null, Reconnect: false)));

        int closed = await new ClientRoster(Roster).CloseOthersAsync(self.Id, Install, TimeSpan.FromSeconds(20), default);
        await answers;

        Assert.Equal(3, closed);
        IReadOnlyList<UpdateRelaunch> reopen = new ClientRoster(Roster).TakeReopenList(Environment.ProcessId, DateTime.UtcNow);
        Assert.Equal(
            new[] { new UpdateRelaunch(null, false), new UpdateRelaunch("Board/Char", false), new UpdateRelaunch("Some BBS/Bob the Bard", true) },
            reopen.OrderBy(r => r.ProfileToken, StringComparer.Ordinal));
        Assert.Empty(new ClientRoster(Roster).TakeReopenList(Environment.ProcessId, DateTime.UtcNow));
        Assert.Empty(Directory.GetFiles(Roster, "*.close").Concat(Directory.GetFiles(Roster, "*.reopen")));
    }

    // A client that doesn't close in time is left running and isn't reopened, and its
    // request is taken back so it doesn't close later on its own.
    [Fact]
    public async Task AClientThatDoesntClose_IsLeftRunning_AndNotReopened()
    {
        Process self = Client(Install);
        Process stuck = Client(Install);

        int closed = await new ClientRoster(Roster).CloseOthersAsync(self.Id, Install, TimeSpan.FromSeconds(1), default);

        Assert.Equal(0, closed);
        Assert.False(stuck.HasExited);
        Assert.False(new ClientRoster(Roster).CloseRequested(stuck.Id));
        Assert.Empty(new ClientRoster(Roster).TakeReopenList(Environment.ProcessId, DateTime.UtcNow));
    }

    // A list left by an update whose new build never started is dropped by a client
    // started much later, rather than opening sessions nobody expects.
    [Fact]
    public async Task AReopenListFromLongAgo_IsDropped()
    {
        Process self = Client(Install);
        Process peer = Client(Install);
        Task answer = Answer(peer, new UpdateRelaunch("Board/Char", Reconnect: true));
        await new ClientRoster(Roster).CloseOthersAsync(self.Id, Install, TimeSpan.FromSeconds(20), default);
        await answer;

        Assert.Empty(new ClientRoster(Roster).TakeReopenList(Environment.ProcessId, DateTime.UtcNow + ClientRoster.ReopenFreshness + TimeSpan.FromMinutes(1)));
        Assert.False(File.Exists(Path.Combine(Roster, "reopen.list")));
    }

    // ----- Helpers --------------------------------------------------------------------

    // A long-running process put on the roster as a client running from install.
    private Process Client(string install)
    {
        ProcessStartInfo psi = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("ping", "-n 120 127.0.0.1")
            : new ProcessStartInfo("sleep", "120");
        psi.UseShellExecute = false;
        psi.RedirectStandardOutput = true;
        psi.CreateNoWindow = true;
        Process p = Process.Start(psi)!;
        _processes.Add(p);
        new ClientRoster(Roster).Register(p.Id, p.StartTime.ToUniversalTime(), install);
        return p;
    }

    // Plays the client's side: once asked to close, it leaves its session and exits.
    private Task Answer(Process client, UpdateRelaunch session) => Task.Run(async () =>
    {
        ClientRoster own = new(Roster);
        for (int i = 0; i < 400 && !own.CloseRequested(client.Id); i++) await Task.Delay(50);
        Assert.True(own.CloseRequested(client.Id), $"client {client.Id} was never asked to close");
        own.AnswerClose(client.Id, session);
        client.Kill();
        await client.WaitForExitAsync();
    });
}
