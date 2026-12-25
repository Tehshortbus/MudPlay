using MudPlay.Models.Profile;
using MudPlay.Services;

namespace MudPlay.Game.Combat;

// The Combat Round Meter's encounters. Every closed round adds to the fight in
// progress; a fight runs from its first round until the room is clear of hostiles
// (RoundDamageTracker.FightEnded), or until the next fight's first round when it
// ended on a lull instead. A finished fight goes to the character's history, newest
// first and at most HistoryLimit long, unless the meter keeps boss fights only and no
// boss on the Player Workshop list took part.
public sealed class CombatEncounterLog
{
    public const string LogCategory = "Meter";
    public const int HistoryLimit = 50;
    public const int UnknownLineLimit = 40;

    // A fight with no round for this long is over even with no room-clear to say so.
    private static readonly TimeSpan StaleAfter = RoundDamageTracker.FightGap;

    private readonly ProfileService _profile;
    private readonly Func<string, bool> _isBoss;
    private readonly Func<RoundTotalsWindowSettings> _options;
    private readonly Func<DateTimeOffset> _now;
    private readonly LogService? _log;
    private bool _open;

    // The fight in progress, or the last one when none is.
    public CombatEncounter? Current { get; private set; }
    public bool InProgress => _open;

    public IReadOnlyList<CombatEncounter> History =>
        _profile.Current?.CombatEncounters ?? (IReadOnlyList<CombatEncounter>)Array.Empty<CombatEncounter>();

    public event Action? Changed;

    public CombatEncounterLog(ProfileService profile, Func<string, bool> isBoss,
        Func<RoundTotalsWindowSettings> options, Func<DateTimeOffset>? now = null, LogService? log = null)
    {
        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        _isBoss = isBoss ?? throw new ArgumentNullException(nameof(isBoss));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _now = now ?? (static () => DateTimeOffset.UtcNow);
        _log = log;
        // A fight that ended on a lull is written with the profile, as long as it is over.
        _profile.ProfileSaving += _ =>
        {
            if (_open && Current is { } fight && _now() - fight.EndedUtc > StaleAfter) Finish(save: false);
        };
        _profile.ProfileLoaded += _ =>
        {
            Current = null;
            _open = false;
            Changed?.Invoke();
        };
    }

    public void Publish(RoundSummary round)
    {
        if (!_open || round.FightRound == 1)
        {
            Finish(save: true);
            Current = new CombatEncounter { StartedUtc = round.StartedAt };
            _open = true;
        }
        Add(Current!, round);
        Changed?.Invoke();
    }

    // The room is clear of hostiles: the fight in progress is over.
    public void EndFight()
    {
        if (!_open) return;
        Finish(save: true);
        Changed?.Invoke();
    }

    private void Add(CombatEncounter fight, RoundSummary round)
    {
        fight.Rounds++;
        fight.EndedUtc = round.EndedAt;
        foreach (CombatantDamage c in round.Combatants)
        {
            CombatEncounterRow row = RowFor(fight.Rows, c.Name, c.Kind);
            AddTallies(row, c, round.Capped);
            row.Count = Math.Max(row.Count, c.Count);
        }
        foreach (CombatantDamage c in round.EachMonster ?? Array.Empty<CombatantDamage>())
            AddTallies(RowFor(fight.EachMonster, c.Name, CombatantKind.Monster), c, round.Capped);
        foreach (DamageHit hit in round.Hits ?? Array.Empty<DamageHit>())
        {
            CombatEncounterRow row = RowFor(fight.Rows, hit.Dealer, kind: null);
            AttackStats? stats = row.Attacks.Find(a => a.Attack == hit.Attack);
            if (stats is null) row.Attacks.Add(stats = new AttackStats { Attack = hit.Attack });
            stats.Add(hit.Amount);
        }
        if (round.HasUnknown)
        {
            CombatEncounterRow unknown = RowFor(fight.Rows, "Unknown", kind: null);
            unknown.Rounds++;
            int dealtOther = round.UnknownDealtOther;
            unknown.Dealt += round.Capped ? dealtOther : round.UnknownDealt;
            unknown.DealtCapped += round.Capped ? round.UnknownDealt : dealtOther;
            unknown.Taken += round.UnknownTaken;
            unknown.TakenCapped += round.UnknownTaken;
        }
        foreach (string line in round.UnknownLines ?? Array.Empty<string>())
        {
            if (fight.UnknownLines.Count < UnknownLineLimit) fight.UnknownLines.Add(line);
            else fight.UnknownLinesDropped++;
        }
        foreach (CombatEncounterRow row in fight.Rows.Concat(fight.EachMonster))
            if (row.Kind == CombatantKind.Monster) row.Boss = _isBoss(row.Name);
        NameTarget(fight);
    }

