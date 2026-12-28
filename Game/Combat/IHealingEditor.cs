using MudPlay.Models.Profile;

namespace MudPlay.Game.Combat;

// Where the healing panel reads and edits the character's healing, so the Party &
// Healing window and Settings → Healing show the same panel. CombatProfileManager is
// the live copy, which saves each edit at once; the Settings window's staged copy
// (CombatProfileStagingSession) saves with the window's OK. Changed means what the
// panel shows changed under it (a profile switch, a group taken in or out of
// profiles, an edit made in the other place), so the panel reloads; the panel's own
// edits don't raise it.
public interface IHealingEditor
{
    event Action? Changed;
    IReadOnlyList<CombatSpellProfile> Profiles { get; }
    int ActiveIndex { get; }
    HealingSettings ReadHealing();
    void EditHealing(CombatProfileGroup? group, Action<HealingSettings> edit, string what);
    bool IsShared(CombatProfileGroup group);
    void SetShared(CombatProfileGroup group, bool shared);
    void SwitchTo(int index);
}
