using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using MudPlay.Services;
using MudPlay.ViewModels;
using MudPlay.ViewModels.Settings;
using Xunit;

namespace MudPlay.Tests;

// Which Settings sections are saved when the client closes with the window open:
// every one the user changed, except a changed one that would have asked "Save
// anyway?" — nobody is there to answer it on the way out. And what Esc does to
// pending edits: asks Save / Discard / Keep editing, and does what was answered.
public sealed class SettingsExitSaveTests
{
    private sealed class Section : SettingsSectionViewModel
    {
        private bool _dirty;
        private readonly string? _warning;

        public Section(string title, bool dirty, string? warning = null)
        {
            Title = title;
            _dirty = dirty;
            _warning = warning;
        }

        public int Applied { get; private set; }
        public int Discarded { get; private set; }
        public override string Id => Title;
        public override string Title { get; }
        public override bool IsDirty => _dirty;
        public override string? SaveWarning => _warning;
        protected override Control BuildView() => throw new NotSupportedException();

        public override void Apply()
        {
            Applied++;
            _dirty = false;
        }

        public override void Discard()
        {
            Discarded++;
            _dirty = false;
        }
    }

    private sealed class EscWindow
    {
        public readonly SettingsWindowViewModel Vm;
        public int Asked;
        public IReadOnlyList<string> NamedChanged = Array.Empty<string>();
        public bool Closed;

        public EscWindow(UnsavedChangesChoice answer, params SettingsSectionViewModel[] sections)
        {
            Vm = new SettingsWindowViewModel(TestProfiles.Service(), new LogService(), sections, changed =>
            {
                Asked++;
                NamedChanged = changed;
                return Task.FromResult(answer);
            });
            Vm.CloseRequested += () => Closed = true;
        }
    }

    [Fact]
    public async Task Esc_OnAWindowWithNothingChanged_ClosesWithoutAsking()
    {
        var health = new Section("Health", dirty: false);
        var w = new EscWindow(UnsavedChangesChoice.KeepEditing, health);

        await w.Vm.CloseOnEscapeAsync();

        Assert.True(w.Closed);
        Assert.Equal(0, w.Asked);
        Assert.Equal(0, health.Applied);
    }

    [Fact]
    public async Task Esc_WithChanges_AnsweredSave_SavesThemAndCloses()
    {
        var health = new Section("Health", dirty: true);
        var combat = new Section("Combat", dirty: false);
        var w = new EscWindow(UnsavedChangesChoice.Save, health, combat);

        await w.Vm.CloseOnEscapeAsync();

        Assert.Equal(1, w.Asked);
        Assert.Equal(new[] { "Health" }, w.NamedChanged);
        Assert.Equal(1, health.Applied);
        Assert.True(w.Closed);
        Assert.True(w.Vm.IsCommitted);
    }

    [Fact]
    public async Task Esc_WithChanges_AnsweredDiscard_DropsThemAndCloses()
    {
        var health = new Section("Health", dirty: true);
        var w = new EscWindow(UnsavedChangesChoice.Discard, health);

        await w.Vm.CloseOnEscapeAsync();

        Assert.Equal(0, health.Applied);
        Assert.Equal(1, health.Discarded);
        Assert.True(w.Closed);
    }

    [Fact]
    public async Task Esc_WithChanges_AnsweredKeepEditing_LeavesTheWindowOpenWithTheChanges()
    {
        var health = new Section("Health", dirty: true);
        var w = new EscWindow(UnsavedChangesChoice.KeepEditing, health);

        await w.Vm.CloseOnEscapeAsync();

        Assert.False(w.Closed);
        Assert.False(w.Vm.IsCommitted);
        Assert.True(health.IsDirty);
        Assert.Equal(0, health.Applied + health.Discarded);
    }

    [Fact]
    public void OnExit_ChangedSectionsAreSaved_AndUntouchedOnesAreLeftAlone()
    {
        var health = new Section("Health", dirty: true);
        var combat = new Section("Combat", dirty: false);
        var party = new Section("Party", dirty: true);

        (List<string> applied, List<string> held) =
            SettingsWindowViewModel.ApplyDirty(new[] { health, combat, party }, holdFlagged: true);

        Assert.Equal(new[] { "Health", "Party" }, applied);
        Assert.Empty(held);
        Assert.Equal(1, health.Applied);
        Assert.Equal(0, combat.Applied);
        Assert.Equal(1, party.Applied);
    }

    [Fact]
    public void OnExit_AChangedSectionWithAWarning_IsHeld_AndTheRestStillSave()
    {
        var statline = new Section("Statline", dirty: true, warning: "needs HP");
        var health = new Section("Health", dirty: true);

        (List<string> applied, List<string> held) =
            SettingsWindowViewModel.ApplyDirty(new[] { statline, health }, holdFlagged: true);

        Assert.Equal(new[] { "Health" }, applied);
        Assert.Equal(new[] { "Statline" }, held);
        Assert.Equal(0, statline.Applied);
        Assert.True(statline.IsDirty);
    }

    [Fact]
    public void AnAnsweredSave_AppliesAWarnedSectionToo()
    {
        // OK / Apply: the warning was asked about before this runs.
        var statline = new Section("Statline", dirty: true, warning: "needs HP");

        (List<string> applied, List<string> held) =
            SettingsWindowViewModel.ApplyDirty(new[] { statline }, holdFlagged: false);

        Assert.Equal(new[] { "Statline" }, applied);
        Assert.Empty(held);
    }

    [Fact]
    public void AnUnchangedSectionWithAWarning_IsNeitherSavedNorHeld()
    {
        var statline = new Section("Statline", dirty: false, warning: "needs HP");

        (List<string> applied, List<string> held) =
            SettingsWindowViewModel.ApplyDirty(new[] { statline }, holdFlagged: true);

        Assert.Empty(applied);
        Assert.Empty(held);
    }
}
