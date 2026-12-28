using System;
using System.Collections.Generic;
using System.Linq;
using MudPlay.Game.Combat;
using MudPlay.Game.Inventory;
using MudPlay.Models.Profile;
using MudPlay.Services;

namespace MudPlay.ViewModels.Settings;

// The Settings window's shared staging buffer for the combat-profile list. A combat
// profile spans several Settings tabs — Combat, Health and Spells edit ONE staged
// working list through this session instead of each keeping its own. The Healing tab
// edits it too, through IHealingEditor, the way the Party & Healing window edits the
// live copy. Until the Healing tab changes something, an edit made in the Party &
// Healing window shows here at once, and the commit carries every profile's stored
// healing (and whether each healing group is shared) through as it is then, so
// Settings never writes an older copy over it. Once the Healing tab has changed
// something, what it shows is what the commit saves. Nothing here touches
// the character profile until Commit; the window's Cancel path drops the edits
// (DiscardAndReset re-clones the persisted state).
//
// Each participating tab wires a Capture handler (fold its own boxes into the active
// working profile) and Load handlers (load the active working profile into its
// boxes). A chip switch / add / remove folds every tab's boxes into the outgoing
// profile, moves the active pointer, then reloads every tab from the incoming one.
// Commit folds once and persists all of it — Settings["Combat"], ["Health"] and
// ["Spells"], the CombatProfiles blob, the Default-set weapons and the active
// profile's healing — in a single Save, guarded so calling it from each
// dirty tab's Apply commits only once.
//
// Lives for one Settings-window lifetime: created + owned by SettingsWindowViewModel
// and passed to the Combat, Health and Spells section VMs. It subscribes to
// ProfileLoaded so a mid-window character swap re-seeds and reloads every tab (its
// handler runs before the section VMs' because it is constructed first).
public sealed class CombatProfileStagingSession : IHealingEditor, IDisposable
{
    private readonly CombatProfileManager _mgr;
    private readonly ProfileService _profile;
    private readonly Func<EquipmentSettings?> _equipment;

    private List<CombatSpellProfile> _profiles = new();
    private int _active;
    private bool _dirty;
    // Staged "Include in combat profile" state: the groups taken out of profiles.
    private HashSet<CombatProfileGroup> _shared = new();
    // The staged cures and @heal fields, which aren't per profile; the rest of the
    // healing is each working profile's own. _healingEdited: the Healing tab changed it.
    private HealingSettings _healing = new();
    private bool _healingEdited;

    // Set by the Combat tab: builds the FULL Settings["Combat"] DTO — the shared
    // fields (targeting / backstab / action-order / display) plus the active
    // profile's per-profile fields — from its live boxes. Required before the first
    // Commit; both tabs are constructed before any commit can run.
    public Func<CombatSettings>? BuildFullCombat { get; set; }

    // Set by the Spells tab: builds the FULL Settings["Spells"] DTO — the
    // per-character fields (cast when full / ailment gates) plus the active
    // profile's priority order — from its live boxes. Null when the Spells
    // tab isn't wired (standalone session); the commit then leaves Settings["Spells"].
    public Func<SpellsSettings>? BuildFullSpells { get; set; }

    // Fold a participating tab's boxes into the active working profile (mutate in
    // place — never replace the object, or one tab clobbers the other's fold).
    public event Action? CaptureRequested;
    // Chip switch / add / remove: load the active working profile's PER-PROFILE
    // fields into a tab's boxes, leaving that tab's shared fields untouched.
    public event Action? LoadRequested;
    // Profile swap / discard: reload EVERYTHING (shared + per-profile) from the
    // freshly (re)seeded working list.
    public event Action? ReloadAllRequested;
    // The list / active pointer / a name changed — rebuild the chip bar.
    public event Action? ChipsChanged;
    // A group's "Include in combat profile" state changed (or was reseeded).
    public event Action? SharedGroupsChanged;
    // Committed — tabs clear their own dirty flags.
    public event Action? Committed;
    // The healing shown changed under the Healing tab: it reloads.
    private event Action? HealingChanged;
    event Action? IHealingEditor.Changed { add => HealingChanged += value; remove => HealingChanged -= value; }

    public CombatProfileStagingSession(
        CombatProfileManager mgr, ProfileService profile, Func<EquipmentSettings?> equipment)
    {
        _mgr = mgr ?? throw new ArgumentNullException(nameof(mgr));
        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        _equipment = equipment ?? throw new ArgumentNullException(nameof(equipment));
        Reseed();
        _profile.ProfileLoaded += OnProfileReloaded;
        _profile.ProfileClosed += OnProfileClosed;
        _mgr.HealingEdited += OnLiveHealingChanged;
        _mgr.Changed += OnLiveHealingChanged;
    }

