using MudPlay.Game.Combat;
using MudPlay.Game.Spells;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using MudPlay.Terminal;
using Xunit;

namespace MudPlay.Tests;

// Settings → Combat "Hide combat lines": a ticked kind of line stays off the screen and
// out of the scrollback, while every reader of the line still gets it. Lines go in as
// bytes with the game's colours, through the emulator the filter is hooked to.
public sealed class CombatLineDisplayFilterTests
{
    private const int Red = 1, Green = 2, Cyan = 6, Magenta = 5, White = 7;

    private sealed class Harness : IDisposable
    {
        public MessageRouter Router { get; } = new();
        public ServerFeed Feed { get; }
        public CombatLineDisplayFilter Filter { get; }
        public List<string> Party { get; } = new() { "Raine" };
        public HashSet<string> Players { get; } = new(StringComparer.OrdinalIgnoreCase) { "Bob" };
        // The monsters the room's roster lists, by their shown and their record names.
        public List<string> RoomMonsters { get; } = new();
        public bool Unrecognized { get; set; }
        // The realm's death rows, as RealmEventLines reads them from the game data.
        public HashSet<string> DeathTexts { get; } = new() { "The giant rat falls to the ground with a tortured squeak." };

        public Harness(params CombatLineCategory[] hidden)
        {
            DefaultPatterns.Seed(Router);
            Feed = new ServerFeed(Router);
            // The spell table's own recognizer stands for the listings AppServices names.
            Filter = new CombatLineDisplayFilter(Router, () => Party, Players.Contains, () => Unrecognized, DeathTexts.Contains,
                () => RoomMonsters, SpellListParser.IsSpellListLine);
            Filter.SetHidden(hidden);
            Feed.Emulator.FinishedRowFate = Filter.TakeRowFate;
            Feed.Emulator.HeldRowHidden = Filter.HeldRowHidden;
        }

        public void Engage() => Feed.Line("*Combat Engaged*");

        public void Say(string text, int colour = White, bool bold = false) =>
            Feed.Coloured(new[] { (text, colour, bold) });

        public IReadOnlyList<string> Screen()
        {
            TerminalScreen screen = Feed.Emulator.Screen;
            List<string> rows = new();
            for (int y = 0; y < screen.Rows; y++)
            {
                string row = new string(screen.Row(y).ToArray().Select(c => c.Char).ToArray()).TrimEnd();
                if (row.Length > 0) rows.Add(row);
            }
            return rows;
        }

        public void Dispose() => Filter.Dispose();
    }

    public static TheoryData<string, int, bool, CombatLineCategory> EveryKind => new()
    {
        { "You slash green slime for 12 damage!", Red, true, CombatLineCategory.YourHits },
        { "You lunge at green slime!", Cyan, false, CombatLineCategory.YourMisses },
        { "Your swipe at zombie hits, but glances off its armour.", Red, false, CombatLineCategory.YourMisses },
        { "Raine hacks cave worm for 18 damage!", Red, true, CombatLineCategory.PartyHits },
        { "Raine lunges at cave worm!", Cyan, false, CombatLineCategory.PartyMisses },
        { "Bob slashes orc for 9 damage!", Red, true, CombatLineCategory.PlayerHits },
        { "Bob lunges at orc!", Cyan, false, CombatLineCategory.PlayerMisses },
        { "The zombie bludgeons you for 8 damage!", Red, true, CombatLineCategory.MonsterHitsOnYou },
        { "The red slime flails at you!", Cyan, false, CombatLineCategory.MonsterMissesOnYou },
        { "The zombie swings at you, but you dodge out of the way!", Cyan, false, CombatLineCategory.MonsterMissesOnYou },
        { "The green slime lashes at you, but your armour deflects the blow!", Red, false, CombatLineCategory.MonsterMissesOnYou },
        { "The cave worm chomps Raine for 9 damage!", Red, true, CombatLineCategory.MonsterHitsOnOthers },
        { "The cave worm lunges at Raine!", Cyan, false, CombatLineCategory.MonsterMissesOnOthers },
        { "You are poisoned for 2 damage!", Green, false, CombatLineCategory.DamageNoAttacker },
        { "The armour spikes stab cave worm for 3 damage!", White, false, CombatLineCategory.Reflects },
        { "Raine moves to attack cave worm.", White, false, CombatLineCategory.AttackStarts },
        { "Raine moves to cast fireball upon cave worm.", White, false, CombatLineCategory.AttackStarts },
        { "You gain 50 experience.", White, false, CombatLineCategory.Experience },
        { "12 copper drop to the ground.", White, false, CombatLineCategory.CoinDrops },
        { "3 silver drop to the ground.", White, false, CombatLineCategory.CoinDrops },
        { "The giant rat falls to the ground with a tortured squeak.", White, false, CombatLineCategory.DeathMessages },
    };

