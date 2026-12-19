using System.Text;
using MudPlay.Models.GameData;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// MegaMUD's Items.md / Monsters.md records, built byte by byte the way MegaMUD lays
// them out, read back as the options its dialogs show.
public sealed class MegaMudMdFileTests
{
    private const int Page = 0x400;

    // A file: the header page, then each record at its own offset in the next page.
    internal static byte[] File(params (int At, byte[] Record)[] records)
    {
        byte[] data = new byte[Page * 3];
        "MDB2"u8.CopyTo(data);
        foreach ((int at, byte[] record) in records) record.CopyTo(data, Page + at);
        return data;
    }

    // The marker, the number again as a u16, the name and its null.
    internal static byte[] Record(int number, string name, int length = 0x100)
    {
        byte[] r = new byte[length];
        byte[] digits = Encoding.ASCII.GetBytes(number.ToString(System.Globalization.CultureInfo.InvariantCulture));
        r[1] = 0x01;
        digits.CopyTo(r, 2);
        int anchor = 2 + digits.Length + 1;
        r[anchor] = 0x80;
        r[anchor + 1] = (byte)(number & 0xFF);
        r[anchor + 2] = (byte)(number >> 8);
        Encoding.Latin1.GetBytes(name).CopyTo(r, anchor + 3);
        return r;
    }

    internal static void U16(byte[] r, int at, int value)
    {
        r[at] = (byte)(value & 0xFF);
        r[at + 1] = (byte)(value >> 8);
    }

    [Fact]
    public void Items_ReadEachOptionBit_AndTheCounts()
    {
        byte[] silk = Record(481, "spider silk");
        U16(silk, 0x62, 2);                                  // keep at least 2
        U16(silk, 0x64, 5);                                  // get at most 5
        U16(silk, 0x6E, 0x0002 | 0x0008 | 0x2000 | 0x0400);  // collect, sell, find (high bit), must have minimum
        U16(silk, 0x70, 0x0002);                             // loyal
        byte[] key = Record(259, "ruby key");
        U16(key, 0x6E, 0x0004 | 0x4000 | 0x0800 | 0x1000);   // buy, cannot be taken (high bit), discard, open

        IReadOnlyList<MegaMudItemOptions> items = MegaMudMdFile.ReadItems(File((0, silk), (0x180, key)));

        Assert.Equal(2, items.Count);
        Assert.Equal(new MegaMudItemOptions(481, "spider silk", 2, 5, AutoCollect: true, AutoBuy: false, AutoSell: true,
            AutoFind: true, CannotBeTaken: false, MustHaveMinimum: true, AutoDiscard: false, AutoOpen: false, LoyalItem: true), items[0]);
        Assert.Equal(new MegaMudItemOptions(259, "ruby key", 0, 0, AutoCollect: false, AutoBuy: true, AutoSell: false,
            AutoFind: false, CannotBeTaken: true, MustHaveMinimum: false, AutoDiscard: true, AutoOpen: true, LoyalItem: false), items[1]);
    }

    [Fact]
    public void Records_KeepTheFirstOfANumber_AndSkipAMarkerWhoseU16Disagrees()
    {
        byte[] first = Record(90, "club");
        byte[] again = Record(90, "other club");
        byte[] wrong = Record(91, "liar");
        U16(wrong, 6, 92);   // the u16 after the marker says 92, the digits 91

        IReadOnlyList<MegaMudItemOptions> items = MegaMudMdFile.ReadItems(File((0, first), (0x100, again), (0x200, wrong)));

        Assert.Equal("club", Assert.Single(items).Name);
    }

    // The options block follows the name and any spell-name strings: priority four
    // bytes before the relationship, flags three before it, four nulls after.
    private static byte[] Monster(int number, string name, byte relationship, byte priority, byte flags, string? spell = null)
    {
        byte[] r = Record(number, name);
        int at = 2 + number.ToString(System.Globalization.CultureInfo.InvariantCulture).Length + 1 + 3 + name.Length + 1;
        if (spell is not null)
        {
            Encoding.ASCII.GetBytes(spell).CopyTo(r, at + 2);
            at += 2 + spell.Length + 1;
        }
        int rel = at + 12;
        r[rel - 4] = priority;
        r[rel - 3] = flags;
        r[rel] = relationship;
        return r;
    }

    [Fact]
    public void Monsters_ReadRelationshipPriorityAndBackstab_PastASpellName()
    {
        byte[] guard = Monster(13, "guardsman", relationship: 2, priority: 0x80, flags: 0x01);
        byte[] beetle = Monster(1000, "hooded man", relationship: 3, priority: 0x20 | 0x08, flags: 0x02, spell: "fireball");
        byte[] rat = Monster(1, "giant rat", relationship: 1, priority: 0x00, flags: 0x00);

        IReadOnlyList<MegaMudMonsterOptions> monsters = MegaMudMdFile.ReadMonsters(File((0, guard), (0x100, beetle), (0x200, rat)));

        Assert.Equal(new[]
            {
                new MegaMudMonsterOptions(13, "guardsman", MegaMudRelationship.Friend, MonsterAttackPriority.First, DontBackstab: true),
                new MegaMudMonsterOptions(1000, "hooded man", MegaMudRelationship.Avoid, MonsterAttackPriority.Low, DontBackstab: false),
                new MegaMudMonsterOptions(1, "giant rat", MegaMudRelationship.Unknown, MonsterAttackPriority.Normal, DontBackstab: false),
            },
            monsters);
    }

    [Fact]
    public void IsMdb2_ChecksTheHeader()
    {
        Assert.True(MegaMudMdFile.IsMdb2(File()));
        Assert.False(MegaMudMdFile.IsMdb2("hash:0:0:0:0:CODE:Group:Name"u8));
    }
}