    public void Dispose()
    {
        _profile.ProfileLoaded -= OnProfileReloaded;
        _profile.ProfileClosed -= OnProfileClosed;
        _mgr.HealingEdited -= OnLiveHealingChanged;
        _mgr.Changed -= OnLiveHealingChanged;
    }

    public IReadOnlyList<CombatSpellProfile> Profiles => _profiles;
    public int ActiveIndex => _active;

    // Always ≥1 profile (the manager guarantees it; Reseed adds a blank fallback).
    public CombatSpellProfile Active => _profiles[_active];
    public bool IsDirty => _dirty;

    // (Re)clone the working list from the persisted manager state, resetting the
    // active pointer + dirty flag. Callers fire ReloadAllRequested afterward.
    private void Reseed()
    {
        _profiles = _mgr.Profiles.Select(p => p.Clone(newIdentity: false)).ToList();
        if (_profiles.Count == 0) _profiles.Add(new CombatSpellProfile());
        int active = _mgr.ActiveIndex;
        _active = Math.Clamp(active < 0 ? 0 : active, 0, _profiles.Count - 1);
        // The active profile's healing is the live section's.
        _mgr.CaptureHealingInto(_profiles[_active]);
        _healing = _mgr.ReadHealing().Clone();
        _healingEdited = false;
        _shared = new HashSet<CombatProfileGroup>(_profile.Current?.CombatProfiles?.SharedGroups ?? new());
        _dirty = false;
    }

    // Whether a group is shared by every profile ("Include in combat profile" off).
    public bool IsShared(CombatProfileGroup group) => _shared.Contains(group);

    // Stage a group in or out of combat profiles. Taking it out makes the active
    // profile's values the one shared value: fold the tabs first so those are the
    // values on screen, then copy them into every working profile. Putting it back
    // changes nothing — every profile starts from the shared value.
    public void SetShared(CombatProfileGroup group, bool shared)
    {
        if (IsShared(group) == shared) return;
        if (shared)
        {
            CaptureRequested?.Invoke();
            _shared.Add(group);
            CombatProfileGroupCopy.SyncShared(new[] { group }, Active, _profiles);
        }
        else
        {
            _shared.Remove(group);
        }
        if (HealingGroups.Contains(group)) _healingEdited = true;
        _dirty = true;
        SharedGroupsChanged?.Invoke();
        HealingChanged?.Invoke();
    }

    private void OnProfileReloaded(CharacterProfile _) => ReseedAndReloadTabs();
    private void OnProfileClosed() => ReseedAndReloadTabs();

    private void ReseedAndReloadTabs()
    {
        Reseed();
        ChipsChanged?.Invoke();
        SharedGroupsChanged?.Invoke();
        ReloadAllRequested?.Invoke();
        HealingChanged?.Invoke();
    }

    // Any per-profile OR shared-field edit on either tab marks the whole staged
    // surface dirty — the Commit writes both Settings sections + the blob + weapons
    // as one unit, so it re-fires for any of them.
    public void MarkDirty() => _dirty = true;

    public void SwitchTo(int index)
    {
        if (index < 0 || index >= _profiles.Count || index == _active) return;
        CaptureRequested?.Invoke();
        CombatProfileGroupCopy.SyncShared(_shared, Active, new[] { _profiles[index] });
        _active = index;
        LoadRequested?.Invoke();
        _dirty = true;
        ChipsChanged?.Invoke();
        HealingChanged?.Invoke();
    }

    // Stage a new EMPTY profile and switch to it (blank fields clear the boxes).
    public void AddNew()
    {
        CaptureRequested?.Invoke();
        CombatSpellProfile added = new();
        CombatProfileGroupCopy.SyncShared(_shared, Active, new[] { added });
        _profiles.Add(added);
        _active = _profiles.Count - 1;
        LoadRequested?.Invoke();
        _dirty = true;
        ChipsChanged?.Invoke();
        HealingChanged?.Invoke();
    }

    // Remove the active profile (kept ≥1) and switch to a neighbour.
    public void RemoveActive()
    {
        if (_profiles.Count <= 1) return;
        _profiles.RemoveAt(_active);
        if (_active >= _profiles.Count) _active = _profiles.Count - 1;
        LoadRequested?.Invoke();
        _dirty = true;
        ChipsChanged?.Invoke();
        HealingChanged?.Invoke();
    }

    // Rename the active profile (the name box below the chips). Refreshes the chip
    // labels on structural events; live keystrokes just mark dirty.
    public void SetActiveName(string? name)
    {
        string n = name ?? string.Empty;
        if (Active.Name == n) return;
        Active.Name = n;
        _dirty = true;
    }

