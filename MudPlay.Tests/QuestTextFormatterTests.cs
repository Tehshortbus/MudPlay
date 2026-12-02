using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MudPlay.Game.Map;
using MudPlay.Game.Quests;
using MudPlay.Services;
using MudPlay.ViewModels.CharacterWorkshop;
using Xunit;

namespace MudPlay.Tests;

// QuestTextFormatter's data-independent logic: the multi-part band
// title ("Good 1" from the GoodQuest flag), the checkbox-markdown parser that
// classifies a step line as a tickable checkbox or a plain context label, and the
// (map/room) coordinate splitter that isolates clickable walk-to links from
// surrounding prose. The cache-dependent QuestTextFormatter.StepLines is covered by
// QuestItemGatheringTests and QuestTickMigrationTests; here we pin the pure string
// behaviour.
public sealed class QuestTextFormatterTests
{
    [Fact]
    public void FallbackTitle_MultiPartBand_DropsQuestSuffixAndAppendsOrdinal()
    {
        // Flag 126 → "GoodQuest"; band 1 → "Good 1".
        var q = new CrawledQuest(126, 10, 10, Array.Empty<QuestBonus>(), Array.Empty<int>(), BandOrdinal: 1);
        Assert.Equal("Good 1", QuestTextFormatter.FallbackTitle(q));
    }

    [Fact]
    public void FallbackTitle_SinglePart_UsesFlagNameVerbatim()
    {
        var q = new CrawledQuest(126, 0, 0, Array.Empty<QuestBonus>(), Array.Empty<int>());
        Assert.Equal("GoodQuest", QuestTextFormatter.FallbackTitle(q));
    }

    [Theory]
    [InlineData("[] do thing", true, "do thing")]
    [InlineData("[ ] do thing", true, "do thing")]
    [InlineData("[x] done thing", true, "done thing")]
    [InlineData("[X] done thing", true, "done thing")]
    [InlineData("plain label line", false, "plain label line")]
    public void ParseStepLines_ClassifiesCheckboxVsLabel(string line, bool checkable, string text)
    {
        (bool Checkable, string Text) row = Assert.Single(QuestTextFormatter.ParseStepLines(line));
        Assert.Equal(checkable, row.Checkable);
        Assert.Equal(text, row.Text);
    }

    [Fact]
    public void ParseStepLines_SkipsBlankLines()
    {
        var rows = QuestTextFormatter.ParseStepLines("[] a\n\n   \n[] b").ToList();
        Assert.Equal(2, rows.Count);
        Assert.Equal("a", rows[0].Text);
        Assert.Equal("b", rows[1].Text);
    }

    [Fact]
    public void SplitStepLinks_IsolatesCoordinateAsLinkBetweenProseRuns()
    {
        var segs = QuestTextFormatter.SplitStepLinks("sit throne @ (5/297) receive crown").ToList();
        Assert.Equal(3, segs.Count);
        Assert.Equal(("sit throne @ ", (RoomKey?)null, (string?)null), segs[0]);
        Assert.Equal(("(5/297)", (RoomKey?)new RoomKey(5, 297), (string?)null), segs[1]);
        Assert.Equal((" receive crown", (RoomKey?)null, (string?)null), segs[2]);
    }

    [Fact]
    public void SplitStepLinks_LeadingCoordinateEmitsNoEmptyProseRun()
    {
        var segs = QuestTextFormatter.SplitStepLinks("(1/3) go north").ToList();
        Assert.Equal(2, segs.Count);
        Assert.Equal(("(1/3)", (RoomKey?)new RoomKey(1, 3), (string?)null), segs[0]);
        Assert.Equal((" go north", (RoomKey?)null, (string?)null), segs[1]);
    }

    [Fact]
    public void SplitStepLinks_MultipleCoordinates_EachBecomesItsOwnLink()
    {
        var segs = QuestTextFormatter.SplitStepLinks("(1/2) then (3/4)").ToList();
        Assert.Equal(new RoomKey?[] { new RoomKey(1, 2), null, new RoomKey(3, 4) },
                     segs.Select(s => s.Room).ToArray());
    }

    [Fact]
    public void SplitStepLinks_NoToken_ReturnsSinglePlainRun()
    {
        var seg = Assert.Single(QuestTextFormatter.SplitStepLinks("just plain prose"));
        Assert.Equal(("just plain prose", (RoomKey?)null, (string?)null), seg);
    }

    [Fact]
    public void SplitStepLinks_OverRangeCoordinate_StaysFoldedInProse()
    {
        // A number too large for int isn't a real room — it must not become a link,
        // and the whole token stays in the prose run.
        var seg = Assert.Single(QuestTextFormatter.SplitStepLinks("go (99999999999/3)"));
        Assert.Null(seg.Room);
        Assert.Equal("go (99999999999/3)", seg.Text);
    }

    [Fact]
    public void SplitStepLinks_EmptyInput_ReturnsNoSegments()
    {
        Assert.Empty(QuestTextFormatter.SplitStepLinks(string.Empty));
    }

    // ----- single-quoted command tokens -----

