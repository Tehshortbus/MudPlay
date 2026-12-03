using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.ViewModels.Settings;
using Xunit;

namespace MudPlay.Tests;

// The Display tab gathers how things look (user, 2026-12-03), including the
// Conversation channel colours that live in the character's Talk settings. It saves
// them into that record without touching the Talk tab's own fields.
public sealed class DisplaySectionViewModelTests
{
    [Fact]
    public void ChannelColours_AreSavedIntoTheTalkRecord_LeavingItsOtherFieldsAlone()
    {
        ProfileService profile = TestProfiles.Loaded();
        TalkSettings talk = new()
        {
            LogMaxLines = 1234,
            RemoteCommandFailureMessage = "nope",
            ChannelColors = new Dictionary<string, ChannelColor> { ["Gossip"] = new() { Label = "#112233" } },
        };
        SettingsSection.Write(profile.Current!, TalkSectionViewModel.TabKey, talk, "the test");

        DisplaySectionViewModel vm = new(profile, new SettingsService());
        ChannelColorRowViewModel gossip = vm.ChannelColorRows.Single(r => r.Key == "Gossip");
        Assert.Equal(Color.Parse("#112233"), gossip.LabelColor);
        Assert.False(vm.IsDirty);

        vm.ChannelColorRows.Single(r => r.Key == "Local").TextColor = Color.Parse("#445566");
        Assert.True(vm.IsDirty);
        vm.Apply();

        TalkSettings saved = SettingsSection.Read<TalkSettings>(profile.Current, TalkSectionViewModel.TabKey);
        Assert.Equal(1234, saved.LogMaxLines);
        Assert.Equal("nope", saved.RemoteCommandFailureMessage);
        Assert.Equal("#112233", saved.ChannelColors!["Gossip"].Label);
        Assert.Equal("#445566", saved.ChannelColors["Local"].Text);
        Assert.False(vm.IsDirty);
    }
}
