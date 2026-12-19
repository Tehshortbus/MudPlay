using MudPlay.Models.GameData;

namespace MudPlay.Services;

// A monster's options as MegaMUD's Monster/NPC Details dialog shows them, the ones
// MudPlay has a home for.
public sealed record MegaMudMonsterOptions(
    int Number, string Name, MegaMudRelationship Relationship, MonsterAttackPriority Priority, bool DontBackstab);
