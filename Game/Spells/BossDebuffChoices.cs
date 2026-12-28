using MudPlay.Game.GameData;
using MudPlay.Models.Profile;
using MudPlay.Services;

namespace MudPlay.Game.Spells;

// What this character ticks and unticks for each boss in the Debuff Watchdog, read and
// written the same way by the window and by @debuff: the bosses it knows, the debuffs
// each lists (BossDebuffOption), and a tick saved to the character's setup for the boss
// at once. Changed fires on every save, so an open window shows a remote tick.
public sealed class BossDebuffChoices
{
    private readonly Func<CharacterProfile?> _profile;
    private readonly Action _save;
    private readonly Func<IReadOnlyList<BossDebuffSpell>> _known;
    private readonly Func<int, int> _spellImmunity;
    private readonly Func<IReadOnlyList<BossCandidate>> _bosses;
    private readonly LogService? _log;

    // known: the debuffs in the spell book; spellImmunity: a boss's (by Monsters number),
    // 0 for none; bosses: the bosses the Watchdog lists.
    public BossDebuffChoices(Func<CharacterProfile?> profile, Action save, Func<IReadOnlyList<BossDebuffSpell>> known,
        Func<int, int> spellImmunity, Func<IReadOnlyList<BossCandidate>> bosses, LogService? log = null)
    {
        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        _save = save ?? throw new ArgumentNullException(nameof(save));
        _known = known ?? throw new ArgumentNullException(nameof(known));
        _spellImmunity = spellImmunity ?? throw new ArgumentNullException(nameof(spellImmunity));
        _bosses = bosses ?? throw new ArgumentNullException(nameof(bosses));
        _log = log;
    }

    public event Action? Changed;

    public IReadOnlyList<BossDebuffSpell> Known() => _known();

    public IReadOnlyList<BossCandidate> Bosses() => _bosses();

    public BossDebuffSetup? SetupFor(int monsterNumber) =>
        _profile()?.BossDebuffs?.FirstOrDefault(s => s.MonsterNumber == monsterNumber);

    public IReadOnlyList<BossDebuffOption> OptionsFor(int monsterNumber) =>
        BossDebuffOption.For(SetupFor(monsterNumber), _known(), _spellImmunity(monsterNumber));

    // The debuffs the cycle and the keep-up cast on the boss.
    public IReadOnlyList<BossDebuffSpell> UsedOn(int monsterNumber) =>
        BossDebuffOption.UsedOn(SetupFor(monsterNumber), _known(), _spellImmunity(monsterNumber));

    // The bosses a name means: those with exactly that name (ignoring case), or failing
    // any, those of the one name that holds it. Several when bosses share a name (the
    // two Nahrs). Empty, with why, when it means none or more than one name.
    public (IReadOnlyList<BossCandidate> Bosses, string? Refusal) Find(string named)
    {
        string wanted = named.Trim();
        IReadOnlyList<BossCandidate> all = _bosses();
        List<BossCandidate> exact = all.Where(b => string.Equals(b.Name, wanted, StringComparison.OrdinalIgnoreCase)).ToList();
        if (exact.Count > 0) return (exact, null);
        List<BossCandidate> holding = all.Where(b => b.Name.Contains(wanted, StringComparison.OrdinalIgnoreCase)).ToList();
        int names = holding.Select(b => b.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        return names switch
        {
            0 => (Array.Empty<BossCandidate>(), $"no boss named {wanted}"),
            1 => (holding, null),
            _ => (Array.Empty<BossCandidate>(), $"'{wanted}' names more than one boss"),
        };
    }

    // Ticks (or unticks) a debuff for the boss and saves it; the first tick sets the boss up.
    public void SetEnabled(int monsterNumber, string bossName, string code, bool enabled, string by)
    {
        if (SetupOrNew(monsterNumber, bossName) is not { } setup) return;
        Tick(setup, code, enabled);
        _save();
        _log?.Info(BossDebuffTimers.LogSource, $"{code.Trim()} {(enabled ? "ticked" : "unticked")} for {bossName} ({by})");
        Changed?.Invoke();
    }

    // Gives one boss another's ticks and keep-up. A debuff that can't land on it is saved
    // unticked there, whatever the other boss has (user, 2026-12-27).
    public void Copy(int fromNumber, BossCandidate to)
    {
        ArgumentNullException.ThrowIfNull(to);
        if (!CopyInto(OptionsFor(fromNumber), SetupFor(fromNumber)?.KeepUpInFight ?? true, to)) return;
        _save();
        _log?.Info(BossDebuffTimers.LogSource, $"debuff ticks copied to {to.Name}");
        Changed?.Invoke();
    }

    // Sets the debuffs named in ticks (by cast code: on or off) for every boss the
    // Watchdog lists. A debuff ticked on is ticked only for the bosses it can land on;
    // for the rest it is left unticked. One ticked off is unticked everywhere. A debuff
    // not named, and each boss's keep-up, are left as they are (user, 2026-12-28).
    // Returns how many bosses were set.
    public int ApplyToAll(IReadOnlyDictionary<string, bool> ticks)
    {
        ArgumentNullException.ThrowIfNull(ticks);
        List<(BossDebuffSpell Spell, bool On)> named = new();
        foreach (BossDebuffSpell spell in _known())
            if (ticks.TryGetValue(spell.Code, out bool on)) named.Add((spell, on));
        if (named.Count == 0) return 0;
        int count = 0;
        foreach (BossCandidate boss in _bosses().DistinctBy(b => b.Number))
        {
            if (SetupOrNew(boss.Number, boss.Name) is not { } setup) continue;
            int immunity = _spellImmunity(boss.Number);
            foreach ((BossDebuffSpell spell, bool on) in named)
                Tick(setup, spell.Code, on && spell.WhyItCantLand(immunity) is null);
            count++;
        }
        if (count == 0) return 0;
        _save();
        string Codes(bool on) => string.Join(", ", named.Where(n => n.On == on).Select(n => n.Spell.Code));
        _log?.Info(BossDebuffTimers.LogSource,
            $"debuffs applied to all {count} bosses: on [{Codes(true)}] where they land, off [{Codes(false)}]");
        Changed?.Invoke();
        return count;
    }

    private bool CopyInto(IReadOnlyList<BossDebuffOption> from, bool keepUp, BossCandidate to)
    {
        if (SetupOrNew(to.Number, to.Name) is not { } setup) return false;
        int immunity = _spellImmunity(to.Number);
        foreach (BossDebuffOption option in from)
            Tick(setup, option.Spell.Code, option.Enabled && option.Spell.WhyItCantLand(immunity) is null);
        setup.KeepUpInFight = keepUp;
        return true;
    }

    private BossDebuffSetup? SetupOrNew(int monsterNumber, string bossName)
    {
        if (_profile() is not { } profile) return null;
        if (SetupFor(monsterNumber) is { } setup) return setup;
        setup = new BossDebuffSetup { MonsterNumber = monsterNumber, BossName = bossName };
        (profile.BossDebuffs ??= new List<BossDebuffSetup>()).Add(setup);
        return setup;
    }

    private static void Tick(BossDebuffSetup setup, string code, bool enabled)
    {
        if (BossDebuffOption.SlotFor(setup, code) is { } slot) slot.Enabled = enabled;
        else setup.Debuffs.Add(new BossDebuffSlot { Spell = code.Trim(), Enabled = enabled });
    }
}
