using System;
using MudPlay.Models.Profile;
using MudPlay.Models.Settings;
using MudPlay.Services;
using MudPlay.ViewModels.Settings;
using Xunit;

namespace MudPlay.Tests;

// Pins the multi-board commit contract on the Settings BBS tab: a credential edit
// made on one board has to survive clicking to another and still land on Apply.
// The tab used to commit only whichever board was selected when OK was pressed,
// so the first board's username / password / logon steps were dropped silently
// while its host and port — staged per board — were kept.
//
// The two BBS records are saved under the scratch data root and deleted again in a
// finally. The character is the unnamed default-profile draft, which keeps credentials in memory
// and makes Save a no-op, so no character profile is touched on disk.
[Collection(BbsSectionCollection.Name)]
public sealed class BbsSectionCredentialStagingTests
{
    [Fact]
    public void EditsOnTwoBoards_BothCommitOnApply()
    {
        Fixture f = Fixture.Create();
        try
        {
            f.Vm.SelectedBbsName = f.BbsA;
            f.Vm.Username = "alpha";
            f.Vm.SelectedBbsName = f.BbsB;   // the switch that used to discard "alpha"
            f.Vm.Username = "beta";

            f.Vm.Apply();

            Assert.Equal("alpha", f.CommittedUsername(f.BbsA));
            Assert.Equal("beta", f.CommittedUsername(f.BbsB));
        }
        finally { f.Dispose(); }
    }

    // Coming back to a board mid-edit has to show what's staged, not what's on the
    // profile. Reloading from the profile would blank the pending username AND
    // re-stage that blank over the good copy on the next switch — a second way to
    // lose the edit, reachable by nothing more than clicking A → B → A.
    [Fact]
    public void ReturningToAnEditedBoard_ShowsTheStagedValue()
    {
        Fixture f = Fixture.Create();
        try
        {
            f.Vm.SelectedBbsName = f.BbsA;
            f.Vm.Username = "alpha";
            f.Vm.SelectedBbsName = f.BbsB;
            f.Vm.Username = "beta";

            f.Vm.SelectedBbsName = f.BbsA;
            Assert.Equal("alpha", f.Vm.Username);

            f.Vm.Apply();
            Assert.Equal("alpha", f.CommittedUsername(f.BbsA));
            Assert.Equal("beta", f.CommittedUsername(f.BbsB));
        }
        finally { f.Dispose(); }
    }

    // Cancel covers every board touched during the visit, not just the visible one.
    [Fact]
    public void Discard_DropsEditsOnBoardsNoLongerSelected()
    {
        Fixture f = Fixture.Create();
        try
        {
            f.Vm.SelectedBbsName = f.BbsA;
            f.Vm.Username = "alpha";
            f.Vm.SelectedBbsName = f.BbsB;

            f.Vm.Discard();
            f.Vm.Apply();   // a later OK must not resurrect the discarded edit

            Assert.Null(f.CommittedUsername(f.BbsA));
        }
        finally { f.Dispose(); }
    }

    // The SSH login is staged per board as the BBS login is: edits on two boards both
    // land on Apply, the password encrypted and the key's path kept as typed.
    [Fact]
    public void SshLoginsOnTwoBoards_BothCommitOnApply()
    {
        Fixture f = Fixture.Create();
        try
        {
            f.Vm.SelectedBbsName = f.BbsA;
            f.Vm.UseSsh = true;
            f.Vm.SshUsername = "gate";
            f.Vm.SshPassword = "secret-a";
            f.Vm.SelectedBbsName = f.BbsB;
            f.Vm.UseSsh = true;
            f.Vm.SshUsername = "keyed";
            f.Vm.SshUsesKeyFile = true;
            f.Vm.SshKeyFile = "/home/someone/.ssh/id_ed25519";
            f.Vm.SshKeyPassphrase = "phrase-b";

            f.Vm.SelectedBbsName = f.BbsA;   // back to A shows what was staged, not blanks
            Assert.Equal("gate", f.Vm.SshUsername);
            Assert.True(f.Vm.SshUsesPassword);

            f.Vm.Apply();

            BbsCredentials a = f.Credential(f.BbsA)!;
            Assert.Equal("gate", f.Passwords.Unprotect(a.EncryptedSshUsername!));
            Assert.Equal(SshAuthMethod.Password, a.SshAuth);
            Assert.Equal("secret-a", f.Passwords.Unprotect(a.EncryptedSshPassword!));
            BbsCredentials b = f.Credential(f.BbsB)!;
            Assert.Equal(SshAuthMethod.KeyFile, b.SshAuth);
            Assert.Equal("/home/someone/.ssh/id_ed25519", b.SshKeyFile);
            Assert.Equal("phrase-b", f.Passwords.Unprotect(b.EncryptedSshKeyPassphrase!));
            Assert.Equal(BbsTransport.Ssh, f.Store.Get(f.BbsA)!.Transport);
        }
        finally { f.Dispose(); }
    }

