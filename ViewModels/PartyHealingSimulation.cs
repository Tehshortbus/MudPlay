using MudPlay.Models.Profile;

namespace MudPlay.ViewModels;

// The Party & Healing window's Simulate: made-up hits, heals and ailments played on
// the frames each round, so the bars, marker lines, damage animation and chips can be
// tried without a fight. It only moves the rows' displayed values: nothing is sent to
// the game or saved, and the heals it plays follow the window's own marker lines.
public sealed class PartyHealingSimulation
{
    private const int HealCostPercent = 8;
    private const int ManaRegenPercent = 3;
    private static readonly string[] Ailments = { "held", "poisoned", "diseased", "blinded", "confused" };

    private readonly Random _random;
    // Rounds left on each ailment a row carries; each wears off on its own.
    private readonly Dictionary<PartyFrameRowViewModel, Dictionary<string, int>> _ailments = new();
    private bool _started;
    private SimulatedClick? _click;

    public PartyHealingSimulation(int seed) => _random = new Random(seed);

    // Who joins a solo simulation: made-up members, so there's a party to watch.
    public static IReadOnlyList<PartyFrameRowViewModel> StandIns(bool withSelf)
    {
        List<PartyFrameRowViewModel> rows = new();
        if (withSelf) rows.Add(new("You", "Level 20 - Cleric", 240, 180, isKai: false, Models.Profile.PartyRank.Back));
        rows.Add(new("Ardent", "Level 22 - Warrior", 410, 0, isKai: false, Models.Profile.PartyRank.Front));
        rows.Add(new("Moira", "Level 21 - Mystic", 300, 90, isKai: true, Models.Profile.PartyRank.Mid));
        rows.Add(new("Hollis", "Level 19 - Druid", 220, 200, isKai: false, Models.Profile.PartyRank.Back));
        return rows;
    }

    public SimulatedClick? PendingClick => _click;

    // A click on a frame, chip or party chip: it goes out on the next round, ahead of
    // the automatic heals, as a real click would. The same click again takes it back.
    public bool ToggleClick(SimulatedClick click)
    {
        if (_click is { } c && c.Target == click.Target && string.Equals(c.Spell, click.Spell, StringComparison.OrdinalIgnoreCase))
        {
            _click = null;
            return false;
        }
        _click = click;
        return true;
    }

    public void Forget(PartyFrameRowViewModel row)
    {
        _ailments.Remove(row);
        if (_click?.Target == row) _click = null;
    }

    // One round: the hits land, the click (if any) goes out, then one automatic heal
    // for whoever is lowest under their lines. Returns what happened, for the log.
    public IReadOnlyList<string> PlayRound(IReadOnlyList<PartyFrameRowViewModel> rows, HealingSettings healing)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(healing);
        List<string> events = new();
        if (rows.Count == 0) return events;

        foreach (PartyFrameRowViewModel row in rows)
        {
            int mp = row.MpPercent + (row.HasMana ? ManaRegenPercent : 0);
            int hp = row.HpPercent;
            if (_random.NextDouble() < 0.45)
            {
                int hit = _random.Next(4, 23);
                hp = Math.Max(1, hp - hit);
                events.Add($"{row.Name} takes {row.HpPercent - hp}% ({row.HpPercent}% → {hp}%)");
            }
            row.SimulateVitals(hp, mp);
        }

        AgeAilments(events);
        // Two members start afflicted so the chips show at once; after that one lands most rounds.
        int afflictions = _started ? (_random.NextDouble() < 0.4 ? 1 : 0) : Math.Min(2, rows.Count);
        _started = true;
        foreach (PartyFrameRowViewModel row in rows.OrderBy(_ => _random.Next()).Take(afflictions)) Afflict(row, events);

        bool cast = false;
        if (_click is { } click)
        {
            _click = null;
            cast = true;
            PlayClick(click, rows, events);
        }
        if (!cast) AutoHeal(rows, healing, events);
        return events;
    }

    private void PlayClick(SimulatedClick click, IReadOnlyList<PartyFrameRowViewModel> rows, List<string> events)
    {
        if (click.Cures is { } ailment && click.Target is { } patient)
        {
            Cure(patient, ailment);
            events.Add($"click cast {click.Spell} on {patient.Name}: {ailment} cured");
            return;
        }
        IEnumerable<PartyFrameRowViewModel> targets = click.Target is { } one ? new[] { one } : rows;
        foreach (PartyFrameRowViewModel row in targets) Heal(row, click.Target is null ? 20 : 35);
        events.Add($"click cast {click.Spell} on {(click.Target?.Name ?? "the party")}");
    }

    // The lowest member under a line gets the heal that line stands for.
    private static void AutoHeal(IReadOnlyList<PartyFrameRowViewModel> rows, HealingSettings healing, List<string> events)
    {
        PartyFrameRowViewModel? low = null;
        foreach (PartyFrameRowViewModel row in rows)
            if (row.MinorBand >= 0 && row.HpPercent < row.MinorBand && (low is null || row.HpPercent < low.HpPercent))
                low = row;
        if (low is null) return;

        bool emergency = low.IsSelf && low.EmergencyLine >= 0 && low.HpPercent < low.EmergencyLine;
        bool major = low.MajorBand >= 0 && low.HpPercent < low.MajorBand;
        string? spell = low.IsSelf
            ? (emergency ? healing.EmergencyHealSpell : major ? healing.MajorHealSpell : healing.MinorHealSpell)
            : (major ? healing.MajorPartyHealSpell : healing.MinorPartyHealSpell);
        if (string.IsNullOrWhiteSpace(spell)) return;
        int before = low.HpPercent;
        Heal(low, emergency ? 55 : major ? 40 : 25);
        events.Add($"{(emergency ? "emergency" : major ? "major" : "minor")} heal {spell.Trim()} on {low.Name} ({before}% → {low.HpPercent}%)");
    }

    private static void Heal(PartyFrameRowViewModel row, int amount) =>
        row.SimulateVitals(Math.Min(100, row.HpPercent + amount), row.MpPercent - (row.HasMana ? HealCostPercent : 0));

    private void Afflict(PartyFrameRowViewModel row, List<string> events)
    {
        string ailment = Ailments[_random.Next(Ailments.Length)];
        if (!_ailments.TryGetValue(row, out Dictionary<string, int>? carried)) _ailments[row] = carried = new();
        carried[ailment] = _random.Next(6, 10);
        Show(row);
        events.Add($"{row.Name} is {ailment}");
    }

    // An ailment nobody cures wears off after a few rounds.
    private void AgeAilments(List<string> events)
    {
        foreach ((PartyFrameRowViewModel row, Dictionary<string, int> carried) in _ailments.ToList())
        {
            foreach (string ailment in carried.Keys.ToList())
            {
                if (--carried[ailment] > 0) continue;
                carried.Remove(ailment);
                events.Add($"{row.Name}'s {ailment} wears off");
            }
            if (carried.Count == 0) _ailments.Remove(row);
            Show(row);
        }
    }

    private void Cure(PartyFrameRowViewModel row, string ailment)
    {
        if (_ailments.TryGetValue(row, out Dictionary<string, int>? carried) && carried.Remove(ailment) && carried.Count == 0)
            _ailments.Remove(row);
        Show(row);
    }

    private void Show(PartyFrameRowViewModel row)
    {
        Dictionary<string, int>? carried = _ailments.GetValueOrDefault(row);
        bool Has(string ailment) => carried?.ContainsKey(ailment) == true;
        row.SimulateAilments(Has("held"), Has("poisoned"), Has("diseased"), Has("blinded"), Has("confused"));
    }
}