    [Theory]
    [MemberData(nameof(EveryKind))]
    public void EachKindOfLine_IsHiddenByItsOwnBox_AndNoOther(string text, int colour, bool bold, CombatLineCategory box)
    {
        using Harness own = new(box);
        own.Engage();
        own.Say(text, colour, bold);
        Assert.DoesNotContain(text, own.Screen());

        using Harness others = new(Enum.GetValues<CombatLineCategory>().Where(c => c != box).ToArray());
        others.Engage();
        others.Say(text, colour, bold);
        Assert.Contains(text, others.Screen());
    }

    [Theory]
    [MemberData(nameof(EveryKind))]
    public void WithNothingTicked_EveryLineIsShown(string text, int colour, bool bold, CombatLineCategory _)
    {
        using Harness h = new();
        h.Engage();
        h.Say(text, colour, bold);
        Assert.Contains(text, h.Screen());
    }

    [Fact]
    public void AHiddenLine_StillReachesEveryReader()
    {
        using Harness h = new(CombatLineCategory.Experience);
        List<string> dispatched = new();
        int matched = 0;
        h.Router.LineDispatched += line => dispatched.Add(line.Text);
        using IDisposable sub = h.Router.Subscribe(KnownPatterns.UserGainExperience, _ => matched++);

        h.Say("You gain 50 experience.");

        Assert.Contains("You gain 50 experience.", dispatched);
        Assert.Equal(1, matched);
        Assert.DoesNotContain("You gain 50 experience.", h.Screen());
    }

    [Fact]
    public void TheCombatMarkers_HaveTheirOwnBox_AndStillOpenTheFight()
    {
        using Harness h = new(CombatLineCategory.CombatMarkers, CombatLineCategory.YourMisses);
        h.Engage();
        h.Say("You lunge at green slime!", Cyan);
        h.Feed.Line("*Combat Off*");
        Assert.Empty(h.Screen());

        // The window closed with its hidden marker: a dark cyan line is no miss now.
        h.Say("You lunge at nothing in particular!", Cyan);
        Assert.Contains("You lunge at nothing in particular!", h.Screen());
    }

    [Fact]
    public void AHitOutsideOurFight_IsStillHidden_ButAColourAloneIsNot()
    {
        using Harness h = new(CombatLineCategory.MonsterHitsOnYou, CombatLineCategory.MonsterMissesOnYou);

        h.Say("The zombie bludgeons you for 8 damage!", Red, true);
        h.Say("The river glitters at you!", Cyan);

        Assert.DoesNotContain("The zombie bludgeons you for 8 damage!", h.Screen());
        Assert.Contains("The river glitters at you!", h.Screen());
    }

    // A monster that attacks on sight swings as we walk in, before *Combat Engaged*.
    // Report paradigm-20261203-150113: these showed while every later miss was hidden.
    [Fact]
    public void AMissOnUsBeforeOurFight_IsHidden_WhenTheRoomListsTheMonster()
    {
        using Harness h = new(CombatLineCategory.MonsterMissesOnYou);
        h.RoomMonsters.AddRange(new[] { "large lashworm", "lashworm", "big filthbug", "filthbug" });

        h.Say("The large lashworm lunges at you!", Cyan);
        h.Say("The big filthbug swipes at you with its claws!", Cyan);
        h.Say("The giant rat lunges at you!", Cyan);

        Assert.Equal(new[] { "The giant rat lunges at you!" }, h.Screen());
        Assert.Contains("MonsterMissesOnYou 2", h.Filter.Summary());
    }