    [Fact]
    public void SplitStepLinks_IsolatesSingleQuotedCommand_UnquotesTheCommand()
    {
        var segs = QuestTextFormatter.SplitStepLinks("then 'ask jorah transport' and wait").ToList();
        Assert.Equal(3, segs.Count);
        Assert.Equal(("then ", (RoomKey?)null, (string?)null), segs[0]);
        // The shown text keeps the quotes; the Command carries the unquoted verb.
        Assert.Equal(("'ask jorah transport'", (RoomKey?)null, (string?)"ask jorah transport"), segs[1]);
        Assert.Equal((" and wait", (RoomKey?)null, (string?)null), segs[2]);
    }

    [Fact]
    public void SplitStepLinks_ProseApostrophes_AreNotTreatedAsCommand()
    {
        // Apostrophes sitting between letters (don't, they're) must not open a bogus
        // quoted run — the whole line stays one plain segment.
        var seg = Assert.Single(
            QuestTextFormatter.SplitStepLinks("don't bother buffing, they're stripped"));
        Assert.Null(seg.Command);
        Assert.Null(seg.Room);
        Assert.Equal("don't bother buffing, they're stripped", seg.Text);
    }

    [Fact]
    public void SplitStepLinks_MixedRoomAndCommand_BothBecomeLinks()
    {
        var segs = QuestTextFormatter.SplitStepLinks("(2/2566) 'touch ruby'").ToList();
        Assert.Equal(3, segs.Count);
        Assert.Equal(new RoomKey(2, 2566), segs[0].Room);
        Assert.Null(segs[0].Command);
        Assert.Equal("touch ruby", segs[2].Command);
        Assert.Null(segs[2].Room);
    }

    [Fact]
    public void SplitStepLinks_EmptyQuote_StaysFoldedInProse()
    {
        // '' carries no command — leave it in the prose run, no dead link.
        var seg = Assert.Single(QuestTextFormatter.SplitStepLinks("nothing here ''"));
        Assert.Null(seg.Command);
        Assert.Equal("nothing here ''", seg.Text);
    }

    // ----- the other ways guides mark a command ------------------------------
    //
    // Report paradigm-20261011-230844: the drafted steps write `ask renfry hands` in
    // backticks and pasted write-ups use "…" / “…”, and none of those were links.

    [Fact]
    public void SplitStepLinks_BacktickCommand_IsALink_ApostrophesAndAll()
    {
        var segs = QuestTextFormatter.SplitStepLinks("(14/247) `ask renfry hands` (turn in X)").ToList();
        Assert.Equal(new RoomKey(14, 247), segs[0].Room);
        Assert.Equal(("`ask renfry hands`", (RoomKey?)null, (string?)"ask renfry hands"), segs[2]);
        Assert.Equal(" (turn in X)", segs[3].Text);

        Assert.Equal("ask spirit of draka's ghost",
            QuestTextFormatter.SplitStepLinks("`ask spirit of draka's ghost`").Single().Command);
    }

    [Theory]
    [InlineData("Talk with him and say “ask Demon Imp return”, and he will", "ask Demon Imp return")]
    [InlineData("you can \"ask Demon Imp back\" and you will be teleported", "ask Demon Imp back")]
    [InlineData("Travel W and “say nightfall” to see a flash of light.", "say nightfall")]
    public void SplitStepLinks_DoubleQuotedCommand_IsALink(string line, string command)
    {
        Assert.Equal(command, Assert.Single(QuestTextFormatter.SplitStepLinks(line), s => s.Command is not null).Command);
    }

    [Theory]
    [InlineData("Equip and \"use\" the Multicoloured Staff.")]
    [InlineData("This part is to finish \"Rune-ing\" your character")]
    [InlineData("He says \"This is not what I want.\" and walks off")]
    public void SplitStepLinks_DoubleQuotedWordOrSentence_StaysProse(string line)
    {
        Assert.Null(Assert.Single(QuestTextFormatter.SplitStepLinks(line)).Command);
    }

