using System;
using System.Collections.Generic;
using System.Linq;
using MudPlay.Game;
using MudPlay.Game.Combat;
using Avalonia.Media;
using MudPlay.Models.Profile;
using MudPlay.Models.Settings;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using MudPlay.ViewModels;
using MudPlay.ViewModels.Settings;
using Xunit;

namespace MudPlay.Tests;

// The Combat Round Meter: damage lines, as the game prints them, close rounds in the
// round tracker; the rounds of one fight add up to an encounter, which is kept on the
// character's profile when it ends; and the meter draws it as bars with their totals,
// shares, damage per round, and what each attack did.
public sealed class CombatEncounterLogTests : IDisposable
{
    private readonly MessageRouter _router = new();
    private readonly PlayerState _state = new();
    private readonly RoundDamageTracker _tracker;
    private readonly ServerFeed _feed;
    private readonly ProfileService _profile = TestProfiles.Loaded();
    private readonly RoundTotalsWindowSettings _options = new();
    private readonly SettingsService _settings = new();
    private readonly CombatEncounterLog _log;
    private DateTimeOffset _now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public CombatEncounterLogTests()
    {
        DefaultPatterns.Seed(_router);
        _feed = new ServerFeed(_router);
        _tracker = new RoundDamageTracker(_router, _state, new LogService(), clock: () => _now);
        _tracker.SetNameSources(partyNames: () => new[] { "Bob Smith" }, selfName: () => "Fujin");
        _tracker.NoteRoomEntities(new RoomEntitiesObservation(
            "Also here: goblin, cave troll, Bob.",
            new[]
            {
                new RoomEntity("goblin", "goblin", EntityKind.Monster, 1),
                new RoomEntity("cave troll", "cave troll", EntityKind.Monster, 2),
                new RoomEntity("Bob", "Bob", EntityKind.Player, null),
            },
            _now));
        _log = new CombatEncounterLog(_profile, name => name == "cave troll", () => _options, () => _now);
        _tracker.RoundComplete += _log.Publish;
        _tracker.FightEnded += _log.EndFight;
    }

    public void Dispose() => _tracker.Dispose();

    private void Round(params string[] lines)
    {
        foreach (string line in lines) _feed.Line(line);
        _now = _now.AddSeconds(5);
        _tracker.OnCombatTick();
    }

    private void RoomClears()
    {
        _state.InCombat = false;
        _now = _now.AddSeconds(1);
    }

    private CombatRoundMeterViewModel Meter() =>
        new(_log, _profile, _settings, printsRounds: () => false, setPrintsRounds: _ => { });

    private static CombatMeterBarViewModel Bar(CombatRoundMeterViewModel meter, string name) =>
        meter.Bars.Single(b => b.Name == name);

    [Fact]
    public void AFightsRounds_AddUp_AndItIsKeptWhenTheRoomClears()
    {
        _state.InCombat = true;
        Round("You slash goblin for 10 damage!", "Bob bashes goblin for 4 damage!", "The goblin bites you for 3 damage!");
        Round("You slash goblin for 20 damage!", "You stab goblin for 6 damage!");
        Assert.True(_log.InProgress);
        Assert.Empty(_log.History);
        RoomClears();

        CombatEncounter fight = Assert.Single(_log.History);
        Assert.False(_log.InProgress);
        Assert.Equal("goblin", fight.Target);
        Assert.Equal(2, fight.Rounds);
        CombatEncounterRow you = fight.Rows.Single(r => r.Name == DamageLineAttributor.Self);
        Assert.Equal(36, you.Dealt);
        Assert.Equal(3, you.Taken);
        AttackStats slash = you.Attacks.Single(a => a.Attack == "slash");
        Assert.Equal((2, 10, 20, 30L), (slash.Hits, slash.Min, slash.Max, slash.Total));
        Assert.Equal(6, you.Attacks.Single(a => a.Attack == "stab").Max);
        Assert.Same(fight, _profile.Current!.CombatEncounters![0]);

        CombatRoundMeterViewModel meter = Meter();
        Assert.Equal("Current: goblin", meter.Title);
        Assert.Equal("2 rds", meter.RoundsText);
        Assert.Equal("36 (90%)", Bar(meter, "You").ValueText);
        Assert.Equal("18 rnd", Bar(meter, "You").PerRoundText);
        Assert.True(Bar(meter, "You").Bold);
        Assert.Equal(Color.Parse(CombatMeterLook.DefaultSelfColor), ((ISolidColorBrush)Bar(meter, "You").Edge).Color);
        Assert.Equal(Color.Parse(CombatMeterLook.DefaultPartyColor), ((ISolidColorBrush)Bar(meter, "Bob").Edge).Color);
        Assert.Contains("slash: 2 hits, min 10, max 20, avg 15", Bar(meter, "You").Tip);
        Assert.Equal(new[] { "40", "3" }, meter.Totals.Select(t => t.ValueText));
        Assert.True(meter.TotalsShown);
        meter.ShowTotals = false;
        Assert.False(meter.TotalsShown);

        meter.ShowTaken = true;
        Assert.Equal("40 (100%)", Bar(meter, "goblin").ValueText);
    }

