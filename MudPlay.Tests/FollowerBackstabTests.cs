using System.Text;
using MudPlay.Game;
using MudPlay.Game.Combat;
using MudPlay.Game.GameData;
using MudPlay.Game.Map;
using MudPlay.Game.Stealth;
using MudPlay.Models.GameData;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using Xunit;

namespace MudPlay.Tests;

// Backstabs by a party follower, who sends no move: the leader's drag is the approach
// and the re-sneak after a fight is the only moment to change gear. Report
// paradigm-20261216-000037: the follower opened with `a`, attack weapon in hand, in
// every room it was dragged into sneaking.
public sealed class FollowerBackstabTests
{
    // The stealth, combat and combat-state engines as AppServices wires them, fed the
    // game's bytes. Wire holds everything sent, gear included, in order.
    private sealed class Rig : IDisposable
    {
        private readonly MessageRouter _router = new();
        private readonly PlayerState _state = new();
        private readonly ManualClock _clock = new();
        private readonly ManualTimers _timers = new();
        private readonly MonsterMessageStore _monsters = new();
        private readonly LogService _log = new();
        private readonly RoomEntityClassifier _classifier;
        private readonly CombatStateTracker _tracker;
        private readonly MonsterDeathWatcher _deaths;
        private readonly ServerFeed _server;

        public Rig()
        {
            DefaultPatterns.Seed(_router);
            _server = new ServerFeed(_router, () => _clock.Now);
            PlayerDatabase players = new(new ProfileService(), () => null);
            players.Players.Add(new PlayerRecord(
                GivenName: "Xerxes", FamilyName: "", Class: "Ranger", Race: "Human", Alignment: "Neutral",
                Title: null, Gang: null, Role: null,
                FirstSeenUtc: DateTime.UtcNow, LastSeenUtc: DateTime.UtcNow));
            _monsters.Messages.Add(new MonsterMessageRecord(
                Id: "M455", Name: "duergar warrior", Links: [new GameDataLink("Monsters", 455)]));

            _classifier = new RoomEntityClassifier(_router, _monsters, players, _log, now: () => _clock.Now);
            _tracker = new CombatStateTracker(_router, new MovementCoordinator(), _classifier, _monsters, _state,
                isAutoAttackEnabled: () => true, resolveOverlay: _ => new MonsterOverlay(), clock: () => _clock.Now);
            _deaths = new MonsterDeathWatcher(_router, _log, now: () => _clock.Now);
            Combat = new CombatManager(_router, _classifier, _monsters,
                resolveOverlay: _ => new MonsterOverlay(), party: new PartyState(), readSettings: () => Settings,
                isEnabled: () => true, readOwnGivenName: () => "Vanish", post: a => a(), log: _log,
                now: () => _clock.Now);
            _deaths.MonsterDied += evt => { if (evt.RoomSpellRoster is null) Combat.NoteUnattributedDeath(); };
            Stealth = new StealthManager(_router, _state, _log, now: () => _clock.Now, schedule: _timers.Arm);

            Combat.SetWireSender(Send);
            Combat.SetWeaponActuator((weapon, _, _) => Wield(weapon), () => Wire.Add("wear shadow cloak"));
            Combat.SetBackstabHooks(() => Stealth.IsStealthedHere, _ => false);
            Combat.SetSneakBrokeOnEntryProbe(Stealth.TakeSneakBrokeOnEntry);
            Combat.SetBackstabFailureFlee(() => false);          // a party follower never flees
            Stealth.SetWireSender(Send);
            Stealth.SetAutoToggles(() => true, () => false);
            Stealth.SetSneakBlockCheck(() => _tracker.HasRoomNpc);
            Stealth.SetEngineDrivingCheck(() => false);
            Stealth.SetGearBeforeReSneak(Combat.WearBackstabGear, () => false);
            Stealth.FollowDragged += Combat.NoteFollowDrag;
            Stealth.StateChanged += (prev, next) =>
            {
                if (next == StealthState.Hidden && prev != StealthState.Hidden) Combat.RearmBackstabForHide();
            };
            _tracker.CombatSpentStealth += Stealth.NoteCombatEndedStealthReset;
        }

        public CombatManager Combat { get; }
        public StealthManager Stealth { get; }
        public List<string> Wire { get; } = new();
        public string? Weapon { get; private set; } = "lifestealer";

        public CombatSettings Settings { get; } = new()
        {
            NormalAttackCommand = "a",
            DoBackstab = true,
            NormalWeapon = "lifestealer",
            BackstabWeapon = "blacksteel epee",
        };

        private void Send(byte[] bytes)
        {
            string command = Encoding.Latin1.GetString(bytes).TrimEnd('\r');
            if (command.Length > 0) Wire.Add(command);       // a bare CR only re-displays the room
        }

        // EquipmentManager skips a weapon already in hand.
        private void Wield(string? weapon)
        {
            if (weapon == Weapon) return;
            Weapon = weapon;
            Wire.Add($"eq {weapon}");
        }

        public void Line(string text)
        {
            _clock.Advance(TimeSpan.FromMilliseconds(1));
            _server.Line(text);
        }

        // The leader's move, in the order the game prints it. after: a line between the
        // drag and the room. The exits line is where the tracker confirms the new room.
        public void Drag(string alsoHere, bool sneaking = true, string? after = null)
        {
            if (sneaking) Line("Sneaking...");
            Line(" -- Following your Party leader east --");
            if (after is not null) Line(after);
            Line("Silver Mine Tunnel");
            Line($"Also here: {alsoHere}.");
            Line("Obvious exits: east, west");
            Stealth.NoteRoomChanged();
        }