    // A password box left empty keeps what's saved, as the BBS password's does: a
    // second visit that changes only the username mustn't wipe the SSH password.
    [Fact]
    public void SshPasswordLeftEmpty_KeepsTheSavedOne()
    {
        Fixture f = Fixture.Create();
        try
        {
            f.Vm.SelectedBbsName = f.BbsA;
            f.Vm.SshUsername = "gate";
            f.Vm.SshPassword = "secret-a";
            f.Vm.Apply();

            f.Vm.SelectedBbsName = f.BbsB;
            f.Vm.SelectedBbsName = f.BbsA;
            Assert.Equal(string.Empty, f.Vm.SshPassword);
            f.Vm.SshUsername = "gate2";
            f.Vm.Apply();

            BbsCredentials a = f.Credential(f.BbsA)!;
            Assert.Equal("gate2", f.Passwords.Unprotect(a.EncryptedSshUsername!));
            Assert.Equal("secret-a", f.Passwords.Unprotect(a.EncryptedSshPassword!));
        }
        finally { f.Dispose(); }
    }

    // Picking SSH moves a port still on Telnet's 23 to SSH's 22, and back; a port the
    // player set themselves stays.
    [Fact]
    public void PickingTheTransport_MovesOnlyTheWellKnownPort()
    {
        Fixture f = Fixture.Create();
        try
        {
            f.Vm.SelectedBbsName = f.BbsA;
            Assert.True(f.Vm.IsTelnet);
            f.Vm.UseSsh = true;
            Assert.Equal(22, f.Vm.Port);
            f.Vm.IsTelnet = true;
            Assert.Equal(23, f.Vm.Port);

            f.Vm.Port = 2222;
            f.Vm.UseSsh = true;
            Assert.Equal(2222, f.Vm.Port);
        }
        finally { f.Dispose(); }
    }

    private sealed class Fixture : IDisposable
    {
        public required string BbsA { get; init; }
        public required string BbsB { get; init; }
        public required BbsProfileStore Store { get; init; }
        public required ProfileService Profile { get; init; }
        public required PasswordProtector Passwords { get; init; }
        public required BbsSectionViewModel Vm { get; init; }

        public static Fixture Create()
        {
            ScratchRoot.Require();
            string a = $"mudplay-test-a-{Guid.NewGuid():N}";
            string b = $"mudplay-test-b-{Guid.NewGuid():N}";
            BbsProfileStore store = new();
            store.Save(new BbsProfile { Name = a, Host = "a.example", Port = 23 });
            store.Save(new BbsProfile { Name = b, Host = "b.example", Port = 23 });

            // Started on board A, so the view model opens on this test's board: one
            // it opened on would be written back on Apply, and another test's board,
            // deleted by its owner meanwhile, would be made again.
            ProfileService profile = TestProfiles.Service();
            profile.LoadDefaultProfile(onBbs: a);

            PasswordProtector passwords = new();
            return new Fixture
            {
                BbsA = a,
                BbsB = b,
                Store = store,
                Profile = profile,
                Passwords = passwords,
                Vm = new BbsSectionViewModel(store, profile, passwords, new DisplayConfig(), new SettingsService(),
                    new GameDataCache(AppPaths.GameDataRoot)),
            };
        }

        // The username as it now sits on the character profile, decrypted. Null
        // when no credential was written for that board at all.
        public string? CommittedUsername(string bbs)
        {
            if (Profile.Current?.BbsCredentials is not { } creds) return null;
            if (!creds.TryGetValue(bbs, out BbsCredentials? cred)) return null;
            return cred.EncryptedUsername is { } enc ? Passwords.Unprotect(enc) : null;
        }

        public BbsCredentials? Credential(string bbs) =>
            Profile.Current?.BbsCredentials?.GetValueOrDefault(bbs);

        public void Dispose()
        {
            Vm.Dispose();
            Store.Delete(BbsA);
            Store.Delete(BbsB);
        }
    }
}
