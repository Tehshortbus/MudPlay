using System.IO;
using MudPlay.Services;
using MudPlay.ViewModels.GameData.Edit;
using Xunit;

namespace MudPlay.Tests;

// Hovering an item link shows the item's stats (user, 2026-12-03: "if I moused over
// padded vest's item link, a tooltip would pop up and tell me the stats"): its name,
// what it is and where it's worn, then the stat rows its record shows, read from the
// active game-data set.
public sealed class ItemStatsTipTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mudplay-itemtip-tests-" + Path.GetRandomFileName());

    private const string ItemsJson = """
        [
          { "Number": 302, "Name": "padded vest", "ItemType": 0, "Worn": 11, "Encum": 10,
            "ArmourType": 2, "ArmourClass": 10, "DamageResist": 0, "Price": 20, "Currency": 2,
            "Abil-0": 24, "AbilVal-0": 5 },
          { "Number": 401, "Name": "short sword", "ItemType": 1, "Encum": 30, "WeaponType": 2,
            "Min": 3, "Max": 9, "Speed": 1100, "StrReq": 15 }
        ]
        """;

    public ItemStatsTipTests()
    {
        string dir = Path.Combine(_root, "set");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "Items.json"), ItemsJson);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { /* best-effort cleanup of a temp folder */ }
    }

    private GameDataCache Cache()
    {
        GameDataCache cache = new(_root);
        cache.SwitchSet("set");
        return cache;
    }

    [Fact]
    public void ArmourTip_NamesTheItem_ItsKindAndSlot_AndItsStats()
    {
        string tip = ItemStatsTip.Build(Cache(), 302);
        string[] lines = tip.Split('\n');

        Assert.Equal("padded vest", lines[0]);
        Assert.Equal("Armour · Torso", lines[1]);
        Assert.Contains("Weight: 10", lines);
        Assert.Contains("AC Bonus: 1/0", lines);
        Assert.DoesNotContain(lines, l => l.StartsWith("WCC No", StringComparison.Ordinal));
    }

    [Fact]
    public void WeaponTip_CarriesDamageSpeedAndStrength()
    {
        string[] lines = ItemStatsTip.Build(Cache(), 401).Split('\n');

        Assert.Equal("short sword", lines[0]);
        Assert.Equal("Weapon", lines[1]);
        Assert.Contains("Weapon Damage: 3-9", lines);
        Assert.Contains("Weapon Speed: 1100", lines);
        Assert.Contains("Required Strength: 15", lines);
    }

    [Fact]
    public void NoItem_NoTip_AndAnUnknownNumberSaysSo()
    {
        Assert.Null(ItemStatsTip.For(0));
        Assert.Equal("Item #999", ItemStatsTip.Build(Cache(), 999));
    }
}