    // `spells` typed mid-fight: its rows are dark cyan, a miss's colour, and every one
    // went with the misses box ticked (user, 2026-12-04, screenshots in and out of combat).
    // A room display mid-fight: what lies on the floor is dark cyan like a miss, and went
    // with the misses box (user, 2026-12-04: `You notice 2 bone key here.` in Crypt,
    // Sealed Tomb). A long list wraps onto rows of bare names, which stay with it.
    [Fact]
    public void ARoomDisplaysFloorList_ShowsInAFight_ThoughItIsAMissesColour()
    {
        using Harness h = new(Enum.GetValues<CombatLineCategory>());
        h.Engage();

        h.Say("Crypt, Sealed Tomb", Cyan, bold: true);
        h.Say("You notice 2 bone key here.", Cyan);
        h.Say("Also here: large mummy.", Magenta);
        h.Say("Obvious exits: open door north, south", Green);
        h.Say("You notice 3 bone key, copper ring, silver dagger, iron", Cyan);
        h.Say("shield here.", Cyan);
        h.Say("The large mummy lunges at you!", Cyan);

        Assert.Contains("You notice 2 bone key here.", h.Screen());
        Assert.Contains("You notice 3 bone key, copper ring, silver dagger, iron", h.Screen());
        Assert.Contains("shield here.", h.Screen());
        Assert.DoesNotContain("The large mummy lunges at you!", h.Screen());
    }

    [Fact]
    public void TheSpellTable_ShowsInAFight_ThoughItsRowsAreAMissesColour()
    {
        using Harness h = new(Enum.GetValues<CombatLineCategory>());
        h.Engage();

        h.Say("You have the following spells:");
        h.Say("Level Mana Short Spell Name", Magenta);
        h.Say("  1   1    mmis  magic missile", Cyan);
        h.Say("  8   10   stnk  stinking cloud", Cyan);
        h.Say("The orc rogue lunges at you!", Cyan);

        Assert.Contains("  1   1    mmis  magic missile", h.Screen());
        Assert.Contains("  8   10   stnk  stinking cloud", h.Screen());
        Assert.DoesNotContain("The orc rogue lunges at you!", h.Screen());
    }

    [Fact]
    public void UnknownLines_AreHiddenOnlyInAFight_AndOnlyWhenNothingKnowsThem()
    {
        using Harness h = new(CombatLineCategory.Unknown);
        h.Unrecognized = true;
        h.Say("The moss glows before the fight.");
        h.Engage();
        h.Say("The green slime bursts open with a rancid smell.", Green);
        h.Unrecognized = false;
        h.Say("A line something does recognize.");

        Assert.Contains("The moss glows before the fight.", h.Screen());
        Assert.DoesNotContain("The green slime bursts open with a rancid smell.", h.Screen());
        Assert.Contains("A line something does recognize.", h.Screen());
    }

    // A death text the realm's data doesn't carry is unknown until our exp line follows it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnUnknownLine_OurExpLineFollows_IsAKillsDeathText_AndStays(bool expHidden)
    {
        using Harness h = expHidden
            ? new(CombatLineCategory.Unknown, CombatLineCategory.Experience)
            : new(CombatLineCategory.Unknown);
        h.Unrecognized = true;
        h.Engage();
        h.Say("The acid slime dissolves into a puddle of bluish goo.");
        h.Say("You gain 16 experience.");
        h.Say("*Combat Off*");

        string[] expected = expHidden
            ? new[] { "*Combat Engaged*", "The acid slime dissolves into a puddle of bluish goo.", "*Combat Off*" }
            : new[] { "*Combat Engaged*", "The acid slime dissolves into a puddle of bluish goo.", "You gain 16 experience.", "*Combat Off*" };
        Assert.Equal(expected, h.Screen());
        Assert.DoesNotContain("Unknown 1", h.Filter.Summary());
    }

