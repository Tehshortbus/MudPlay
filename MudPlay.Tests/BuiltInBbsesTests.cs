using System.IO;
using MudPlay.Models.Profile;
using MudPlay.Models.Settings;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// The boards MudPlay comes with: added to the BBS list once per install, never on
// top of the same board under another name. A board at a built-in board's host and
// port gets that board's logon setup; any other goes by the realm's game data. No
// setup carries anyone's account or password.
public sealed class BuiltInBbsesTests : IDisposable
{
    private readonly string _tag = Path.GetRandomFileName().Replace(".", "");
    private readonly BbsProfileStore _store = new();
    private readonly List<string> _made = [];

    public BuiltInBbsesTests() => ScratchRoot.Require();

    public void Dispose()
    {
        foreach (string name in _made) _store.Delete(name);
        foreach (string set in _sets)
        {
            try { Directory.Delete(AppPaths.GameDataSetDir(set), recursive: true); }
            catch (IOException) { /* best-effort cleanup of a scratch folder */ }
        }
    }

    private readonly List<string> _sets = [];

    private string WriteSet(string kind, string custom)
    {
        string set = $"!mudplay-test-{kind}-{_tag}";
        _sets.Add(set);
        string dir = AppPaths.GameDataSetDir(set);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "Info.json"), $$"""[ { "Custom": "{{custom}}", "Legit": 2 } ]""");
        return set;
    }

    private BuiltInBbses.Preset Preset(string name)
    {
        _made.Add(name);
        return new BuiltInBbses.Preset(name, $"{name}.example.org", 2323, null,
            [new MenuStep { WaitForPattern = "login:", Send = "{username}" }]);
    }

    [Fact]
    public void APreset_IsAddedOnce_AndStaysRemovedOnceTheUserRemovesIt()
    {
        BuiltInBbses.Preset preset = Preset($"builtin-{_tag}");
        List<string> added = [];

        Assert.Equal([preset.Name], BuiltInBbses.AddMissing(_store, added, [preset]));

        BbsProfile bbs = _store.Get(preset.Name)!;
        Assert.Equal(preset.Host, bbs.Host);
        Assert.Equal(2323, bbs.Port);
        Assert.Equal(preset.Name, Assert.Single(bbs.Realms).Name);
        Assert.Contains(preset.Name, added);

        _store.Delete(preset.Name);
        Assert.Empty(BuiltInBbses.AddMissing(_store, added, [preset]));
        Assert.False(_store.Exists(preset.Name));
    }

    [Fact]
    public void ABoardAlreadyListedUnderAnotherName_IsNotAddedTwice()
    {
        BuiltInBbses.Preset preset = Preset($"builtin-{_tag}");
        string mine = $"mine-{_tag}";
        _made.Add(mine);
        _store.Save(new BbsProfile { Name = mine, Host = preset.Host!.ToUpperInvariant() + " ", Port = preset.Port });
        List<string> added = [];

        Assert.Empty(BuiltInBbses.AddMissing(_store, added, [preset]));
        Assert.False(_store.Exists(preset.Name));
        Assert.Contains(preset.Name, added);
    }

    // The launch-time check reads every board; one whose bbs.json doesn't parse is
    // left out instead of throwing out of the client's start.
    [Fact]
    public void ABoardThatCantBeRead_DoesNotStopThePresetsBeingAdded()
    {
        BuiltInBbses.Preset preset = Preset($"builtin-{_tag}");
        string damaged = $"damaged-{_tag}";
        _made.Add(damaged);
        _store.Save(new BbsProfile { Name = damaged });
        File.WriteAllText(AppPaths.BbsProfileFile(damaged), "{ not json");

        Assert.Equal([preset.Name], BuiltInBbses.AddMissing(_store, [], [preset]));
    }

    // For a board that isn't a built-in one, the setup goes by the realm's game data,
    // the board its Info names. Anything else is Stock.
    [Fact]
    public void ASetsBoardName_PicksTheSetup_AndAnythingElseIsStock()
    {
        string anomaly = WriteSet("anomaly", "Anomaly");
        string paradigm = WriteSet("paradigm", "Paradigm");
        string stock = WriteSet("stock", "Default");

        Assert.Equal("Anomaly", BuiltInBbses.ForGameDataSet(anomaly).Name);
        Assert.Equal("Paradigm", BuiltInBbses.ForGameDataSet(paradigm).Name);
        Assert.Same(BuiltInBbses.Stock, BuiltInBbses.ForGameDataSet(stock));
        Assert.Same(BuiltInBbses.Stock, BuiltInBbses.ForGameDataSet($"not-installed-{_tag}"));
        Assert.Same(BuiltInBbses.Stock, BuiltInBbses.ForGameDataSet(null));
        // A board at another host goes by its data.
        Assert.Equal("Paradigm", BuiltInBbses.ForBoard("my.board.example", 23, paradigm).Name);
        Assert.Equal("Anomaly", BuiltInBbses.ForBoard("my.board.example", 23, anomaly).Name);

        List<MenuStep> steps = BuiltInBbses.Stock.CopyLogonSteps();
        Assert.Equal(["Otherwise type \"new\":", "Enter your password:", "Main System Menu (TOP)"],
            steps.Select(s => s.WaitForPattern));
        Assert.Equal(["{username}", "{password}", "m"], steps.Select(s => s.Send));
        steps[0].Send = "changed";
        Assert.Equal("{username}", BuiltInBbses.Stock.LogonSteps[0].Send);
    }

    // What connect walks. With no steps saved for the board, the setup the realm's
    // data calls for. Saved steps the client filled in, still unedited, give way to
    // the setup installed data calls for the connecting character's realm, and the
    // board keeps its own; with no data to go by they stay, and steps the player
    // applied or edited are never replaced.
    [Fact]
    public void ConnectReplacesOnlyStepsTheClientFilledIn_WhenInstalledDataCallsForAnother()
    {
        string anomaly = WriteSet("anomaly", "Anomaly");
        RealmProfile onAnomaly = new() { ActiveGameDataSet = anomaly };

        (IReadOnlyList<MenuStep> none, string? noneNote) = BuiltInBbses.LogonFor(new BbsProfile(), null, new RealmProfile(), null);
        Assert.True(BuiltInBbses.Stock.HasSteps(none));
        Assert.NotNull(noneNote);

        BbsProfile filled = new() { LogonSteps = BuiltInBbses.Stock.CopyLogonSteps(), AutoLogonSetup = "Stock" };
        Assert.Null(BuiltInBbses.LogonFor(filled, null, new RealmProfile(), null).Note);

        (IReadOnlyList<MenuStep> swapped, string? swapNote) = BuiltInBbses.LogonFor(filled, null, onAnomaly, null);
        Assert.NotNull(swapNote);
        Assert.True(BuiltInBbses.All[0].HasSteps(swapped));
        Assert.True(BuiltInBbses.Stock.HasSteps(filled.LogonSteps!));
        Assert.Equal("Stock", filled.AutoLogonSetup);

        BbsProfile noData = new() { LogonSteps = BuiltInBbses.All[0].CopyLogonSteps(), AutoLogonSetup = "Anomaly" };
        Assert.Null(BuiltInBbses.LogonFor(noData, null, new RealmProfile { ActiveGameDataSet = $"not-installed-{_tag}" }, null).Note);

        BbsProfile applied = new() { LogonSteps = BuiltInBbses.Stock.CopyLogonSteps() };
        Assert.True(BuiltInBbses.Stock.HasSteps(BuiltInBbses.LogonFor(applied, null, onAnomaly, null).Steps));

        BbsProfile edited = new() { LogonSteps = BuiltInBbses.Stock.CopyLogonSteps(), AutoLogonSetup = "Stock" };
        edited.LogonSteps[2].Send = "g";
        Assert.Equal("g", BuiltInBbses.LogonFor(edited, null, onAnomaly, null).Steps[2].Send);
    }

    // The login screens are the board's: Anomaly's board with its realm on Paradigm's
    // data still walks Anomaly's steps, saved or not (report paradigm-20261203-085942:
    // it waited for Paradigm's username prompt and never sent the username). A board
    // that moved off the built-in host goes by its data, as before.
    [Fact]
    public void ABuiltInBoard_KeepsItsOwnSetup_WhateverDataItsRealmUses()
    {
        string paradigm = WriteSet("paradigm-on-anomaly", "Paradigm");
        RealmProfile onParadigmData = new() { ActiveGameDataSet = paradigm };
        BuiltInBbses.Preset anomaly = BuiltInBbses.All[0];

        BbsProfile filled = new() { Host = "playanomalymud.com", Port = 2324,
            LogonSteps = anomaly.CopyLogonSteps(), AutoLogonSetup = "Anomaly" };
        Assert.True(anomaly.HasSteps(BuiltInBbses.LogonFor(filled, null, onParadigmData, null).Steps));

        BbsProfile none = new() { Host = "PlayAnomalyMud.com ", Port = 2324 };
        Assert.True(anomaly.HasSteps(BuiltInBbses.LogonFor(none, null, onParadigmData, null).Steps));

        BbsProfile moved = new() { Host = "anomaly.example.org", Port = 4000,
            LogonSteps = anomaly.CopyLogonSteps(), AutoLogonSetup = "Anomaly" };
        Assert.True(BuiltInBbses.All[1].HasSteps(BuiltInBbses.LogonFor(moved, null, onParadigmData, null).Steps));
    }

    // A character with its own steps on the board logs on with them, over the
    // board's and over the setup its realm's data calls for; one without, the board's.
    [Fact]
    public void ACharactersOwnSteps_AreWalkedInsteadOfTheBoards()
    {
        string anomaly = WriteSet("anomaly-own", "Anomaly");
        BbsProfile board = new() { LogonSteps = BuiltInBbses.Stock.CopyLogonSteps(), AutoLogonSetup = "Stock" };
        BbsCredentials slotTwo = new() { LogonSteps = [new() { WaitForPattern = "Character Selection", Send = "2" }] };

        (IReadOnlyList<MenuStep> steps, string? note) = BuiltInBbses.LogonFor(
            board, slotTwo, new RealmProfile { ActiveGameDataSet = anomaly }, null);
        Assert.Equal("2", Assert.Single(steps).Send);
        Assert.NotNull(note);

        Assert.True(BuiltInBbses.Stock.HasSteps(BuiltInBbses.LogonFor(board, new BbsCredentials(), new RealmProfile(), null).Steps));
    }

    [Fact]
    public void TheShippedLogonSteps_SendOnlyCredentialTokensAndMenuKeys()
    {
        Assert.Equal(["Anomaly", "Paradigm", "Stock"], BuiltInBbses.Setups.Select(p => p.Name));
        Assert.Null(BuiltInBbses.Stock.Host);
        foreach (MenuStep step in BuiltInBbses.Setups.SelectMany(p => p.LogonSteps))
            Assert.True(step.Send is "{username}" or "{password}" || step.Send.Length == 1,
                $"'{step.Send}' is neither a credential token nor a menu key");
    }
}
