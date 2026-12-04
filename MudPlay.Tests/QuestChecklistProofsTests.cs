using System;
using System.Collections.Generic;
using System.Linq;
using MudPlay.ViewModels.CharacterWorkshop;
using Xunit;

namespace MudPlay.Tests;

// Which lines of a quest's checklist the game's own state proves done: the flag for a
// step, the pack for a fetch that moves no flag, and for a written guide the drafted
// step each line names. A tick has to come as the quest moves on from a line, and never
// on a line that is still to do.
public sealed class QuestChecklistProofsTests
{
    private static QuestDraftLine Step(int order, string line, params (int Item, string Name, int Count)[] needs) =>
        new(order, "[] " + line) { Needs = needs };

    private static QuestDraftLine Fetch(int order, string line, (int Item, string Name, int Count)[] brings, params int[] takes) =>
        new(order, "[] " + line) { Fetches = brings, Takes = takes };

    private static Func<int, int> Pack(params (int Item, int Count)[] held) =>
        item => held.Where(h => h.Item == item).Sum(h => h.Count);

    // The flag value each checkbox line is first proven at with no pack to go by (null: never).
    private static int?[] ProvenAt(QuestChecklistProofs proofs) => Enumerable.Range(0, proofs.Count)
        .Select(i => Enumerable.Range(1, 40).Select(v => (int?)v).FirstOrDefault(v => proofs.Proven(v!.Value, null).Contains(i)))
        .ToArray();

    private const int Head = 621, Box = 622;

    private const string EvilOneGuide = """
        ---Evil Quest is a little different from neutral or good.
        [](1/392) (SEEDY) `ask nasty-looking man gold` (requires 1 plat)
        [](2/2577) `ask balthazar accept`
        [](2/2518) kill commander markus (severed head of markus and locked wooden box)
        [](2/2577) `ask balthazar reward`
        """;

    private static readonly QuestDraftLine[] EvilOneDraft =
    {
        Step(1, "(1/392) `ask nasty-looking man gold`"),
        Step(2, "(2/2577) `ask balthazar accept`"),
        Fetch(3, "(2/2518) kill Commander Markus (severed head of Markus, locked wooden box)",
            new[] { (Head, "severed head of Markus", 1), (Box, "locked wooden box", 1) }),
        Step(3, "(2/2577) (severed head of Markus, locked wooden box required) `ask balthazar reward`",
            (Head, "severed head of Markus", 1), (Box, "locked wooden box", 1)),
    };

    // The shipped guide of Anomaly's Evil 1st Alignment Quest over that quest's own draft:
    // with the flag at 2 the card showed no tick at all, since a written checklist took
    // none from a flag read. A line is done when the flag reaches the step it names; the
    // header is no checkbox.
    [Fact]
    public void AWrittenLine_IsDoneWhenTheFlagReachesTheDraftedStepItNames()
    {
        QuestChecklistProofs proofs = QuestChecklistProofs.OfWritten(EvilOneGuide, EvilOneDraft);

        Assert.Equal(new int?[] { 1, 2, 3, 3 }, ProvenAt(proofs));
        Assert.Equal(new[] { 0, 1 }, proofs.Proven(2, null).Order());
    }

    // An item the data names with nothing matches no line of a written guide; it used to
    // send the name search off the end of the line and crash the Quest Status rebuild.
    [Fact]
    public void AFetchOfAnItemWithNoName_MatchesNothing_AndDoesNotThrow()
    {
        QuestChecklistProofs proofs = QuestChecklistProofs.OfWritten("[] Speak to the guard",
            new[] { Fetch(1, "kill guard", new[] { (900, "", 1) }) });

        Assert.Empty(proofs.Proven(1, Pack()));
    }

    // The kill moves no flag: with the head in the pack and the run walking back, its line
    // stayed unticked until the reward. A run moves on from a fetch when the pack holds
    // what it brings, and skips one whose items are already held, so the line is done
    // while they are (user, 2026-12-02), on the written guide and on the draft alike.
    [Fact]
    public void AFetchLine_IsDoneWhileThePackHoldsAllItBrings()
    {
        QuestChecklistProofs written = QuestChecklistProofs.OfWritten(EvilOneGuide, EvilOneDraft);
        QuestChecklistProofs draft = QuestChecklistProofs.OfDraft(EvilOneDraft);

        foreach (QuestChecklistProofs proofs in new[] { written, draft })
        {
            Assert.Equal(new[] { 0, 1 }, proofs.Proven(2, Pack()).Order());
            Assert.Equal(new[] { 0, 1 }, proofs.Proven(2, Pack((Head, 1))).Order());          // the box is still to come
            Assert.Equal(new[] { 0, 1, 2 }, proofs.Proven(2, Pack((Head, 1), (Box, 1))).Order());
            Assert.Equal(new[] { 0, 2 }, proofs.Proven(1, Pack((Head, 1), (Box, 1))).Order());  // held before Balthazar is asked
            Assert.Equal(new[] { 0, 1, 2, 3 }, proofs.Proven(3, Pack()).Order());              // handed in: the flag says so
        }
    }

