using System.Text;
using MudPlay.Models.GameData;

namespace MudPlay.Services;

// MegaMUD's Items.md and Monsters.md. Despite the name these aren't Access
// databases: they're MegaMUD's own "MDB2" files, 1 KB pages of slot-allocated
// records. A record opens with a marker (any byte, 0x01, the record's number in
// ASCII digits, a null, up to eight more nulls, 0x80), then the number again as a
// little-endian u16, then the name and its null. Only the options a user sets in
// MegaMUD's Item and Monster/NPC Details dialogs are read: their offsets and bits
// were found by toggling one checkbox at a time in MegaMUD and diffing the file, and
// hold for both the legacy and the 2.0 Beta files.
public static class MegaMudMdFile
{
    private const int PageSize = 0x400;
    private const int MaxNameLength = 64;

    public static bool IsMdb2(ReadOnlySpan<byte> data) => data.Length >= 4 && data[..4].SequenceEqual("MDB2"u8);

    // ----- Items ----------------------------------------------------------

    private const int ItemMinToKeep = 0x62, ItemMaxToGet = 0x64, ItemOptions = 0x6E, ItemExtended = 0x70;

    // Every item record. Items.md keeps a record per item whether or not any option
    // is set, so a record with all of them off is still returned: at a level above
    // Default it can be what turns an option back off.
    public static IReadOnlyList<MegaMudItemOptions> ReadItems(byte[] data)
    {
        List<MegaMudItemOptions> items = new();
        foreach ((int number, int marker, _, string name) in Records(data))
        {
            if (name.Length == 0 || marker + ItemExtended + 2 > data.Length) continue;
            int options = U16(data, marker + ItemOptions);
            items.Add(new MegaMudItemOptions(
                number, name,
                MinToKeep:       U16(data, marker + ItemMinToKeep),
                MaxToGet:        U16(data, marker + ItemMaxToGet),
                AutoCollect:     (options & 0x0002) != 0,
                AutoBuy:         (options & 0x0004) != 0,
                AutoSell:        (options & 0x0008) != 0,
                // Two bits each for Auto-find and Cannot be taken: MegaMUD shows
                // either under the one checkbox.
                AutoFind:        (options & (0x0020 | 0x2000)) != 0,
                CannotBeTaken:   (options & (0x0040 | 0x4000)) != 0,
                MustHaveMinimum: (options & 0x0400) != 0,
                AutoDiscard:     (options & 0x0800) != 0,
                AutoOpen:        (options & 0x1000) != 0,
                LoyalItem:       (U16(data, marker + ItemExtended) & 0x0002) != 0));
        }
        return items;
    }

    // ----- Monsters -------------------------------------------------------

    // The options block sits after the name and any spell-name strings, so it's
    // found by its shape: the relationship byte (1-6) followed by four nulls, with
    // the priority byte four before it. The block's last search point is 256 bytes
    // into the record.
    public static IReadOnlyList<MegaMudMonsterOptions> ReadMonsters(byte[] data)
    {
        List<MegaMudMonsterOptions> monsters = new();
        foreach ((int number, int marker, int nameEnd, string name) in Records(data))
        {
            if (name.Length == 0 || FindRelationshipByte(data, nameEnd, marker + 256) is not { } rel) continue;
            byte priority = data[rel - 4], flags = data[rel - 3];
            monsters.Add(new MegaMudMonsterOptions(
                number, name,
                (MegaMudRelationship)data[rel],
                (priority & 0xF0) switch
                {
                    0x80 => MonsterAttackPriority.First,
                    0x40 => MonsterAttackPriority.High,
                    0x20 => MonsterAttackPriority.Low,
                    0x10 => MonsterAttackPriority.Last,
                    _    => MonsterAttackPriority.Normal,
                },
                DontBackstab: (flags & 0x01) != 0));
        }
        return monsters;
    }

    private static int? FindRelationshipByte(byte[] data, int nameEnd, int recordEnd)
    {
        int pos = nameEnd + 1;
        int end = Math.Min(recordEnd, data.Length);
        while (pos < end)
        {
            while (pos < end && data[pos] == 0) pos++;
            if (pos >= end) return null;
            byte b = data[pos];
            if (b is >= 1 and <= 6 && pos >= 7 && pos + 5 < data.Length
                && data[pos + 1] == 0 && data[pos + 2] == 0 && data[pos + 3] == 0 && data[pos + 4] == 0
                && (data[pos - 4] & 0xF0) is 0x00 or 0x10 or 0x20 or 0x40 or 0x80)
                return pos;
            // A spell-name string: two printable bytes or more, then its null. A lone
            // printable byte is an unused field in older files, not a string.
            if (IsPrintable(b) && pos + 1 < data.Length && IsPrintable(data[pos + 1]))
            {
                int stringEnd = Array.IndexOf(data, (byte)0, pos, end - pos);
                if (stringEnd < 0) return null;
                pos = stringEnd + 1;
                continue;
            }
            pos++;
        }
        return null;
    }

    // ----- Records --------------------------------------------------------

    // Every record marker after the header page whose ASCII number matches the u16
    // after it, and whose name is a sane length. A number seen twice keeps its first
    // record.
    internal static IEnumerable<(int Number, int Marker, int NameEnd, string Name)> Records(byte[] data)
    {
        HashSet<int> seen = new();
        int p = PageSize;
        while (p + 2 < data.Length)
        {
            if (TryMarker(data, p, out int digitsValue, out int anchor))
            {
                int nameStart = anchor + 3;
                int nameEnd = nameStart < data.Length ? Array.IndexOf(data, (byte)0, nameStart) : -1;
                if (U16(data, anchor + 1) == digitsValue && nameEnd >= 0 && nameEnd - nameStart <= MaxNameLength)
                {
                    if (seen.Add(digitsValue))
                        yield return (digitsValue, p, nameEnd, Encoding.Latin1.GetString(data, nameStart, nameEnd - nameStart));
                }
                // Matches don't overlap: the next search starts after this marker.
                p = anchor + 1;
                continue;
            }
            p++;
        }
    }

    // A marker starting at p: [any byte] 0x01 [1-5 digits] 0x00 [0-8 more 0x00] 0x80.
    private static bool TryMarker(byte[] data, int p, out int number, out int anchor)
    {
        number = 0;
        anchor = 0;
        if (data[p + 1] != 0x01) return false;
        int i = p + 2, digits = 0;
        while (i < data.Length && digits < 6 && data[i] is >= (byte)'0' and <= (byte)'9')
        {
            number = number * 10 + (data[i] - '0');
            i++;
            digits++;
        }
        if (digits is 0 or > 5 || i >= data.Length || data[i] != 0) return false;
        i++;
        int zeros = 0;
        while (i < data.Length && data[i] == 0 && zeros < 8) { i++; zeros++; }
        if (i + 2 >= data.Length || data[i] != 0x80) return false;
        anchor = i;
        return true;
    }

    private static bool IsPrintable(byte b) => b is >= 0x20 and <= 0x7E;

    private static int U16(byte[] data, int at) => at + 1 < data.Length ? data[at] | (data[at + 1] << 8) : 0;
}