    [Fact]
    public void AnUnknownLine_OurExpLineFollows_IsHiddenByTheDeathMessagesBox()
    {
        using Harness h = new(CombatLineCategory.DeathMessages);
        h.Unrecognized = true;
        h.Engage();
        h.Say("The acid slime dissolves into a puddle of bluish goo.");
        h.Say("You gain 16 experience.");
        h.Say("The wind howls through the trees.");
        h.Say("*Combat Off*");

        Assert.Equal(new[] { "*Combat Engaged*", "You gain 16 experience.", "The wind howls through the trees.", "*Combat Off*" },
            h.Screen());
        Assert.Contains("DeathMessages 1", h.Filter.Summary());
    }

    [Fact]
    public void AnUnknownLine_AnythingElseFollows_IsTakenBack_AndTheRestClosesUp()
    {
        using Harness h = new(CombatLineCategory.Unknown);
        h.Unrecognized = true;
        h.Engage();
        h.Say("The wind howls through the trees.");
        h.Say("");
        h.Say("The cave worm chomps Raine for 9 damage!", Red, true);
        h.Say("After");

        Assert.Equal(new[] { "*Combat Engaged*", "The cave worm chomps Raine for 9 damage!", "After" }, h.Screen());
        Assert.Contains("Unknown 1", h.Filter.Summary());
    }

    [Fact]
    public void AnUnknownLine_TakenBackAtTheBottomOfTheScreen_LeavesNoHistory()
    {
        using Harness h = new(CombatLineCategory.Unknown);
        for (int i = 0; i < 30; i++) h.Say($"Filler {i}");
        h.Unrecognized = true;
        h.Engage();
        int scrolled = h.Feed.Emulator.Screen.Scrollback.Count;

        h.Say("The wind howls through the trees.");
        h.Say("After");

        Assert.Equal(scrolled + 1, h.Feed.Emulator.Screen.Scrollback.Count);
        Assert.DoesNotContain("The wind howls through the trees.", h.Screen());
        Assert.DoesNotContain(h.Feed.Emulator.Screen.Scrollback.Enumerate(),
            r => new string(r.Cells.Select(c => c.Char).ToArray()).Contains("wind howls", StringComparison.Ordinal));
        Assert.Equal("After", h.Screen()[^1]);
    }

    [Fact]
    public void AnUnknownLine_TakenBackFromTheTopRow_LeavesNoHistory()
    {
        using Harness h = new(CombatLineCategory.Unknown);
        h.Unrecognized = true;
        h.Engage();
        h.Feed.Raw("\u001b[2J\u001b[H");
        int scrolled = h.Feed.Emulator.Screen.Scrollback.Count;

        h.Say("The wind howls through the trees.");
        h.Say("After");

        Assert.Equal(scrolled, h.Feed.Emulator.Screen.Scrollback.Count);
        Assert.Equal(new[] { "After" }, h.Screen());
    }

    [Fact]
    public void AHeldLine_TheScreenWasRedrawnUnder_CutsNothingInItsPlace()
    {
        using Harness h = new(CombatLineCategory.Unknown);
        h.Unrecognized = true;
        h.Engage();
        h.Say("The wind howls through the trees.");
        h.Feed.Raw("\u001b[2J\u001b[H");
        h.Filter.ClientIsWriting = true;
        foreach (string notice in new[] { "[one]", "[two]", "[three]" }) h.Say(notice);
        h.Filter.ClientIsWriting = false;
        h.Say("After");

        Assert.Equal(new[] { "[one]", "[two]", "[three]", "After" }, h.Screen());
    }

