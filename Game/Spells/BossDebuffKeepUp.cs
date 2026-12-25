using MudPlay.Models.Profile;
using MudPlay.Services;

namespace MudPlay.Game.Spells;

// Keeps a boss's debuffs up while it is fought: in a fight in the room of a boss whose
// Debuff Watchdog setup has "keep up during the fight" ticked, the debuff closest to
// wearing off within the next round is offered to CastingDirector's Debuffing slot,
// ahead of the combat profile's own debuff. Recasting one still up renews it rather
// than being turned away (GAME_MECHANICS "Debuffs on a boss — cycling them on from the
// next room"), so recasting a round early costs nothing but the round's cast.
public sealed class BossDebuffKeepUp
{
    // A debuff with less than this left is recast now: it would wear off before the
    // round after next.
    public static readonly TimeSpan RecastAhead = TimeSpan.FromSeconds(6);

    // How long a cast's success line is waited for: until about the next round.
    public static readonly TimeSpan WatchWindow = TimeSpan.FromSeconds(6);

    private readonly BossDebuffTimers _timers;
    private readonly Func<IReadOnlyList<BossDebuffSetup>> _setups;
    private readonly Func<int, string?> _bossHere;
    private readonly Func<string, BossDebuffSpell?> _spell;
    private readonly Func<bool> _fighting;
    private readonly Func<bool> _paused;
    private readonly LogService? _log;
    private readonly Func<int, int> _spellImmunity;
    private (string Boss, BossDebuffSpell Spell)? _picked;

    // bossHere: the name a boss shows in this room (its Monsters number), null when it
    // isn't here; fighting: a fight is on in this room; paused: the cycle is running,
    // and it casts for itself; spellImmunity: a boss's (by Monsters number), 0 for none.
    public BossDebuffKeepUp(BossDebuffTimers timers, Func<IReadOnlyList<BossDebuffSetup>> setups,
        Func<int, string?> bossHere, Func<string, BossDebuffSpell?> spell, Func<bool> fighting,
        Func<bool> paused, LogService? log = null, Func<int, int>? spellImmunity = null)
    {
        _timers = timers ?? throw new ArgumentNullException(nameof(timers));
        _setups = setups ?? throw new ArgumentNullException(nameof(setups));
        _bossHere = bossHere ?? throw new ArgumentNullException(nameof(bossHere));
        _spell = spell ?? throw new ArgumentNullException(nameof(spell));
        _fighting = fighting ?? throw new ArgumentNullException(nameof(fighting));
        _paused = paused ?? throw new ArgumentNullException(nameof(paused));
        _log = log;
        _spellImmunity = spellImmunity ?? (_ => 0);
    }

    // The debuff to cast this round, cast code and target (null for a room spell), or
    // null when none is due.
    public (string Spell, string? Target)? Pick()
    {
        _picked = null;
        if (_paused() || !_fighting()) return null;
        foreach (BossDebuffSetup setup in _setups())
        {
            if (!setup.KeepUpInFight || _bossHere(setup.MonsterNumber) is not { } shown) continue;
            if (_timers.IsWatching(setup.BossName)) return null;
            int immunity = _spellImmunity(setup.MonsterNumber);
            BossDebuffSpell? due = null;
            TimeSpan dueLeft = TimeSpan.MaxValue;
            foreach (BossDebuffSlot slot in setup.Debuffs)
            {
                if (!slot.Enabled || _spell(slot.Spell) is not { } spell || spell.WhyItCantLand(immunity) is not null) continue;
                TimeSpan left = _timers.Remaining(setup.BossName, spell.Code) ?? TimeSpan.Zero;
                if (left >= RecastAhead || left >= dueLeft) continue;
                due = spell;
                dueLeft = left;
            }
            if (due is not { } pick) continue;
            _picked = (setup.BossName, pick);
            return (pick.Code, pick.AtRoom ? null : shown);
        }
        return null;
    }

    // The coordinator sent the cast Pick offered: watch for its success line. False when
    // Pick offered nothing, so the cast was the combat profile's.
    public bool Commit()
    {
        if (_picked is not { } p) return false;
        _picked = null;
        _log?.Info(BossDebuffTimers.LogSource, $"keeping {p.Boss} debuffed: cast {p.Spell.Code}");
        _timers.Expect(p.Boss, p.Spell, WatchWindow);
        return true;
    }
}