    // The row of this name, made when the fight first sees it. A hit's dealer always
    // has its row from the round's combatants; kind null leaves the row's kind as it is.
    private static CombatEncounterRow RowFor(List<CombatEncounterRow> rows, string name, CombatantKind? kind)
    {
        CombatEncounterRow? row = rows.Find(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row is null) rows.Add(row = new CombatEncounterRow { Name = name, Kind = kind, Count = 0 });
        else if (kind is not null) row.Kind = kind;
        return row;
    }

    private static void AddTallies(CombatEncounterRow row, CombatantDamage c, bool capped)
    {
        row.Rounds++;
        int dealtOther = c.DealtOther ?? c.Dealt, takenOther = c.TakenOther ?? c.Taken;
        row.Dealt += capped ? dealtOther : c.Dealt;
        row.DealtCapped += capped ? c.Dealt : dealtOther;
        row.Taken += capped ? takenOther : c.Taken;
        row.TakenCapped += capped ? c.Taken : takenOther;
    }

    // A boss only standing in the room while something else is fought doesn't make the
    // fight its own.
    private static void NameTarget(CombatEncounter fight)
    {
        CombatEncounterRow? target = fight.Rows
            .Where(r => r.Kind == CombatantKind.Monster)
            .OrderByDescending(r => r.Boss && (r.Dealt > 0 || r.Taken > 0))
            .ThenByDescending(r => r.Taken)
            .ThenByDescending(r => r.Dealt)
            .FirstOrDefault();
        fight.Target = target?.Name ?? "Unknown foe";
        fight.Boss = target is { Boss: true } t && (t.Dealt > 0 || t.Taken > 0);
    }

    // The fight in progress is over: into the history when it is one to keep. save is
    // false inside the profile's own save, which writes it anyway.
    private void Finish(bool save)
    {
        if (!_open || Current is not { } fight) return;
        _open = false;
        bool anyDamage = fight.Rows.Any(r => r.Dealt > 0 || r.Taken > 0);
        bool bossOnly = _options().BossEncountersOnly;
        if (!anyDamage || (bossOnly && !fight.Boss) || _profile.Current is not { } profile)
        {
            _log?.Debug(LogCategory, $"encounter '{fight.Target}' ({fight.Rounds} rds) not kept: "
                + (!anyDamage ? "no damage" : bossOnly && !fight.Boss ? "boss fights only" : "no profile"));
            return;
        }
        profile.CombatEncounters ??= new List<CombatEncounter>();
        profile.CombatEncounters.Insert(0, fight);
        if (profile.CombatEncounters.Count > HistoryLimit)
            profile.CombatEncounters.RemoveRange(HistoryLimit, profile.CombatEncounters.Count - HistoryLimit);
        _log?.Info(LogCategory, $"encounter '{fight.Target}'{(fight.Boss ? " (boss)" : "")} kept: {fight.Rounds} rds, "
            + $"{fight.Rows.Where(r => r.Kind is CombatantKind.Self or CombatantKind.Party or CombatantKind.Player).Sum(r => r.Dealt)} dealt by players");
        if (save) _profile.Save();
    }

    public string Describe() => Current is not { } fight
        ? $"no encounter; {History.Count} kept"
        : $"{(_open ? "in progress" : "last")}: '{fight.Target}'{(fight.Boss ? " (boss)" : "")}, {fight.Rounds} rds, "
          + $"{fight.Rows.Count} rows, {fight.UnknownLines.Count + fight.UnknownLinesDropped} unknown lines; "
          + $"{History.Count} kept, {(_options().BossEncountersOnly ? "boss fights only" : "every fight")}";
}