    [Fact]
    public void ThePrompt_ChatAndTheClientsOwnNotices_AreNeverHidden()
    {
        using Harness h = new(Enum.GetValues<CombatLineCategory>());
        h.Unrecognized = true;
        h.Engage();
        h.Feed.Prompt("[HP=100/MA=50]:");
        h.Feed.Raw("[HP=100/MA=50]:a cave worm\r\n");
        h.Say("Bob gossips: You slash green slime for 12 damage!");
        h.Say("[Round 2 totals]");
        h.Filter.ClientIsWriting = true;
        h.Say("You slash the client's own line for 1 damage!", Red, true);
        h.Filter.ClientIsWriting = false;

        IReadOnlyList<string> screen = h.Screen();
        Assert.Contains("[HP=100/MA=50]:", screen);
        Assert.Contains("[HP=100/MA=50]:a cave worm", screen);
        Assert.Contains("Bob gossips: You slash green slime for 12 damage!", screen);
        Assert.Contains("[Round 2 totals]", screen);
        Assert.Contains("You slash the client's own line for 1 damage!", screen);
    }

    [Fact]
    public void TheNextLine_TakesTheHiddenLinesPlace()
    {
        using Harness h = new(CombatLineCategory.YourHits);
        h.Say("Before");
        h.Engage();
        h.Say("You slash green slime for 12 damage!", Red, true);
        h.Say("After");

        Assert.Equal(new[] { "Before", "*Combat Engaged*", "After" }, h.Screen());
    }

    [Fact]
    public void ALineThatWrapped_IsHiddenWhole()
    {
        using Harness h = new(CombatLineCategory.YourHits);
        h.Say("Before");
        h.Engage();
        string longLine = "You " + new string('x', 90) + " slash green slime for 12 damage!";
        h.Say(longLine, Red, true);
        h.Say("After");

        Assert.Equal(new[] { "Before", "*Combat Engaged*", "After" }, h.Screen());
    }

    [Fact]
    public void AHiddenLine_AtTheBottomOfTheScreen_ScrollsNothingAndLeavesNoHistory()
    {
        using Harness h = new(CombatLineCategory.YourHits);
        for (int i = 0; i < 30; i++) h.Say($"Filler {i}");
        h.Engage();
        int scrolled = h.Feed.Emulator.Screen.Scrollback.Count;

        for (int i = 0; i < 5; i++) h.Say("You slash green slime for 12 damage!", Red, true);

        Assert.Equal(scrolled, h.Feed.Emulator.Screen.Scrollback.Count);
        Assert.DoesNotContain("You slash green slime for 12 damage!", h.Screen());
        Assert.Contains("*Combat Engaged*", h.Screen());
    }

    [Fact]
    public void ARowPaintedByCursorMoves_StaysAndDoesntPassItsAnswerOn()
    {
        using Harness h = new(CombatLineCategory.YourHits);
        h.Engage();
        h.Feed.Raw("\u001b[10;1HYou slash the painted card for 12 damage!\u001b[12;1H");
        // Chat never reaches the filter, so only a stale answer could hide it.
        h.Feed.Raw("Bob gossips: next row\r\n");

        Assert.Contains("You slash the painted card for 12 damage!", h.Screen());
        Assert.Contains("Bob gossips: next row", h.Screen());
    }

    // A kept area ranking is compared by a hash of the settings it was made with, and
    // hiding a line changes nothing a simulation does.
    [Fact]
    public void TickingABox_DoesNotMarkKeptRankingsAsOutOfDate()
    {
        CombatSettings ticked = new() { HiddenCombatLines = new() { CombatLineCategory.YourHits } };

        Assert.Equal(Game.Simulation.RankingCharacter.HashOf(new CombatSettings()),
            Game.Simulation.RankingCharacter.HashOf(ticked));
    }

    [Fact]
    public void TheSummary_NamesWhatIsHiddenAndHowMany()
    {
        using Harness none = new();
        Assert.Equal("Every combat line is shown.", none.Filter.Summary());
        using Harness h = new(CombatLineCategory.YourHits);
        h.Engage();
        h.Say("You slash green slime for 12 damage!", Red, true);

        string summary = h.Filter.Summary();
        Assert.Contains("YourHits", summary);
        Assert.Contains("YourHits 1", summary);
    }
}