    [Fact]
    public void SeedGuides_MarkEveryAskWithBackticks()
    {
        // The shipped guides use the one mark: no ask is left in single or double quotes.
        string dir = Path.Combine(Path.GetTempPath(), "mudplay-questseed-" + Path.GetRandomFileName());
        try
        {
            AppPaths.ExtractEmbeddedSeeds(dir);
            using JsonDocument seed = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "QuestDefs.seed.json")));
            int commands = 0;
            foreach (JsonElement quest in seed.RootElement.EnumerateArray())
            {
                string steps = quest.GetProperty("Steps").GetString() ?? string.Empty;
                foreach (string line in steps.Split('\n'))
                    foreach (var seg in QuestTextFormatter.SplitStepLinks(line))
                        if (seg.Command is not null)
                        {
                            Assert.StartsWith("`", seg.Text, StringComparison.Ordinal);
                            commands++;
                        }
            }
            Assert.True(commands > 100);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* temp cleanup */ }
        }
    }

    // ----- Step: seed-style auto-draft rendering -----------------------------
    //
    // Step resolves item / monster names off the cache; with no active set those
    // lookups fall back to "#id" / "monster #id", which is enough to pin the
    // seed-style shape (room-link-first, backtick command, kill/obtain narration,
    // trailing item note) without loading a real game-data set.
    private static readonly GameDataCache NoSet = new(Path.GetTempPath());

    private static QuestStep MakeStep(int order, string? command, string? location,
        int[]? required = null, int[]? turnIn = null, int[]? granted = null) =>
        new(order, command, location,
            required ?? Array.Empty<int>(), turnIn ?? Array.Empty<int>(), granted ?? Array.Empty<int>());

    [Fact]
    public void Step_CommandWithRoom_RendersRoomLinkThenBacktickCommand()
    {
        Assert.Equal("(9/1259) `ask old man phoenix`",
            QuestTextFormatter.StepOrNull(NoSet, MakeStep(1, "ask old man phoenix", "Room 9/1259")));
    }

    // A set where monster 39 dies into spell 610, which ends by casting 611 — the spell a
    // kill step's textblock is called from. Monster 40 is an NPC with nothing of the kind.
    private static GameDataCache KillSet()
    {
        string root = Path.Combine(Path.GetTempPath(), "mudplay-questtext-tests-" + Path.GetRandomFileName());
        string dir = Path.Combine(root, "alpha");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "Monsters.json"), """
            [
              { "Number": 39, "Name": "queen ant", "DeathSpell": 610 },
              { "Number": 40, "Name": "old hermit", "DeathSpell": 0 }
            ]
            """);
        File.WriteAllText(Path.Combine(dir, "Spells.json"), """
            [
              { "Number": 610, "Name": "ant queen temp", "Targets": 12, "Abil-0": 151, "AbilVal-0": 611 },
              { "Number": 611, "Name": "ant queen text", "Targets": 1, "Abil-0": 148, "AbilVal-0": 1444 }
            ]
            """);
        GameDataCache cache = new(root);
        cache.SwitchSet("alpha");
        return cache;
    }

    private static IReadOnlyDictionary<int, IReadOnlyList<RoomKey>> Placement(int monster, params RoomKey[] keys) =>
        new Dictionary<int, IReadOnlyList<RoomKey>> { [monster] = keys };

    [Fact]
    public void Step_ScriptOffAMonstersDeathSpell_NarratesKillWithDrop()
    {
        // No placement map → the kill narrates room-less.
        Assert.Equal("kill queen ant (get #100)",
            QuestTextFormatter.StepOrNull(KillSet(), MakeStep(2, null, "Spell #611", granted: new[] { 100 })));
    }

    [Fact]
    public void Step_KillStep_PrependsMonsterPlacementRoomLink()
    {
        // The room link comes from where the quest places the monster whose death runs
        // the step, resolved into the threaded-in placement map.
        Assert.Equal("(9/717) kill queen ant (get #100)",
            QuestTextFormatter.StepOrNull(KillSet(), MakeStep(2, null, "Spell #611", granted: new[] { 100 }),
                Placement(39, new RoomKey(9, 717))));
    }

    [Fact]
    public void Step_KillStep_MultiplePlacements_ListEveryRoomAsItsOwnLink()
    {
        Assert.Equal("(1/2) (3/4) kill queen ant",
            QuestTextFormatter.StepOrNull(KillSet(), MakeStep(2, null, "Spell #611"),
                Placement(39, new RoomKey(1, 2), new RoomKey(3, 4))));
    }

    [Fact]
    public void Step_KillStep_UnplacedMonster_StaysRoomless()
    {
        // Monster absent from the map (nothing places it) → no dead link, the kill
        // narration stands alone.
        Assert.Equal("kill queen ant",
            QuestTextFormatter.StepOrNull(KillSet(), MakeStep(2, null, "Spell #611"),
                Placement(99, new RoomKey(1, 2))));
    }

    [Fact]
    public void Step_KillStep_TwoRecordsOfOneMonster_NamesItOnceWithEachPlacedRoomOnce()
    {
        // Two spells off two records of the same boss run the step; the first has no
        // placement, the second stands in two rooms, one of them shared with a third record.
        string root = Path.Combine(Path.GetTempPath(), "mudplay-questtext-tests-" + Path.GetRandomFileName());
        string dir = Path.Combine(root, "alpha");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "Monsters.json"), """
            [
              { "Number": 2203, "Name": "dark phoenix", "DeathSpell": 5272 },
              { "Number": 700, "Name": "dark phoenix", "DeathSpell": 871 },
              { "Number": 701, "Name": "dark phoenix", "DeathSpell": 871 }
            ]
            """);
        File.WriteAllText(Path.Combine(dir, "Spells.json"), """
            [
              { "Number": 5272, "Name": "phoenix text a", "Targets": 1 },
              { "Number": 871, "Name": "phoenix text b", "Targets": 1 }
            ]
            """);
        GameDataCache set = new(root);
        set.SwitchSet("alpha");
        QuestStep first = MakeStep(18, null, "Spell #5272");
        QuestStep second = MakeStep(18, null, "Spell #871");
        var placement = new Dictionary<int, IReadOnlyList<RoomKey>>
        {
            [700] = new[] { new RoomKey(16, 2160), new RoomKey(16, 2161) },
            [701] = new[] { new RoomKey(16, 2160) },
        };

        Assert.Equal("(16/2160) (16/2161) kill dark phoenix",
            QuestTextFormatter.StepOrNull(set, first, placement, sameStep: new[] { first, second }));
        // On its own the unplaced record still narrates, room-less.
        Assert.Equal("kill dark phoenix", QuestTextFormatter.StepOrNull(set, first, placement));
    }

    [Fact]
    public void Step_SpellThatIsNoMonstersDeath_IsNotAKill()
    {
        Assert.Equal("obtain #100",
            QuestTextFormatter.StepOrNull(KillSet(), MakeStep(2, null, "Spell #999", granted: new[] { 100 })));
    }

    [Fact]
    public void Step_CommandlessStepOffAnNpc_IsNotAKill()
    {
        // A script that hangs off a monster with no command and no kill hook (QuestStep.
        // KillHooks) is that NPC's dialogue (a keyword it shows by itself), not its death:
        // nothing to kill and no room to walk to.
        GameDataCache set = KillSet();
        Assert.Equal("obtain #100",
            QuestTextFormatter.StepOrNull(set, MakeStep(2, null, "Monster #40", granted: new[] { 100 }),
                Placement(40, new RoomKey(2, 340))));
        Assert.Null(QuestTextFormatter.StepOrNull(set, MakeStep(2, null, "Monster #40"),
            Placement(40, new RoomKey(2, 340))));
    }

    [Fact]
    public void Step_KillHook_NarratesKillAtTheMonstersRoom_EvenWhenItHandsNothingOver()
    {
        GameDataCache set = KillSet();
        IReadOnlyDictionary<int, IReadOnlyList<RoomKey>> placement = Placement(40, new RoomKey(2, 340));

        Assert.Equal("(2/340) kill old hermit (get #100)",
            QuestTextFormatter.StepOrNull(set,
                MakeStep(2, null, "Monster #40", granted: new[] { 100 }) with { KillHooks = new[] { 40 } }, placement));
        Assert.Equal("(2/340) kill old hermit",
            QuestTextFormatter.StepOrNull(set, MakeStep(2, null, "Monster #40") with { KillHooks = new[] { 40 } }, placement));
    }

    [Fact]
    public void Step_KillStep_LinksOnlyTheFirstTwelveRoomsOfAMonster()
    {
        // A pack that roams a region stands in hundreds of rooms; one line links a dozen.
        RoomKey[] rooms = Enumerable.Range(1, 30).Select(n => new RoomKey(4, n)).ToArray();

        Assert.Equal(
            string.Join(" ", rooms.Take(12).Select(r => $"({r.Map}/{r.Room})")) + " kill queen ant",
            QuestTextFormatter.StepOrNull(KillSet(), MakeStep(2, null, "Spell #611"), Placement(39, rooms)));
    }

    [Fact]
    public void Step_CommandlessGrant_NarratesObtain()
    {
        Assert.Equal("obtain #100",
            QuestTextFormatter.StepOrNull(NoSet, MakeStep(3, null, "Textblock #5", granted: new[] { 100 })));
    }

    [Fact]
    public void Step_AskStep_MonsterCommand_RendersNpcRoomThenBacktickCommand()
    {
        // QuestStepGraph re-anchors a dialogue step on its NPC (Location "Monster #N")
        // and fills in the ask command — the room link comes from that NPC's placement,
        // even though the step carries a command (unlike a kill step).
        Assert.Equal("(2/340) `ask archmage valduin crystal`",
            QuestTextFormatter.StepOrNull(NoSet,
                MakeStep(2, "ask archmage valduin crystal", "Monster #1266"),
                Placement(1266, new RoomKey(2, 340))));
    }

    [Fact]
    public void Step_RequiredItemAlsoTurnedIn_ListedOnce()
    {
        // A step that checks the same item it takes (checkitem + takeitem of one id)
        // names it once.
        Assert.Equal("(2/340) (#100 required) `ask valduin crystal`",
            QuestTextFormatter.StepOrNull(NoSet,
                MakeStep(2, "ask valduin crystal", "Room 2/340",
                    required: new[] { 100 }, turnIn: new[] { 100 })));
    }

    [Fact]
    public void Step_TakenAndCheckedItems_AreBothRequired()
    {
        Assert.Equal("(2/340) (#100, #200 required) `ask x`",
            QuestTextFormatter.StepOrNull(NoSet,
                MakeStep(2, "ask x", "Room 2/340",
                    required: new[] { 200 }, turnIn: new[] { 100 })));
    }

    [Fact]
    public void Step_HandInWithNothingElseToDo_ReadsTurnIn()
    {
        Assert.Equal("(6/3109) turn in #100, #200",
            QuestTextFormatter.StepOrNull(NoSet, MakeStep(10, null, "Room 6/3109", turnIn: new[] { 100, 200 })));
    }

    [Fact]
    public void Step_MultiRoomLocation_ListsEveryRoomAsItsOwnLink()
    {
        Assert.Equal("(5/294) (16/368) (1/527)",
            QuestTextFormatter.StepOrNull(NoSet, MakeStep(1, null, "Room 5/294, Room 16/368, Room 1/527")));
    }

    [Fact]
    public void Step_NeededItem_GoesAheadOfTheCommand_AsTheGuidesWriteIt()
    {
        // The seed guide's "[](6/1357) (Gleaming Shard required) `ask martok forge`".
        Assert.Equal("(6/1357) (#100 required) `ask martok forge`",
            QuestTextFormatter.StepOrNull(NoSet, MakeStep(4, "ask martok forge", "Room 6/1357", required: new[] { 100 })));
        Assert.Equal("(1/1333) (#100 required) `ask annora head`",
            QuestTextFormatter.StepOrNull(NoSet, MakeStep(5, "ask annora head", "Room 1/1333", turnIn: new[] { 100 })));
    }

    [Fact]
    public void Step_CommandGrant_TrailsAsGetNote()
    {
        Assert.Equal("(9/1259) `ask smith key` (get #100)",
            QuestTextFormatter.StepOrNull(NoSet, MakeStep(6, "ask smith key", "Room 9/1259", granted: new[] { 100 })));
    }

    [Fact]
    public void StepOrNull_NonActionableStep_ReturnsNull()
    {
        // A pure flag-advance (Called-From another textblock, no room / command /
        // kill / item) carries nothing to do — StepOrNull reports that with null so
        // the auto-draft can drop it instead of listing an opaque "Step N".
        Assert.Null(QuestTextFormatter.StepOrNull(NoSet, MakeStep(31, null, "Textblock #5")));
    }

    [Fact]
    public void StepOrNull_ActionableStep_ReturnsBody()
    {
        Assert.Equal("(9/1259) `ask old man phoenix`",
            QuestTextFormatter.StepOrNull(NoSet, MakeStep(1, "ask old man phoenix", "Room 9/1259")));
    }
    // A drafted step's item notes become chips on the step card: what it needs on hand,
    // what it hands over and the chest an item comes out of; any other note stays prose.
    [Fact]
    public void SplitItemNotes_PicksOutWhatAStepNeedsAndGives()
    {
        Assert.Equal(
            [("gleaming shard", QuestStepLinkKind.Needs), ("(sold at Dwarven Tavern)", QuestStepLinkKind.None),
             ("gleaming dagger", QuestStepLinkKind.Gets)],
            QuestTextFormatter.SplitItemNotes("(gleaming shard required) (sold at Dwarven Tavern) (get gleaming dagger)"));
        Assert.Equal([("obtain milkstone crystal", QuestStepLinkKind.None), ("iron-banded chest", QuestStepLinkKind.From)],
            QuestTextFormatter.SplitItemNotes("obtain milkstone crystal (from iron-banded chest)"));
        Assert.Equal([("alignment -51 or less: Good or better", QuestStepLinkKind.Alignment), ("`pray`", QuestStepLinkKind.None)],
            QuestTextFormatter.SplitItemNotes("(alignment -51 or less: Good or better) `pray`"));
        Assert.Equal([("kill orc captain", QuestStepLinkKind.None)], QuestTextFormatter.SplitItemNotes("kill orc captain"));
    }
    // A quest whose hand-in gives each class its own item, as Good 4's cloak does
    // (TBInfo #2854): flag 50 starts at 1, and `hurl egg` takes it to 2 with a tabard for
    // class 1 and a cape for class 3.
    private static (GameDataCache Cache, CrawledQuest Quest) PerClassReward()
    {
        string root = Path.Combine(Path.GetTempPath(), "mudplay-questtext-tests-" + Path.GetRandomFileName());
        string dir = Path.Combine(root, "alpha");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), """
            [ { "Number": 1, "Called From": "Room 1/1",
                "Action": "giveability 50 1\nhurl egg:class 1:checkability 50 1:giveitem 10:giveability 50 2\nhurl egg:class 3:checkability 50 1:giveitem 11:giveability 50 2" } ]
            """);
        File.WriteAllText(Path.Combine(dir, "Items.json"), """
            [ { "Number": 10, "Name": "tabard" }, { "Number": 11, "Name": "cape" } ]
            """);
        GameDataCache cache = new(root);
        cache.SwitchSet("alpha");
        return (cache, QuestCrawler.Crawl(cache, null).First(q => q.Flag == 50));
    }

    // A guide names the command but not what it hands over (the shipped guides' `ask annora
    // foe`, `hurl egg`): the matching drafted step adds it, as the character's class's own.
    [Fact]
    public void AGuideStep_GetsWhatItsDraftedStepHandsOver_TheClassesOwn()
    {
        (GameDataCache cache, CrawledQuest q) = PerClassReward();
        const string guide = "[] (1/1) `hurl egg`";

        Assert.Equal("[] (1/1) `hurl egg` (get cape)", QuestTextFormatter.WithDraftNotes(cache, q, guide, classId: 3));
        Assert.Equal("[] (1/1) `hurl egg` (get tabard)", QuestTextFormatter.WithDraftNotes(cache, q, guide, classId: 1));
        Assert.Equal("[] (1/1) `hurl egg` (get rope)", QuestTextFormatter.WithDraftNotes(cache, q, "[] (1/1) `hurl egg` (get rope)", classId: 3));
        Assert.Contains(QuestTextFormatter.StepLines(cache, q, classId: 3), line => line.EndsWith("(get cape)", StringComparison.Ordinal));
    }
    // An ask matches by its keyword and the NPC words the guide uses: the guide's `ask
    // annora foe` is the drafted `ask chancellor annora foe`, but not an ask of anyone else.
    [Fact]
    public void AGuideAsk_MatchesTheDraftedAskByKeywordAndTheNpcWordsItUses()
    {
        string root = Path.Combine(Path.GetTempPath(), "mudplay-questtext-tests-" + Path.GetRandomFileName());
        string dir = Path.Combine(root, "alpha");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "Monsters.json"), """[ { "Number": 7, "Name": "chancellor annora" } ]""");
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), """
            [ { "Number": 1, "Called From": "Room 1/1", "Action": "giveability 60 1" },
              { "Number": 2, "Called From": "Monster #7", "Action": "foe:3" },
              { "Number": 3, "Called From": "Textblock #2", "Action": "text 100" },
              { "Number": 4, "Called From": "Textblock #3", "Action": "checkability 60 1:giveitem 10:giveability 60 2" } ]
            """);
        File.WriteAllText(Path.Combine(dir, "Items.json"), """[ { "Number": 10, "Name": "cape" } ]""");
        GameDataCache cache = new(root);
        cache.SwitchSet("alpha");
        CrawledQuest q = QuestCrawler.Crawl(cache, null).First(c => c.Flag == 60);

        Assert.Equal("[] `ask annora foe` (get cape)", QuestTextFormatter.WithDraftNotes(cache, q, "[] `ask annora foe`"));
        Assert.Equal("[] `ask markus foe`", QuestTextFormatter.WithDraftNotes(cache, q, "[] `ask markus foe`"));
    }

    // An item chip opens the record of the item the step means. Two items can share a
    // name (Anomaly's two naga tails): the quest's own is the one its steps take, and a
    // name the quest doesn't use goes to the one in the game.
    [Fact]
    public void AnItemName_IsTheQuestsOwnItem_ElseTheOneInTheGame()
    {
        string root = Path.Combine(Path.GetTempPath(), "mudplay-questtext-tests-" + Path.GetRandomFileName());
        string dir = Path.Combine(root, "alpha");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), """
            [ { "Number": 1, "Called From": "Room 1/1", "Action": "proof:checkitem 21 9:takeitem 21:giveability 70 1" } ]
            """);
        File.WriteAllText(Path.Combine(dir, "Items.json"), """
            [ { "Number": 20, "Name": "naga tail", "In Game": 1 }, { "Number": 21, "Name": "naga tail", "In Game": 1 },
              { "Number": 30, "Name": "iron-banded chest", "In Game": 0 }, { "Number": 31, "Name": "iron-banded chest", "In Game": 1 } ]
            """);
        GameDataCache cache = new(root);
        cache.SwitchSet("alpha");
        CrawledQuest q = QuestCrawler.Crawl(cache, null).First(c => c.Flag == 70);

        Assert.Equal(21, QuestTextFormatter.ItemNumbers(cache, q)["Naga Tail"]);
        Assert.Equal(20, QuestTextFormatter.ItemNumber(cache, "naga tail"));
        Assert.Equal(31, QuestTextFormatter.ItemNumber(cache, " iron-banded chest"));
        Assert.Null(QuestTextFormatter.ItemNumber(cache, "milkstone crystal"));
    }

    // A gather line's "(from …)" chest opens the chest the item comes out of, not
    // another item of the same name.
    [Fact]
    public void TheChestAnItemComesFrom_IsTheChestThatHoldsIt()
    {
        string root = Path.Combine(Path.GetTempPath(), "mudplay-questtext-tests-" + Path.GetRandomFileName());
        string dir = Path.Combine(root, "alpha");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), """
            [ { "Number": 1, "Called From": "Room 1/1", "Action": "crystal:checkitem 40 9:giveability 71 1" },
              { "Number": 500, "Called From": "Spell #200", "Action": "giveitem 40\n" } ]
            """);
        File.WriteAllText(Path.Combine(dir, "Spells.json"), """[ { "Number": 200, "Name": "open chest", "Abil-0": 148, "AbilVal-0": 500 } ]""");
        File.WriteAllText(Path.Combine(dir, "Items.json"), """
            [ { "Number": 30, "Name": "iron-banded chest", "In Game": 1 },
              { "Number": 33, "Name": "iron-banded chest", "In Game": 1, "ItemType": 8, "Abil-0": 43, "AbilVal-0": 200 },
              { "Number": 40, "Name": "milkstone crystal", "In Game": 1 } ]
            """);
        GameDataCache cache = new(root);
        cache.SwitchSet("alpha");
        TBInfoStore tb = new(cache);
        tb.OnActiveSetChanged(cache.ActiveSet);
        var sources = new ItemSourceIndex(cache, tb);
        CrawledQuest q = QuestCrawler.Crawl(cache, null).First(c => c.Flag == 71);

        Assert.Contains("[] obtain milkstone crystal (from iron-banded chest)", QuestTextFormatter.StepLines(cache, q, itemSources: sources));
        Assert.Equal(33, QuestTextFormatter.ItemNumbers(cache, q, sources)["iron-banded chest"]);
        Assert.Equal(30, QuestTextFormatter.ItemNumber(cache, "iron-banded chest"));
    }

    // Anomaly's Corwick's Job: the textblock that hands the worn parchment over hangs
    // straight off the orc warleader, not as his dialogue (his GreetTXT is 283), so it is
    // his death script and the step a kill, as the realm's quest book has it. A line in
    // the dialogue block itself is no kill. A guide naming the drop has it marked.
    [Fact]
    public void AMonstersOwnScript_OtherThanItsDialogue_IsAKill()
    {
        string root = Path.Combine(Path.GetTempPath(), "mudplay-questtext-tests-" + Path.GetRandomFileName());
        string dir = Path.Combine(root, "alpha");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "Monsters.json"), """[ { "Number": 218, "Name": "orc warleader", "GreetTXT": 283 } ]""");
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), """
            [ { "Number": 1, "Called From": "Room 1/1", "Action": "agree:failability 210:giveability 210 1" },
              { "Number": 11993, "Called From": "Monster #218", "Action": "checkability 210 1:testability 210 1:failitem 40:giveability 210 2:giveitem 40" },
              { "Number": 283, "Called From": "Monster #218", "Action": "checkability 210 2:giveitem 41:giveability 210 3" } ]
            """);
        File.WriteAllText(Path.Combine(dir, "Items.json"), """[ { "Number": 40, "Name": "worn parchment" }, { "Number": 41, "Name": "leather folio" } ]""");
        GameDataCache cache = new(root);
        cache.SwitchSet("alpha");
        CrawledQuest q = QuestCrawler.Crawl(cache, null).First(c => c.Flag == 210);

        Assert.Equal(new[]
        {
            "[] (1/1) `agree`",
            "[] kill orc warleader (get worn parchment)",
            "[] obtain leather folio",
        }, QuestTextFormatter.StepLines(cache, q));
        Assert.Equal("[] kill orc warleader (get worn parchment)",
            QuestTextFormatter.WithDraftNotes(cache, q, "[] kill orc warleader (worn parchment)"));
        Assert.Equal("[] kill orc warleader (if alive) (get worn parchment)",
            QuestTextFormatter.WithDraftNotes(cache, q, "[] kill orc warleader (if alive)"));
    }

    // A kill target a room command summons, through another monster's script, says what
    // to type: Anomaly's `lift latch` at 108/11 calls the hooded go-between, whose script
    // calls Margrave Ostric.
    [Fact]
    public void AKillTargetARoomCommandSummons_SaysTheCommand()
    {
        string root = Path.Combine(Path.GetTempPath(), "mudplay-questtext-tests-" + Path.GetRandomFileName());
        string dir = Path.Combine(root, "alpha");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "Monsters.json"), """
            [ { "Number": 3360, "Name": "hooded go-between", "Summoned By": "Textblock #11994" },
              { "Number": 3361, "Name": "Margrave Ostric", "Summoned By": "Textblock #11995" } ]
            """);
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), """
            [ { "Number": 1, "Called From": "Room 1/1", "Action": "agree:failability 210:giveability 210 1" },
              { "Number": 11994, "Called From": "Room 108/11", "Action": "peer latch:checkability 210 2:message 1\nlift latch:nomonsters 12821:summon 3360:text 11968" },
              { "Number": 11995, "Called From": "Monster #3360", "Action": "checkability 210 1:summon 3361:text 11969" },
              { "Number": 11996, "Called From": "Monster #3361", "Action": "checkability 210 1:failitem 41:giveability 210 2:giveitem 41" } ]
            """);
        File.WriteAllText(Path.Combine(dir, "Items.json"), """[ { "Number": 41, "Name": "leather folio" } ]""");
        GameDataCache cache = new(root);
        cache.SwitchSet("alpha");
        CrawledQuest q = QuestCrawler.Crawl(cache, null).First(c => c.Flag == 210);

        Assert.Equal("[] `lift latch` kill Margrave Ostric (get leather folio)", QuestTextFormatter.StepLines(cache, q)[1]);
    }

    // A step's alignment guard is marked with the evil points it admits (`goodaligned N`
    // at N or fewer, `evilaligned N` at N or more) and the titles they cover, where a
    // bound inside a title's band says so. 210 is Fiend's start on Stock but inside
    // Villain on Paradigm, so it gets the number alone. A guide line matching the step
    // takes the note too.
    [Fact]
    public void AStepsAlignmentGuard_IsMarkedWithItsRange()
    {
        string root = Path.Combine(Path.GetTempPath(), "mudplay-questtext-tests-" + Path.GetRandomFileName());
        string dir = Path.Combine(root, "alpha");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), """
            [ { "Number": 1, "Called From": "Room 1/1",
                "Action": "pray:goodaligned -51 801:failability 126:giveability 126 1\nbow:evilaligned -50:goodaligned 29:checkability 126 1:giveability 126 2\nkneel:evilaligned 60 865:checkability 126 2:giveability 126 3\nwave:evilaligned 210:checkability 126 3:giveability 126 4\nnod:checkability 126 4:giveability 126 5" } ]
            """);
        GameDataCache cache = new(root);
        cache.SwitchSet("alpha");
        CrawledQuest q = QuestCrawler.Crawl(cache, null).First(c => c.Flag == 126);

        Assert.Equal(new[]
        {
            "[] (1/1) (alignment -51 or less: Good or better) `pray`",
            "[] (1/1) (alignment -50 to 29: Neutral) `bow`",
            "[] (1/1) (alignment 60 or more: Outlaw from 60 or worse) `kneel`",
            "[] (1/1) (alignment 210 or more) `wave`",
            "[] (1/1) `nod`",
        }, QuestTextFormatter.StepLines(cache, q));
        Assert.Equal("[] (1/1) `pray` (alignment -51 or less: Good or better)\n[] (1/1) `nod`",
            QuestTextFormatter.WithDraftNotes(cache, q, "[] (1/1) `pray`\n[] (1/1) `nod`"));
    }

    // Anomaly's pledge lines guard with `goodability -51` where Paradigm writes
    // `goodaligned -51`; Anomaly enforces it (user, 2026-12-03: you must be Good to
    // pledge good), so off Stock the step carries the same range. Stock's engine
    // doesn't know the word and passes over it, so there the step has none.
    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void APledgesGoodabilityGuard_IsItsRange_OffStock(int legit, bool ranged)
    {
        string root = Path.Combine(Path.GetTempPath(), "mudplay-questtext-tests-" + Path.GetRandomFileName());
        string dir = Path.Combine(root, "alpha");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "Info.json"), $$"""[ { "Custom": "Anomaly", "Legit": {{legit}} } ]""");
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), """
            [ { "Number": 4355, "Called From": "Room 1/163",
                "Action": "pledge good:checkability 127 7:testability 127 7:takeitem 645 3401:goodability -51 3154:removeability 127:giveability 126 6:giveitem 642:message 3047" } ]
            """);
        GameDataCache cache = new(root);
        cache.SwitchSet("alpha");
        CrawledQuest q = QuestCrawler.Crawl(cache, null).First(c => c.Flag == 126);

        string pledge = Assert.Single(QuestTextFormatter.StepLines(cache, q), l => l.Contains("`pledge good`", StringComparison.Ordinal));
        Assert.Equal(ranged, pledge.Contains("(alignment -51 or less: Good or better)", StringComparison.Ordinal));
    }
    // The checkbox lines of a written guide a flag value proves done, as the values they
    // are first proven at (null: never), over the draft a guide's quest would get.
    private static int?[] ProvenAt(string written, params (int Order, string Line)[] draft)
    {
        int lines = QuestTextFormatter.ParseStepLines(written).Count(l => l.Checkable);
        return Enumerable.Range(0, lines)
            .Select(i => Enumerable.Range(0, 40).Select(v => (int?)v)
                .FirstOrDefault(v => QuestTextFormatter.ProvenDone(written, draft, v!.Value).Contains(i)))
            .ToArray();
    }

    // The shipped guide of Anomaly's Evil 1st Alignment Quest over that quest's own draft:
    // with the flag at 2 the card showed no tick at all, since a written checklist took
    // none from a flag read. A line is done when the flag reaches the step it names; the
    // kill fetches for the hand-in and is done with it; the header is no checkbox.
    [Fact]
    public void ProvenDone_AWrittenLine_TakesTheValueOfTheDraftedStepItNames()
    {
        const string guide = """
            ---Evil Quest is a little different from neutral or good.
            [](1/392) (SEEDY) `ask nasty-looking man gold` (requires 1 plat)
            [](2/2577) `ask balthazar accept`
            [](2/2518) kill commander markus (severed head of markus and locked wooden box)
            [](2/2577) `ask balthazar reward`
            """;

        Assert.Equal(new int?[] { 1, 2, 3, 3 }, ProvenAt(guide,
            (1, "[] (1/392) `ask nasty-looking man gold`"),
            (2, "[] (2/2577) `ask balthazar accept`"),
            (3, "[] (2/2518) kill Commander Markus (severed head of Markus, locked wooden box)"),
            (3, "[] (2/2577) (severed head of Markus, locked wooden box required) `ask balthazar reward`")));
        Assert.Equal(new[] { 0, 1 }, QuestTextFormatter.ProvenDone(guide, new[]
        {
            (1, "[] `ask nasty-looking man gold`"), (2, "[] `ask balthazar accept`"), (3, "[] `ask balthazar reward`"),
        }, 2).Order());
    }

    // Guides name an NPC as a player types it. The keyword an ask ends in has to be the
    // draft's; a line that names no step waits for the next that does; a helper asked
    // again and the line after the last step named are never proven by the flag.
    [Fact]
    public void ProvenDone_ShortenedCommands_LinesThatNameNothing_AndTheGuidesOwnOrder()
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

        Assert.Equal(new int?[] { 1, 2, 3, 4, 4, 5, 5, 6, 7, null, null }, ProvenAt(guide,
            (1, "[] `ask hooded traveller quest`"),
            (2, "[] `ask jorah transport`"),             // a step once, a ride every time after
            (3, "[] `ask the grey lord code`"),
            (4, "[] kill beholder (eye of the beholder)"),
            (4, "[] (eye of the beholder required) `ask the grey lord eye`"),
            (5, "[] `ask huge dwarven witchunter Draka`"),
            (6, "[] kill greater hellion (golden chalice)"),
            (7, "[] `ask huge dwarven witchunter Draka`"),
            (8, "[] `ask enigma lord balthazar`"),         // another NPC's keyword, not Balthazar's line
            (9, "[] kill orc")));                           // not the sorcerer
    }
}