        // Our attack, the round that kills, and the re-sneak a beat after the room clears.
        public void WinTheFight(string monster)
        {
            Line("*Combat Engaged*");
            _clock.Advance(TimeSpan.FromSeconds(4));
            Line($"You cut {monster} for 24 damage!");
            Line("You gain 1800 experience.");
            Line("*Combat Off*");
            _clock.Advance(StealthManager.InPlaceReSneakDelay);
            _timers.RunDue(StealthManager.InPlaceReSneakDelay);
            Line("Attempting to sneak...");
        }

        public void Dispose()
        {
            Combat.Dispose();
            Stealth.Dispose();
            _tracker.Dispose();
            _deaths.Dispose();
            _classifier.Dispose();
        }
    }

    // A follower that has already fought once, and sneaks again where it stands.
    private static Rig AfterAFight()
    {
        Rig rig = new();
        rig.Drag("Xerxes, thin duergar warrior", sneaking: false);
        Assert.Equal("a thin duergar warrior", rig.Wire[^1]);
        rig.WinTheFight("thin duergar warrior");
        return rig;
    }

    // 23:44:49 in the report: `Sneaking...`, the drag, a duergar in the room.
    [Fact]
    public void DraggedInSneaking_OpensWithABackstab_InEveryRoom()
    {
        using Rig rig = AfterAFight();

        rig.Drag("Xerxes, fierce duergar warrior");
        Assert.Equal("bs fierce duergar warrior", rig.Wire[^1]);
        rig.WinTheFight("fierce duergar warrior");

        rig.Drag("Xerxes, angry duergar warrior");
        Assert.Equal("bs angry duergar warrior", rig.Wire[^1]);
    }

    // The attack weapon the last fight wielded stayed in hand for good: nothing put the
    // Backstab set back on. Equipping ends a sneak, so it goes out ahead of the `sn`.
    [Fact]
    public void AfterAFight_TheBackstabGearGoesOn_ThenTheSneak()
    {
        using Rig rig = AfterAFight();

        Assert.Equal(["eq blacksteel epee", "wear shadow cloak", "sn"], rig.Wire.TakeLast(3));
        rig.Drag("Xerxes, fierce duergar warrior");
        Assert.Equal("blacksteel epee", rig.Weapon);
    }

    // No `Sneaking...` ahead of the drag line: the sneak broke without a word.
    [Fact]
    public void DraggedInWithoutTheSneakingLine_OpensWithANormalAttack()
    {
        using Rig rig = AfterAFight();

        rig.Drag("Xerxes, fierce duergar warrior", sneaking: false);

        Assert.Equal("a fierce duergar warrior", rig.Wire[^1]);
    }

    // `set follow blind` shows no room for a drag, so the first roster read can come long
    // after the drag, over a sneak taken since.
    [Fact]
    public void DraggedInUnsneaked_WithNoRoomShown_ThenSneakingInPlace_GetsANormalAttack()
    {
        using Rig rig = AfterAFight();

        rig.Line(" -- Following your Party leader east --");
        rig.Stealth.NoteRoomChanged();
        Assert.Equal("sn", rig.Wire[^1]);
        rig.Line("Attempting to sneak...");
        rig.Line("Also here: Xerxes, nasty duergar warrior.");

        Assert.Equal("a nasty duergar warrior", rig.Wire[^1]);
    }

    // 23:58:48 in the report. An `sn` where we stand doesn't open a backstab on a
    // monster that then walks in (GAME_MECHANICS "Backstab").
    [Fact]
    public void MonsterWalkingIn_OnASneakTakenInPlace_GetsANormalAttack()
    {
        using Rig rig = AfterAFight();

        rig.Line("Also here: Xerxes, nasty duergar warrior.");

        Assert.Equal("a nasty duergar warrior", rig.Wire[^1]);
        Assert.Equal("lifestealer", rig.Weapon);
    }

    // Followed in sneaking to an empty room, the sneak still opens on a monster that
    // walks in (GAME_MECHANICS "Backstab").
    [Fact]
    public void MonsterWalkingIn_AfterAFollowIntoAnEmptyRoom_IsBackstabbed()
    {
        using Rig rig = AfterAFight();

        rig.Drag("Xerxes");
        rig.Line("Also here: Xerxes, nasty duergar warrior.");

        Assert.Equal("bs nasty duergar warrior", rig.Wire[^1]);
    }

    // 23:35:03 in the report: after an in-place sneak, a `hid` in the room does open
    // one, a re-display of the still empty room in between or not.
    [Fact]
    public void MonsterWalkingIn_AfterAHideInPlace_IsBackstabbed()
    {
        using Rig rig = AfterAFight();

        rig.Line("Attempting to hide...");
        rig.Line("Also here: Xerxes.");
        rig.Line("Also here: Xerxes, large duergar warrior.");

        Assert.Equal("bs large duergar warrior", rig.Wire[^1]);
    }

    // A follower never runs, so "Run if BS fails" has nothing to do: it fights.
    [Fact]
    public void SneakBrokenLoudlyOnTheWayIn_WithRunIfBackstabFails_FightsWhenNoRunStarts()
    {
        using Rig rig = AfterAFight();
        rig.Settings.RunIfBackstabFails = true;

        rig.Drag("Xerxes, fierce duergar warrior", after: "You make a sound as you enter the room!");

        Assert.Equal("a fierce duergar warrior", rig.Wire[^1]);
    }
}
