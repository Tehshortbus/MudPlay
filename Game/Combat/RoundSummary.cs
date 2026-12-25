namespace MudPlay.Game.Combat;

// One closed combat round emitted by RoundDamageTracker: who dealt and took how
// much damage in it, as far as the lines name them.
//
// RoundNumber counts every round since the last RoundDamageTracker.Reset (new BBS
// connection / character switch); FightRound counts rounds within the current fight,
// from 1, restarting once the room is clear of hostiles. StartedAt is the first
// damage line of the round, EndedAt when it closed.
// Combatants holds one row per named combatant, the local player as
// DamageLineAttributor.Self. UnknownDealt is damage whose dealer no line named;
// UnknownTaken is damage whose victim none named (an area effect). HpBefore/HpAfter
// and MaBefore/MaAfter snapshot PlayerState at StartedAt and EndedAt. EachMonster
// splits the monsters' rows per monster (those with HP data), numbered by name.
// Engaged is whether we were in combat ourselves at any line of the round — a round
// also covers a fight in the room we only stood by for.
public readonly record struct RoundSummary(
    int RoundNumber,
    int FightRound,
    DateTimeOffset StartedAt,
    DateTimeOffset EndedAt,
    IReadOnlyList<CombatantDamage> Combatants,
    int UnknownDealt,
    int UnknownTaken,
    int HpBefore,
    int HpAfter,
    int MaBefore,
    int MaAfter,
    IReadOnlyList<CombatantDamage>? EachMonster = null,
    // Whether the tallies above were counted with "Cap at monster HP" on, and the
    // unknown-dealt total under the opposite choice. Each row carries its own
    // opposite numbers (CombatantDamage.DealtOther / TakenOther).
    bool Capped = false,
    int UnknownDealtOther = 0,
    bool Engaged = false,
    // Each line credited to a dealer, with what it did, and the lines behind the
    // unknown tallies.
    IReadOnlyList<DamageHit>? Hits = null,
    IReadOnlyList<string>? UnknownLines = null)
{
    // The round has damage no line named a side for — the totals' "unknown" row.
    public bool HasUnknown => UnknownDealt > 0 || UnknownTaken > 0;

    // The local player's own row.
    public int DamageDealt => Self.Dealt;
    public int DamageTaken => Self.Taken;

    private CombatantDamage Self
    {
        get
        {
            foreach (CombatantDamage c in Combatants)
                if (c.Name == DamageLineAttributor.Self) return c;
            return default;
        }
    }
}
