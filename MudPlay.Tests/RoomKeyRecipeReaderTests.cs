using System.Collections.Generic;
using System.Linq;
using MudPlay.Game.Map;
using MudPlay.Game.Quests.Crafts;
using Xunit;

namespace MudPlay.Tests;

// The order a key's items go in, read from the room's command script: the dragon key's
// five fangs at the Unholy Temple door (GAME_MECHANICS "The dragon key — five fangs in
// order at the Unholy Temple door").
public sealed class RoomKeyRecipeReaderTests
{
    public const int DragonKey = 757;
    public const int WhiteFang = 736, BlackFang = 737, GreenFang = 738, BlueFang = 739, RedFang = 740;
    public static readonly RoomKey DoorRoom = new(3, 606);

    // TB 475 of Paradigm 1.9.1, written the way the data writes it: for each fang, a
    // `put … in slot` and an `insert …` line for each marker the room can hold (762 the
    // start, 758 to 761 each fang in so far). The right fang moves the marker on; any
    // other puts it back to 762. The red fang at 761 gives the key.
    public static string DragonScript()
    {
        (int Fang, string Colour, int Message, int From, int To)[] order =
        {
            (WhiteFang, "white", 1095, 762, 758), (BlackFang, "black", 1097, 758, 759), (GreenFang, "green", 1098, 759, 760),
            (BlueFang, "blue", 1099, 760, 761), (RedFang, "red", 1100, 761, 0),
        };
        int[] markers = { 762, 758, 759, 760, 761 };
        List<string> lines = new();
        foreach (string verb in new[] { "put {0} fang in slot", "insert {0} fang" })
            foreach ((int fang, string colour, int message, int from, int to) in order)
                foreach (int marker in markers)
                {
                    string gives = marker != from ? "message 1096:giveitem 762"
                        : to == 0 ? "message 1101:message 1096:giveitem 757:giveitem 762"
                        : $"message 1096:giveitem {to}";
                    lines.Add($"{string.Format(System.Globalization.CultureInfo.InvariantCulture, verb, colour)}:nomonsters 1093:checkitem {fang} 1182:"
                        + $"roomitem {marker}:takeitem {fang} {message}:clearitem {marker}:{gives}");
                }
        return string.Join("\n", lines) + "\n\n";
    }

    [Fact]
    public void TheDragonKey_IsFiveFangsInOrder_WithTheRoomClear()
    {
        RoomKeyRecipe? recipe = RoomKeyRecipeReader.Read(DragonKey, DoorRoom, DragonScript());

        Assert.NotNull(recipe);
        Assert.Equal(DoorRoom, recipe!.Room);
        Assert.Equal(new[] { WhiteFang, BlackFang, GreenFang, BlueFang, RedFang }, recipe.Steps.Select(s => s.Item));
        Assert.Equal("put white fang in slot", recipe.Steps[0].Command);
        Assert.Equal("put red fang in slot", recipe.Steps[^1].Command);
        Assert.True(recipe.RoomMustBeClear);
        Assert.All(recipe.Needs.Values, n => Assert.Equal(1, n));
    }

    // The key's "Obtained From" names the room's last command; the room's script is read
    // through it. A key whose script doesn't give it, or names no room, has no recipe.
    [Fact]
    public void Find_ReadsTheRoomTheKeysSourceNames()
    {
        string obtainedFrom = "Textblock #475, Room(put red fang in slot|insert red fang) 3/606";
        Dictionary<RoomKey, string> scripts = new() { [DoorRoom] = DragonScript() };
        string? Script(RoomKey room) => scripts.GetValueOrDefault(room);

        Assert.Equal(5, RoomKeyRecipeReader.Find(DragonKey, obtainedFrom, Script)?.Steps.Count);
        Assert.Null(RoomKeyRecipeReader.Find(999, obtainedFrom, Script));
        Assert.Null(RoomKeyRecipeReader.Find(DragonKey, "Monster #5(50%)", Script));
    }

    // A single hand-over with no marker is one step; markers that lead round in a loop end
    // the read before a marker comes back, rather than reading forever.
    [Fact]
    public void AHandOverIsOneStep_AndALoopEndsTheRead()
    {
        RoomKeyRecipe? single = RoomKeyRecipeReader.Read(50, DoorRoom, "insert gem:takeitem 40 1:giveitem 50\n");
        Assert.Equal(new[] { 40 }, single!.Steps.Select(s => s.Item));
        Assert.False(single.RoomMustBeClear);

        string loop = "push a:roomitem 1:takeitem 10 1:clearitem 1:giveitem 2\n"
            + "push b:roomitem 2:takeitem 11 1:clearitem 2:giveitem 1\n"
            + "push c:roomitem 1:takeitem 12 1:clearitem 1:giveitem 50:giveitem 1\n";
        RoomKeyRecipe? looped = RoomKeyRecipeReader.Read(50, DoorRoom, loop);
        Assert.Equal(new[] { 11, 12 }, looped!.Steps.Select(s => s.Item));
    }
}
