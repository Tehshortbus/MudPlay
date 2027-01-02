using MudPlay.Game.GameData;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

public sealed class SpellAilmentIndexTests
{
    [Theory]
    [InlineData(19, "poison")]
    [InlineData(71, "confuse")]
    [InlineData(107, "blind")]
    [InlineData(74, "hold")]
    public void AilmentTokens_MapsEachAilmentCode(int code, string expected)
    {
        var tokens = SpellAilmentIndex.AilmentTokens(new[] { code });
        Assert.Contains(expected, tokens);
        Assert.Single(tokens);
    }

    [Fact]
    public void AilmentTokens_MultipleCodes_YieldsAll()
    {
        // A spell that blinds AND poisons (e.g. codes 107 + 19) reports both.
        var tokens = SpellAilmentIndex.AilmentTokens(new[] { 107, 19, 2 /* AC, ignored */ });
        Assert.Contains("blind", tokens);
        Assert.Contains("poison", tokens);
        Assert.Equal(2, tokens.Count);
    }

    [Fact]
    public void AilmentTokens_NoAilmentCode_IsEmpty()
    {
        // Damage (17) + AC (2) — no ailment.
        Assert.Empty(SpellAilmentIndex.AilmentTokens(new[] { 17, 2 }));
    }

    // Every command fails under a spell whose Confusion can't come out below 100: a
    // set value of 100 or more, or a 0 (the cast's rolled value) on a spell whose
    // lowest roll is 100. Paradigm petrification #392 is the second kind; convulsions
    // at a rolled 10-30 and a set 60 fail only some commands.
    [Fact]
    public void FailsEveryCommand_WhenConfusionCantComeOutBelow100()
    {
        string root = Path.Combine(Path.GetTempPath(), "mudplay-ailment-index-" + Path.GetRandomFileName());
        Directory.CreateDirectory(Path.Combine(root, "set"));
        try
        {
            File.WriteAllText(Path.Combine(root, "set", "Spells.json"), """
                [
                  { "Number": 392, "Name": "petrification", "MinBase": 100, "MaxBase": 100, "Abil-0": 71, "AbilVal-0": 0 },
                  { "Number": 372, "Name": "sleep", "MinBase": 1, "MaxBase": 1, "Abil-0": 71, "AbilVal-0": 100 },
                  { "Number": 951, "Name": "convulsions", "MinBase": 10, "MaxBase": 30, "Abil-0": 71, "AbilVal-0": 0 },
                  { "Number": 5, "Name": "daze", "MinBase": 100, "MaxBase": 100, "Abil-0": 71, "AbilVal-0": 60 },
                  { "Number": 6, "Name": "bolt", "MinBase": 100, "MaxBase": 100, "Abil-0": 17, "AbilVal-0": 0 }
                ]
                """);
            GameDataCache cache = new(root);
            cache.SwitchSet("set");
            SpellAilmentIndex index = new(cache);

            Assert.True(index.FailsEveryCommand(392));
            Assert.True(index.FailsEveryCommand(372));
            Assert.False(index.FailsEveryCommand(951));
            Assert.False(index.FailsEveryCommand(5));
            Assert.False(index.FailsEveryCommand(6));
            Assert.False(index.FailsEveryCommand(999));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); }
            catch (IOException) { /* best-effort cleanup of a temp folder */ }
        }
    }
}