    // Guides name an NPC as a player types it. The keyword an ask ends in has to be the
    // draft's; a line that names no step waits for the next that does; a helper asked
    // again, a monster's name inside another word and the line after the last step named
    // are never proven by the flag.
    [Fact]
    public void ShortenedCommands_LinesThatNameNothing_AndTheGuidesOwnOrder()
    {
        const string guide = """
            [](1/315) `ask hooded quest`
            [](1/2327) `ask jorah transport`
            [](1/160) `ask grey code word`
            [](3/641) obtain eye of the beholder
            [](1/160) `ask grey eye`
            [](1/2327) `ask jorah transport`
            [](2/2566) `ask witchunter draka`
            [](17/785) kill Champion of Blood/Greater Hellion
            [](2/2566) `ask witchunter draka`
            [](9/9) kill the sorcerer
            [](2/2577) `ask balthazar knowledge` or `ask balthazar reconcile`
            """;

        QuestChecklistProofs proofs = QuestChecklistProofs.OfWritten(guide, new[]
        {
            Step(1, "`ask hooded traveller quest`"),
            Step(2, "`ask jorah transport`"),             // a step once, a ride every time after
            Step(3, "`ask the grey lord code`"),
            Fetch(4, "kill beholder (eye of the beholder)", new[] { (778, "eye of the beholder", 1) }),
            Step(4, "(eye of the beholder required) `ask the grey lord eye`", (778, "eye of the beholder", 1)),
            Step(5, "`ask huge dwarven witchunter Draka`"),
            Step(6, "kill greater hellion"),
            Step(7, "`ask huge dwarven witchunter Draka`"),
            Step(8, "`ask enigma lord balthazar`"),       // another NPC's keyword, not Balthazar's line
            Step(9, "kill orc"),                          // not the sorcerer
        });

        Assert.Equal(new int?[] { 1, 2, 3, 4, 4, 5, 5, 6, 7, null, null }, ProvenAt(proofs));
    }

    // "collect 10 elf-heads" names no command and no kill, only what the hand-in takes:
    // ten of them, and the pack has to hold all ten. The line above it names nothing, so
    // it is preparation for the heads and done when they are.
    [Fact]
    public void ALineThatNamesAnItem_IsItsFetch_DoneAtTheCountTheHandInTakes()
    {
        const string guide = """
            [](3/348) Outlaw through Fiend Backdoor
            [](3/497) collect 10 elf-heads
            [](3/543) collect head of the woodelf lord
            [](2/2577) `ask balthazar return`
            """;
        const int ElfHead = 776, LordsHead = 777;
        QuestChecklistProofs proofs = QuestChecklistProofs.OfWritten(guide, new[]
        {
            Fetch(4, "kill woodelf lord (head of the woodelf lord)", new[] { (LordsHead, "head of the woodelf lord", 1) }),
            Step(4, "(elf-head, head of the woodelf lord required) `ask balthazar return`",
                (ElfHead, "elf-head", 10), (LordsHead, "head of the woodelf lord", 1)),
        });

        Assert.Empty(proofs.Proven(3, Pack((ElfHead, 9))));
        Assert.Equal(new[] { 2 }, proofs.Proven(3, Pack((ElfHead, 9), (LordsHead, 1))).Order());
        Assert.Equal(new[] { 0, 1 }, proofs.Proven(3, Pack((ElfHead, 10))).Order());
        Assert.Equal(new[] { 0, 1, 2 }, proofs.Proven(3, Pack((ElfHead, 10), (LordsHead, 1))).Order());
        Assert.Equal(new[] { 0, 1, 2, 3 }, proofs.Proven(4, Pack()).Order());
    }

