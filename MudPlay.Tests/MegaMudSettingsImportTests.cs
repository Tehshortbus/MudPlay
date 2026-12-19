using MudPlay.Models.GameData;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// How MegaMUD's levels (Default, All, a BBS, a character) land on MudPlay's tiers,
// and that only what differs from the level below is planned.
public sealed class MegaMudSettingsImportTests
{
    private static readonly MegaMudSettingsImport.Target Board = new(SettingsTier.Bbs, "realm-folder", null, "only for BBS 'Game'");
    private static readonly MegaMudSettingsImport.Target Char = new(SettingsTier.Character, "Hero", "Game", "only for 'Hero'");

    private static readonly MegaMudSettingsImport.Mapping Mapping = new(
        new Dictionary<string, MegaMudSettingsImport.Target> { ["Game 1"] = Board },
        new Dictionary<string, (string, MegaMudSettingsImport.Target)> { ["Hero"] = ("Game 1", Char) });

    private static MegaMudItemOptions Item(int n, bool collect = false, bool buy = false, bool sell = false, int max = 0) =>
        new(n, $"item {n}", 0, max, collect, buy, sell, false, false, false, false, false, false);

    private static Dictionary<int, MegaMudItemOptions> Records(params MegaMudItemOptions[] items) => items.ToDictionary(i => i.Number);

    private static IReadOnlyList<MegaMudOverride> PlanItems(
        Dictionary<int, MegaMudItemOptions>? def, Dictionary<int, MegaMudItemOptions>? all,
        Dictionary<int, MegaMudItemOptions>? board, Dictionary<int, MegaMudItemOptions>? hero,
        Func<int, ItemOverlay>? installed = null) =>
        MegaMudSettingsImport.PlanItems(
            new MegaMudSettingsImport.Levels<MegaMudItemOptions>(def, all,
                new Dictionary<string, IReadOnlyDictionary<int, MegaMudItemOptions>?> { ["Game 1"] = board },
                new Dictionary<string, IReadOnlyDictionary<int, MegaMudItemOptions>?> { ["Hero"] = hero }),
            Mapping, installed ?? (_ => new ItemOverlay()), n => $"item {n}");

    [Fact]
    public void Default_OnlyWhatDiffersFromMudPlaysInstalledDefaults_GoesForAllCharacters()
    {
        // Item 2's install matches MudPlay's preset (collect, at most 1): nothing to write.
        IReadOnlyList<MegaMudOverride> plan = PlanItems(
            Records(Item(1, collect: true), Item(2, collect: true, max: 1), Item(3)), null, null, null,
            n => n == 2 ? new ItemOverlay { AutoCollect = true, MaxToGet = "1" } : new ItemOverlay());

        MegaMudOverride only = Assert.Single(plan);
        Assert.Equal((SettingsTier.Global, 1), (only.Target.Tier, only.Number));
        Assert.Equal("""{"AutoCollect":true}""", only.Fields.ToJsonString());
    }

    [Fact]
    public void All_WinsOverDefault_AndOutranksTheBoard()
    {
        IReadOnlyList<MegaMudOverride> plan = PlanItems(
            def: Records(Item(1), Item(2)),
            all: Records(Item(1, buy: true), Item(2)),
            board: Records(Item(1, sell: true), Item(2, sell: true)),
            hero: null);

        // Item 1: All changed it, so the board's record of it stays out of MudPlay's
        // BBS tier (MudPlay's BBS tier would outrank All, which MegaMUD's doesn't).
        Assert.Equal(
            new[] { (SettingsTier.Global, 1, """{"AutoBuy":true}"""), (SettingsTier.Bbs, 2, """{"AutoSell":true}""") },
            plan.Select(o => (o.Target.Tier, o.Number, o.Fields.ToJsonString())));
    }

    [Fact]
    public void Character_WritesWhatDiffersFromItsBoard_EvenToTurnAnOptionOff()
    {
        IReadOnlyList<MegaMudOverride> plan = PlanItems(
            def: Records(Item(5)),
            all: null,
            board: Records(Item(5, sell: true)),
            hero: Records(Item(5, max: 3)));

        Assert.Equal(
            new[] { (SettingsTier.Bbs, """{"AutoSell":true}"""), (SettingsTier.Character, """{"AutoSell":false,"MaxToGet":"3"}""") },
            plan.Select(o => (o.Target.Tier, o.Fields.ToJsonString())));
        Assert.Equal(("Hero", "Game"), (plan[1].Target.Scope, plan[1].Target.CharacterBbs));
    }

    [Fact]
    public void ARecordTheGameDataNamesOtherwise_IsMarked()
    {
        IReadOnlyList<MegaMudOverride> plan = MegaMudSettingsImport.PlanItems(
            new MegaMudSettingsImport.Levels<MegaMudItemOptions>(Records(Item(7, collect: true)), null,
                new Dictionary<string, IReadOnlyDictionary<int, MegaMudItemOptions>?>(),
                new Dictionary<string, IReadOnlyDictionary<int, MegaMudItemOptions>?>()),
            Mapping, _ => new ItemOverlay(), _ => "something else");

        Assert.True(Assert.Single(plan).NameDiffers);
    }

    [Fact]
    public void Monsters_UnknownAndAvoidBecomeNeutral_UnknownMarked()
    {
        Dictionary<int, MegaMudMonsterOptions> def = new[]
        {
            new MegaMudMonsterOptions(1, "rat", MegaMudRelationship.Unknown, MonsterAttackPriority.Normal, false),
            new MegaMudMonsterOptions(2, "hooded man", MegaMudRelationship.Avoid, MonsterAttackPriority.Normal, false),
            new MegaMudMonsterOptions(3, "ooze", MegaMudRelationship.Flee, MonsterAttackPriority.High, true),
            new MegaMudMonsterOptions(4, "thug", MegaMudRelationship.Enemy, MonsterAttackPriority.Normal, false),
        }.ToDictionary(m => m.Number);

        IReadOnlyList<MegaMudOverride> plan = MegaMudSettingsImport.PlanMonsters(
            new MegaMudSettingsImport.Levels<MegaMudMonsterOptions>(def, null,
                new Dictionary<string, IReadOnlyDictionary<int, MegaMudMonsterOptions>?>(),
                new Dictionary<string, IReadOnlyDictionary<int, MegaMudMonsterOptions>?>()),
            Mapping, _ => new MonsterOverlay(), n => def[n].Name);

        // MudPlay's installed default here is Enemy, Normal: the thug needs nothing.
        Assert.Equal(
            new[]
            {
                (1, """{"Relationship":"Neutral"}""", true),
                (2, """{"Relationship":"Neutral"}""", false),
                (3, """{"Relationship":"Flee","Priority":"High","DontBackstab":true}""", false),
            },
            plan.Select(o => (o.Number, o.Fields.ToJsonString(), o.WasUnknown)));
    }

    [Fact]
    public void Normalized_ReadsWhatAnOverrideHoldsInTheImportsForm()
    {
        Assert.Equal("All", MegaMudSettingsImport.Normalized("MaxToGet", "0")!.ToString());
        Assert.Equal("None", MegaMudSettingsImport.Normalized("MinToKeep", "None")!.ToString());
        Assert.Equal("Flee", MegaMudSettingsImport.Normalized("Relationship", "flee")!.ToString());
    }
}
