using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using MudPlay.Models.Settings;
using MudPlay.Services;
using MudPlay.ViewModels;
using MudPlay.ViewModels.Settings;
using Xunit;

namespace MudPlay.Tests;

// Settings opened on the {default} profile, which no BBS is saved into yet: the
// BBS tab readies the board it opened on for OK to save, but the user changed
// nothing, so Esc must close without asking. A real edit is asked about.
//
// The board is saved under the scratch data root and deleted in Dispose.
[Collection(BbsSectionCollection.Name)]
public sealed class BbsSectionPinIsNoEditTests : IDisposable
{
    private readonly string _board = "!mudplay-test-pin-" + Path.GetRandomFileName();
    private readonly BbsSectionViewModel _bbs;
    private readonly SettingsWindowViewModel _window;
    private int _asked;
    private bool _closed;

    public BbsSectionPinIsNoEditTests()
    {
        ScratchRoot.Require();
        BbsProfileStore store = new();
        store.Save(new BbsProfile
        {
            Name = _board,
            Host = "a.example",
            Port = 23,
            Realms = { new RealmProfile { Name = "Main" } },
        });
        ProfileService profile = TestProfiles.Service();
        profile.LoadDefaultProfile();
        _bbs = new BbsSectionViewModel(store, profile, new PasswordProtector(), new DisplayConfig(),
            new SettingsService(), new GameDataCache(Path.Combine(Path.GetTempPath(), "mudplay-pin-none")));
        _window = new SettingsWindowViewModel(profile, new LogService(), new SettingsSectionViewModel[] { _bbs },
            (IReadOnlyList<string> _) =>
            {
                _asked++;
                return Task.FromResult(UnsavedChangesChoice.KeepEditing);
            });
        _window.CloseRequested += () => _closed = true;
    }

    public void Dispose()
    {
        _window.Dispose();
        new BbsProfileStore().Delete(_board);
    }

    [Fact]
    public async Task OnAProfileWithNoBbsSaved_TheBoardIsReadiedForOk_ButEscClosesWithoutAsking()
    {
        Assert.True(_bbs.IsDirty);
        Assert.False(_bbs.HasEdits);

        await _window.CloseOnEscapeAsync();

        Assert.Equal(0, _asked);
        Assert.True(_closed);
    }

    [Fact]
    public async Task AFieldTheUserEdits_IsAskedAbout()
    {
        _bbs.Host = "b.example";

        await _window.CloseOnEscapeAsync();

        Assert.True(_bbs.HasEdits);
        Assert.Equal(1, _asked);
        Assert.False(_closed);
    }
}