    // "obtain dwarven ale" is written where a player buys it, long before the step that
    // asks for it. However the guide names the fetch, by the item or by `buy dwarven ale`,
    // it is done while the ale is held, holds no later line back, and the line above it
    // doesn't wait for the ale's step. A line the guide words its own way may be a step:
    // the pack doesn't tick it while a step before its neighbour's is still to do.
    [Fact]
    public void AFetchWrittenAhead_HoldsNoLineBack_AndThePackTicksNoLineBeforeItsTurn()
    {
        const int Ale = 900;
        QuestDraftLine[] draft =
        {
            Step(1, "`ask nekojin elder traders`"),
            Step(2, "`ask master trader tolgard return`"),
            Fetch(3, "(6/1332) `buy dwarven ale` (get dwarven ale)", new[] { (Ale, "dwarven ale", 1) }),
            Step(3, "(dwarven ale required) `ask withered old man ale`", (Ale, "dwarven ale", 1)),
        };

        foreach (string ale in new[] { "obtain dwarven ale (10 gold, 1 per character)", "`buy dwarven ale`" })
        {
            QuestChecklistProofs proofs = QuestChecklistProofs.OfWritten($"""
                [](12/59) `ask elder traders`
                [](12/1173) settle with the guards
                [](6/1332) {ale}
                [](12/1191) `ask trader return`
                [](12/1182) pay the toll
                [](12/1182) `ask withered ale`
                """, draft);

            Assert.Equal(new int?[] { 1, 2, 3, 2, 3, 3 }, ProvenAt(proofs));
            Assert.Equal(new[] { 0, 2 }, proofs.Proven(1, Pack((Ale, 1))).Order());          // bought at once: its own line only
            Assert.Equal(new[] { 0, 1, 2, 3 }, proofs.Proven(2, Pack((Ale, 1))).Order());    // the trader answered; the toll waits
        }
    }

    // The data words a step several ways (`cut mushrooms` and `harvest mushrooms` set the
    // same value; an NPC answers `ingredient` and `ingredients` alike) and the draft shows
    // one. A guide written with another names the same step: Evil 3's guide says `harvest
    // mushrooms`, `ask duergar lord ingredients` and `poison pot`.
    [Fact]
    public void AGuideUsingAnotherWordingTheDataLists_NamesTheSameStep()
    {
        const string guide = """
            [](6/1102) `harvest mushrooms`
            [](6/2649) `ask duergar lord ingredients`
            [](6/1397) `poison pot`
            """;
        QuestChecklistProofs proofs = QuestChecklistProofs.OfWritten(guide, new[]
        {
            Step(7, "(6/1102) `cut mushrooms`") with { Commands = new[] { "cut mushrooms", "harvest mushroom", "harvest mushrooms" } },
            Step(8, "`ask duergar lord ingredient`") with { Commands = new[] { "ask duergar lord ingredient", "ask duergar lord ingredients" } },
            Step(10, "(6/1397) `poison food`") with { Commands = new[] { "poison food", "poison pot" } },
        });

        Assert.Equal(new int?[] { 7, 8, 10 }, ProvenAt(proofs));
    }

    // An item handed over for the next fetch is gone from the pack, and its fetch is no
    // less done. A flag read at 0 proves no step, but what is fetched can be seen. A fetch
    // whose count isn't known (0: fifty orc-heads for a token, by a trade that doesn't say
    // so) is shown done by the trade alone, never by one orc-head.
    [Fact]
    public void AFetchTradedOnForTheNext_StaysDone_AndAReadOfZeroProvesOnlyWhatThePackShows()
    {
        const int Ore = 10, Blade = 11;
        QuestChecklistProofs proofs = QuestChecklistProofs.OfDraft(new[]
        {
            Fetch(1, "kill ore golem (iron ore)", new[] { (Ore, "iron ore", 1) }),
            Fetch(1, "`ask smith forge` (get keen blade)", new[] { (Blade, "keen blade", 1) }, Ore),
            Step(1, "(keen blade required) `ask king return`", (Blade, "keen blade", 1)),
        });

        Assert.Empty(proofs.Proven(0, Pack()));
        Assert.Equal(new[] { 0 }, proofs.Proven(0, Pack((Ore, 1))).Order());
        Assert.Equal(new[] { 0, 1 }, proofs.Proven(0, Pack((Blade, 1))).Order());
        Assert.Empty(proofs.Proven(0, null));
        Assert.Equal(new[] { 0, 1, 2 }, proofs.Proven(1, null).Order());

        const int OrcHead = 20, Token = 21;
        QuestChecklistProofs uncounted = QuestChecklistProofs.OfDraft(new[]
        {
            Fetch(1, "kill orc captain (orc-head)", new[] { (OrcHead, "orc-head", 0) }),
            Fetch(1, "`ask aldreth heads` (get quest token)", new[] { (Token, "quest token", 1) }, OrcHead),
            Step(1, "(quest token required) `ask aldreth return`", (Token, "quest token", 1)),
        });

        Assert.Empty(uncounted.Proven(0, Pack((OrcHead, 49))));
        Assert.Equal(new[] { 0, 1 }, uncounted.Proven(0, Pack((Token, 1))).Order());
    }
}