    // Persist everything as one unit — fold every tab once, then write Settings
    // ["Combat"] + ["Spells"] + ["Health"] + the CombatProfiles blob + the
    // Default-set weapons in a single Save. Guarded on _dirty so calling it from each dirty
    // section's Apply commits only once per ApplyAll cycle.
    public void CommitIfDirty()
    {
        if (!_dirty) return;
        if (_profile.Current is not { } profile) { _dirty = false; return; }

        CaptureRequested?.Invoke();   // fold every tab into the working profiles
        if (!_healingEdited) CarryHealingThrough();

        // Keep every shared group identical across profiles, from the active one.
        CombatProfileGroupCopy.SyncShared(_shared, Active, _profiles);

        bool sharedChanged = !_shared.SetEquals(_mgr.SharedGroups);

        profile.Settings ??= new();
        if (BuildFullCombat is { } build)
            profile.Settings["Combat"] = SettingsSection.ToElement(build());
        if (BuildFullSpells is { } buildSpells)
            profile.Settings["Spells"] = SettingsSection.ToElement(buildSpells());
        profile.Settings["Health"] = SettingsSection.ToElement(Active.Health.Clone());
        // Carry the stored schema version: a blob written back at version 0 re-runs the
        // one-time back-fills on the next load, overwriting every profile's own values
        // with the active one's.
        profile.CombatProfiles = new CombatProfileSettings
        {
            Profiles = _profiles.Select(p => p.Clone(newIdentity: false)).ToList(),
            ActiveId = Active.Id,
            SchemaVersion = profile.CombatProfiles?.SchemaVersion ?? 0,
            SharedGroups = _shared.Count > 0 ? _shared.OrderBy(g => g).ToList() : null,
        };
        if (_equipment() is { } eq) EquipmentWeaponSync.WriteProfileWeapons(eq, Active);
        // The active profile's healing goes live, the way a switch from the toolbar
        // does it (a no-op unless the active profile changed here or the Healing tab
        // edited it).
        _mgr.WriteHealingFrom(Active, _healingEdited ? _healing : null);
        _healingEdited = false;
        _profile.Save();
        if (sharedChanged) _mgr.LogSharedGroups();

        _dirty = false;
        _mgr.RaiseChanged();      // refresh Action-menu / toolbar / Workshop marking from the committed state
        Committed?.Invoke();
    }

    // Healing groups and their values as stored now: the Party & Healing window may
    // have changed them since this session cloned the list.
    private static readonly CombatProfileGroup[] HealingGroups =
        { CombatProfileGroup.SelfHealing, CombatProfileGroup.PartyHealing, CombatProfileGroup.FrameClickHealing };

    private void CarryHealingThrough()
    {
        Dictionary<string, CombatSpellProfile> stored = _mgr.Profiles.ToDictionary(p => p.Id);
        foreach (CombatSpellProfile p in _profiles)
            if (stored.TryGetValue(p.Id, out CombatSpellProfile? s)) p.Healing = s.Healing.Clone();
        foreach (CombatProfileGroup g in HealingGroups)
        {
            if (_mgr.IsShared(g)) _shared.Add(g);
            else _shared.Remove(g);
        }
    }

    // ----- Healing (Settings → Healing, through IHealingEditor) --------------

    // The active working profile's healing over the staged cures and @heal fields.
    public HealingSettings ReadHealing()
    {
        HealingSettings h = _healing.Clone();
        Active.Healing.WriteInto(h);
        return h;
    }

    // A Healing tab edit, staged: into the active working profile, and into every
    // one when its group is shared. Saved with the window.
    public void EditHealing(CombatProfileGroup? group, Action<HealingSettings> edit, string what)
    {
        ArgumentNullException.ThrowIfNull(edit);
        HealingSettings h = ReadHealing();
        edit(h);
        _healing = h;
        Active.Healing.CaptureFrom(h);
        if (group is { } g && _shared.Contains(g))
            CombatProfileGroupCopy.SyncShared(new[] { g }, Active, _profiles);
        _healingEdited = true;
        _dirty = true;
    }

    // The Party & Healing window changed the healing, or the live profiles changed
    // (a toolbar switch, this window's own commit): show it, unless the Healing tab
    // has edits of its own waiting, which are kept and saved as they are.
    private void OnLiveHealingChanged()
    {
        if (_healingEdited || _profile.Current is null) return;
        CarryHealingThrough();
        if (_mgr.Active is { } live && live.Id == Active.Id) _mgr.CaptureHealingInto(Active);
        _healing = _mgr.ReadHealing().Clone();
        HealingChanged?.Invoke();
    }

    // Drop staged edits — re-clone from persisted and reload every tab.
    public void DiscardAndReset() => ReseedAndReloadTabs();
}