    // Damage no line credits to anyone is its own bar, and hovering it shows those lines.
    [Fact]
    public void UnknownDamage_IsItsOwnBar_WithItsLinesOnHover()
    {
        _state.InCombat = true;
        Round("You slash goblin for 10 damage!", "Acid sears the cave troll for 7 damage!");

        CombatEncounter fight = _log.Current!;
        Assert.Equal(new[] { "Acid sears the cave troll for 7 damage!" }, fight.UnknownLines);
        CombatMeterBarViewModel unknown = Bar(Meter(), "Unknown");
        Assert.Equal("7", unknown.ValueText);
        Assert.Contains("Acid sears the cave troll for 7 damage!", unknown.Tip);
    }

    // Keeping boss fights only: an ordinary fight shows while it lasts but isn't kept; a
    // fight with a boss on the list is, named after the boss and starred.
    [Fact]
    public void BossFightsOnly_KeepsOnlyAFightWithABoss()
    {
        _options.BossEncountersOnly = true;
        _state.InCombat = true;
        Round("You slash goblin for 30 damage!");
        Assert.Equal("Current: goblin", Meter().Title);
        RoomClears();

        _state.InCombat = true;
        Round("You slash goblin for 30 damage!", "You slash cave troll for 5 damage!");
        RoomClears();

        CombatEncounter kept = Assert.Single(_log.History);
        Assert.Equal("cave troll", kept.Target);
        Assert.True(kept.Boss);
        Assert.Equal(Color.Parse(CombatMeterLook.DefaultBossColor), ((ISolidColorBrush)Bar(Meter(), "★ cave troll").Edge).Color);
    }

    // A fight that ended on a lull, with no room-clear, ends when the next fight starts;
    // and the meter can show a past fight while another is going.
    [Fact]
    public void AFightEndedOnALull_IsKeptWhenTheNextOneStarts_AndThePastOneCanBeShown()
    {
        Round("Bob bashes goblin for 4 damage!");
        _now = _now.AddSeconds(30);
        Round("Bob bashes cave troll for 9 damage!");

        CombatEncounter first = Assert.Single(_log.History);
        Assert.Equal("goblin", first.Target);
        CombatRoundMeterViewModel meter = Meter();
        Assert.Equal("Current: cave troll", meter.Title);

        meter.Show(first);
        Assert.Equal("History: goblin", meter.Title);
        Assert.Equal("4 (100%)", Bar(meter, "Bob").ValueText);
        meter.Show(null);
        Assert.Equal("Current: cave troll", meter.Title);
    }

    // The meter's colours and font set in Settings → Display reach an open meter when saved.
    [Fact]
    public void TheDisplayTabsLook_ReachesAnOpenMeter_WhenSaved()
    {
        _state.InCombat = true;
        Round("You slash goblin for 10 damage!");
        CombatRoundMeterViewModel meter = Meter();
        using DisplaySectionViewModel display = new(_profile, _settings);

        display.MeterMonster.Color = Color.Parse("#112233");
        display.SelectedMeterFontSize = display.MeterFontSizeOptions.Single(o => o.Value == 14);
        display.Apply();

        Assert.Equal(Color.Parse("#112233"), ((ISolidColorBrush)Bar(meter, "goblin").Edge).Color);
        Assert.Equal(14, meter.MeterFontSize);
        Assert.Equal("#112233", _settings.Current.CombatMeter!.MonsterColor);
        Assert.Null(_settings.Current.CombatMeter.SelfColor);
    }

    [Fact]
    public void TheHistory_KeepsTheNewestFifty()
    {
        _state.InCombat = true;
        for (int i = 0; i < CombatEncounterLog.HistoryLimit + 3; i++)
        {
            Round($"You slash goblin for {i + 1} damage!");
            RoomClears();
            _state.InCombat = true;
        }

        Assert.Equal(CombatEncounterLog.HistoryLimit, _log.History.Count);
        Assert.Equal(CombatEncounterLog.HistoryLimit + 3, _log.History[0].Rows.Single(r => r.Name == "You").Dealt);
    }

    [Theory]
    [InlineData("You slash goblin for 10 damage!", "You", "goblin", "slash")]
    [InlineData("Bob casts a fireball at the cave troll for 40 damage!", "Bob", "cave troll", "casts a fireball at")]
    [InlineData("The goblin bites you for 3 damage!", "goblin", "You", "bites")]
    [InlineData("Acid sears the goblin for 7 damage!", null, "goblin", "Acid sears")]
    public void AnAttack_IsTheLineWithoutItsSidesAndDamage(string line, string? source, string? target, string attack) =>
        Assert.Equal(attack, DamageAttackLabel.Of(line, source, target));
}
