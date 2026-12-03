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

// Pins which TBInfo blocks are a monster's kill hook: a block whose Called-From names a
// monster directly although the monster neither greets with it (its GreetTXT) nor reaches it
// through a textblock of its dialogue, so the engine's quest kill step is the data's only
// trace of it (Anomaly's QuestKillSteps). The step graph carries the monsters on the step
// (QuestStep.KillHooks) and QuestKillTargets.Of reads them with the death-spell chain, so a
// hook is drafted as `kill <monster>`; a greeting, a keyword block, a typed command and a
// Called-From the data cut short are not.
public sealed class QuestKillHooksTests : IDisposable
{
    private readonly string _root;

    public QuestKillHooksTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "mudplay-questhooks-tests-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* best-effort cleanup */ }
    }

    private static Dictionary<string, object?> Monster(int number, string name, int greeting = 0, int deathSpell = 0) =>
        new() { ["Number"] = number, ["Name"] = name, ["GreetTXT"] = greeting, ["DeathSpell"] = deathSpell };

    private static Dictionary<string, object?> Block(int number, string action, string calledFrom) =>
        new() { ["Number"] = number, ["Action"] = action, ["Called From"] = calledFrom };

    // A spell whose EndCast ability (151) goes on to cast the spell next, as a quest monster's
    // "temp" death spell does into the "text" spell that carries the script.
    private static Dictionary<string, object?> Spell(int number, int targets, int endCast = 0)
    {
        Dictionary<string, object?> spell = new() { ["Number"] = number, ["Targets"] = targets };
        if (endCast > 0)
        {
            spell["Abil-0"] = 151;
            spell["AbilVal-0"] = endCast;
        }
        return spell;
    }

    private GameDataCache CacheWith(
        IEnumerable<Dictionary<string, object?>> monsters,
        IEnumerable<Dictionary<string, object?>> blocks,
        IEnumerable<Dictionary<string, object?>>? spells = null,
        IEnumerable<Dictionary<string, object?>>? items = null)
    {
        string dir = Path.Combine(_root, "test-set");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "Monsters.json"), JsonSerializer.Serialize(monsters));
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), JsonSerializer.Serialize(blocks));
        if (spells is not null) File.WriteAllText(Path.Combine(dir, "Spells.json"), JsonSerializer.Serialize(spells));
        if (items is not null) File.WriteAllText(Path.Combine(dir, "Items.json"), JsonSerializer.Serialize(items));
        GameDataCache cache = new(_root);
        cache.SwitchSet("test-set");
        return cache;
    }

    [Fact]
    public void BlockOffAMonsterThatNeitherGreetsWithItNorAsksIt_IsItsKillHook()
    {
        GameDataCache cache = CacheWith(
            new[] { Monster(63, "Kobold King") },
            new[] { Block(13000, "checkability 170 1:testability 170 1:giveability 170 2:giveitem 800", "Monster #63") });

        QuestStep step = Assert.Single(QuestStepGraph.Build(cache, 170));

        Assert.Null(step.Command);
        Assert.Equal(new[] { 63 }, step.KillHooks);
        Assert.Equal(new[] { 63 }, QuestKillTargets.Of(cache, step));
        Assert.Equal(new[] { 63 }, QuestKillHooks.For(cache)[13000]);
    }

    [Fact]
    public void HookThatOnlyHandsAnItemOver_IsAGatherStep_DraftedAsKillWithTheItem()
    {
        // The line hands the troll tusk over while the flag is at 1 and moves nothing; the
        // hand-in takes it, so the draft fetches it on the kill ahead of the hand-in.
        GameDataCache cache = CacheWith(
            new[] { Monster(69, "Troll Chief") },
            new[]
            {
                Block(13100, "begin:failability 177:giveability 177 1", "Room 1/100"),
                Block(13101, "checkability 177 1:testability 177 1:giveitem 802", "Monster #69"),
                Block(13102, "return:checkability 177 1:takeitem 802:giveability 177 2", "Room 1/101"),
            },
            items: new[] { new Dictionary<string, object?> { ["Number"] = 802, ["Name"] = "troll tusk" } });

        QuestStep gather = Assert.Single(QuestStepGraph.Build(cache, 177), s => s.Gathers);
        Assert.Equal(new[] { 69 }, gather.KillHooks);

        Dictionary<int, IReadOnlyList<RoomKey>> rooms = new() { [69] = new[] { new RoomKey(9, 69) } };
        Assert.Equal(new[]
        {
            "[] (1/100) `begin`",
            "[] (9/69) kill Troll Chief (get troll tusk)",
            "[] (1/101) (troll tusk required) `return`",
        }, QuestTextFormatter.StepLines(cache, QuestCrawler.Crawl(cache, null).Single(q => q.Flag == 177), rooms));
    }

    [Fact]
    public void MonstersOwnGreeting_IsNotAKillHook()
    {
        GameDataCache cache = CacheWith(
            new[] { Monster(64, "Keeper", greeting: 13010) },
            new[] { Block(13010, "checkability 171 1:testability 171 1:giveability 171 2", "Monster #64") });

        QuestStep step = Assert.Single(QuestStepGraph.Build(cache, 171));

        Assert.Null(step.KillHooks);
        Assert.Empty(QuestKillTargets.Of(cache, step));
        Assert.Empty(QuestKillHooks.For(cache));
    }

    [Fact]
    public void BlockTheMonstersKeywordsReach_IsAskedNotKilled_WhateverElseItsCalledFromNames()
    {
        // Shared dialogue lists the keyword block and the monster itself in one Called-From.
        GameDataCache cache = CacheWith(
            new[] { Monster(62, "Keeper", greeting: 12200) },
            new[]
            {
                Block(12200, "crystal:12201", "Monster #62"),
                Block(12201, "checkability 172 1:testability 172 1:giveability 172 2", "Textblock #12200, Monster #62"),
            });

        QuestStep step = Assert.Single(QuestStepGraph.Build(cache, 172));

        Assert.Equal("ask keeper crystal", step.Command);
        Assert.Null(step.KillHooks);
        Assert.Empty(QuestKillHooks.For(cache));
    }

    [Fact]
    public void BlockNamingTwoMonsters_ListsEachOnce_InTheOrderItNamesThem()
    {
        GameDataCache cache = CacheWith(
            new[] { Monster(63, "Kobold King"), Monster(65, "Kobold Queen") },
            new[] { Block(13050, "checkability 173 1:testability 173 1:giveability 173 2", "Monster #65, Monster #63, Monster #65") });

        QuestStep step = Assert.Single(QuestStepGraph.Build(cache, 173));

        Assert.Equal(new[] { 65, 63 }, step.KillHooks);
        Assert.Equal(new[] { 65, 63 }, QuestKillTargets.Of(cache, step));
    }

    [Theory]
    [InlineData("Monster #72, Monster #7+\0", new[] { 72 })]
    [InlineData("Monster #7+\0", new int[0])]
    public void CalledFromTheDataCutShort_DropsTheTokenItStopsOn(string calledFrom, int[] hooked)
    {
        // A Called-From over 250 characters is cut mid-token and ends in `+`: `Monster #7+` may
        // be monster 7, 70 or 721, so it names none.
        GameDataCache cache = CacheWith(
            new[] { Monster(72, "Gedric"), Monster(7, "Rat") },
            new[] { Block(13060, "checkability 174 1:testability 174 1:giveability 174 2", calledFrom) });

        IReadOnlyDictionary<int, IReadOnlyList<int>> hooks = QuestKillHooks.For(cache);

        Assert.Equal(hooked, hooks.TryGetValue(13060, out IReadOnlyList<int>? listed) ? listed : Array.Empty<int>());
    }

    [Fact]
    public void TypedCommandLineOffAMonster_IsNeverAKill()
    {
        GameDataCache cache = CacheWith(
            new[] { Monster(63, "Kobold King") },
            new[] { Block(13070, "bow:checkability 174 1:testability 174 1:giveability 174 2", "Monster #63") });

        QuestStep step = Assert.Single(QuestStepGraph.Build(cache, 174));

        Assert.NotNull(step.Command);
        Assert.Null(step.KillHooks);
        Assert.Empty(QuestKillTargets.Of(cache, step));
    }

    [Fact]
    public void Targets_ListTheDeathChainMonsterFirst_ThenTheHooks_EachOnce()
    {
        // Monster 66 dies into spell 700, which ends by casting 701; the block hangs off 701 and
        // names both 67 and 66 directly, so 66 is reached twice and counted once.
        GameDataCache cache = CacheWith(
            new[] { Monster(66, "Cinder Marshal", deathSpell: 700), Monster(67, "Ash Warden") },
            new[] { Block(13080, "checkability 175 1:testability 175 1:giveability 175 2", "Spell #701, Monster #67, Monster #66") },
            new[] { Spell(700, targets: 12, endCast: 701), Spell(701, targets: 1) });

        QuestStep step = Assert.Single(QuestStepGraph.Build(cache, 175));

        Assert.Equal(new[] { 67, 66 }, step.KillHooks);
        Assert.Equal(new[] { 66, 67 }, QuestKillTargets.Of(cache, step));
    }

    [Fact]
    public void GreetingAndKillHookOfOneMonster_WithTheSameLine_AreTwoSteps()
    {
        const string line = "checkability 176 1:testability 176 1:giveability 176 2:giveitem 801";
        GameDataCache cache = CacheWith(
            new[] { Monster(68, "Hedge Witch", greeting: 13090) },
            new[] { Block(13090, line, "Monster #68"), Block(13091, line, "Monster #68") });

        IReadOnlyList<QuestStep> steps = QuestStepGraph.Build(cache, 176);

        Assert.Equal(2, steps.Count);
        Assert.Single(steps, s => s.KillHooks is null);
        Assert.Equal(new[] { 68 }, Assert.Single(steps, s => s.KillHooks is not null).KillHooks);
    }
}
