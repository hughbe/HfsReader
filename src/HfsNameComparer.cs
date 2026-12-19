using MacTypes;

namespace HfsReader;

/// <summary>
/// Compares names in the order HFS sorts its catalog B-tree: Mac OS Roman text compared without regard to case, with
/// accented letters sorting after their unaccented forms and shorter names before longer names they begin.
/// </summary>
/// <remarks>
/// Each byte maps to a sort weight. Bytes that are not equal compare by weight, so <c>a</c> and <c>A</c> compare equal
/// and <c>&#xE9;</c> sorts just after <c>E</c>. When one name is the start of the other, the shorter sorts first. The
/// weights are those of <c>FastRelString</c> in Apple's HFS file system code
/// (<see href="https://github.com/apple-oss-distributions/hfs/blob/main/core/UCStringCompareData.h"/>).
/// </remarks>
public sealed class HfsNameComparer : IComparer<Str31>, IEqualityComparer<Str31>
{
    /// <summary>
    /// Gets the comparer.
    /// </summary>
    public static HfsNameComparer Instance { get; } = new();

    private HfsNameComparer()
    {
    }

    /// <summary>
    /// Compares two names in HFS catalog order.
    /// </summary>
    /// <param name="x">The first name.</param>
    /// <param name="y">The second name.</param>
    /// <returns>A negative number if <paramref name="x"/> sorts first, 0 if they sort the same, and a positive number
    /// if <paramref name="y"/> sorts first.</returns>
    public int Compare(Str31 x, Str31 y) => Compare(x.Bytes, y.Bytes);

    /// <summary>
    /// Compares two names, given as Mac OS Roman bytes without a length byte, in HFS catalog order.
    /// </summary>
    /// <param name="x">The first name.</param>
    /// <param name="y">The second name.</param>
    /// <returns>A negative number if <paramref name="x"/> sorts first, 0 if they sort the same, and a positive number
    /// if <paramref name="y"/> sorts first.</returns>
    public static int Compare(ReadOnlySpan<byte> x, ReadOnlySpan<byte> y)
    {
        ReadOnlySpan<ushort> weights = SortWeights;
        int length = Math.Min(x.Length, y.Length);
        for (int i = 0; i < length; i++)
        {
            byte a = x[i];
            byte b = y[i];
            if (a != b)
            {
                int difference = weights[a] - weights[b];
                if (difference != 0)
                {
                    return difference;
                }
            }
        }

        return x.Length - y.Length;
    }

    /// <summary>
    /// Determines whether two names sort the same in HFS catalog order, as a catalog lookup matches them.
    /// </summary>
    /// <param name="x">The first name.</param>
    /// <param name="y">The second name.</param>
    /// <returns><see langword="true"/> if the names sort the same; otherwise, <see langword="false"/>.</returns>
    public bool Equals(Str31 x, Str31 y) => Compare(x.Bytes, y.Bytes) == 0;

    /// <summary>
    /// Returns a hash code that is the same for names that sort the same in HFS catalog order.
    /// </summary>
    /// <param name="obj">The name.</param>
    /// <returns>The hash code.</returns>
    public int GetHashCode(Str31 obj)
    {
        ReadOnlySpan<ushort> weights = SortWeights;
        var hash = new HashCode();
        foreach (byte b in obj.Bytes)
        {
            hash.Add(weights[b]);
        }

        return hash.ToHashCode();
    }

    // The sort weight of each Mac OS Roman byte. For a letter, the high byte is the capital letter it sorts with and
    // the low byte orders its accented forms after it; other bytes weigh their own value times 256.
    private static ReadOnlySpan<ushort> SortWeights =>
    [
        0x0000, 0x0100, 0x0200, 0x0300, 0x0400, 0x0500, 0x0600, 0x0700, 0x0800, 0x0900, 0x0A00, 0x0B00, 0x0C00, 0x0D00, 0x0E00, 0x0F00,  // 0x00
        0x1000, 0x1100, 0x1200, 0x1300, 0x1400, 0x1500, 0x1600, 0x1700, 0x1800, 0x1900, 0x1A00, 0x1B00, 0x1C00, 0x1D00, 0x1E00, 0x1F00,  // 0x10
        0x2000, 0x2100, 0x2200, 0x2300, 0x2400, 0x2500, 0x2600, 0x2700, 0x2800, 0x2900, 0x2A00, 0x2B00, 0x2C00, 0x2D00, 0x2E00, 0x2F00,  // 0x20
        0x3000, 0x3100, 0x3200, 0x3300, 0x3400, 0x3500, 0x3600, 0x3700, 0x3800, 0x3900, 0x3A00, 0x3B00, 0x3C00, 0x3D00, 0x3E00, 0x3F00,  // 0x30
        0x4000, 0x4100, 0x4200, 0x4300, 0x4400, 0x4500, 0x4600, 0x4700, 0x4800, 0x4900, 0x4A00, 0x4B00, 0x4C00, 0x4D00, 0x4E00, 0x4F00,  // 0x40
        0x5000, 0x5100, 0x5200, 0x5300, 0x5400, 0x5500, 0x5600, 0x5700, 0x5800, 0x5900, 0x5A00, 0x5B00, 0x5C00, 0x5D00, 0x5E00, 0x5F00,  // 0x50
        0x4180, 0x4100, 0x4200, 0x4300, 0x4400, 0x4500, 0x4600, 0x4700, 0x4800, 0x4900, 0x4A00, 0x4B00, 0x4C00, 0x4D00, 0x4E00, 0x4F00,  // 0x60
        0x5000, 0x5100, 0x5200, 0x5300, 0x5400, 0x5500, 0x5600, 0x5700, 0x5800, 0x5900, 0x5A00, 0x7B00, 0x7C00, 0x7D00, 0x7E00, 0x7F00,  // 0x70
        0x4108, 0x410C, 0x4310, 0x4502, 0x4E0A, 0x4F08, 0x5508, 0x4182, 0x4104, 0x4186, 0x4108, 0x410A, 0x410C, 0x4310, 0x4502, 0x4584,  // 0x80
        0x4586, 0x4588, 0x4982, 0x4984, 0x4986, 0x4988, 0x4E0A, 0x4F82, 0x4F84, 0x4F86, 0x4F08, 0x4F0A, 0x5582, 0x5584, 0x5586, 0x5508,  // 0x90
        0xA000, 0xA100, 0xA200, 0xA300, 0xA400, 0xA500, 0xA600, 0x5382, 0xA800, 0xA900, 0xAA00, 0xAB00, 0xAC00, 0xAD00, 0x4114, 0x4F0E,  // 0xA0
        0xB000, 0xB100, 0xB200, 0xB300, 0xB400, 0xB500, 0xB600, 0xB700, 0xB800, 0xB900, 0xBA00, 0x4192, 0x4F92, 0xBD00, 0x4114, 0x4F0E,  // 0xB0
        0xC000, 0xC100, 0xC200, 0xC300, 0xC400, 0xC500, 0xC600, 0x2206, 0x2208, 0xC900, 0x2000, 0x4104, 0x410A, 0x4F0A, 0x4F14, 0x4F14,  // 0xC0
        0xD000, 0xD100, 0x2202, 0x2204, 0x2702, 0x2704, 0xD600, 0xD700, 0x5988, 0xD900, 0xDA00, 0xDB00, 0xDC00, 0xDD00, 0xDE00, 0xDF00,  // 0xD0
        0xE000, 0xE100, 0xE200, 0xE300, 0xE400, 0xE500, 0xE600, 0xE700, 0xE800, 0xE900, 0xEA00, 0xEB00, 0xEC00, 0xED00, 0xEE00, 0xEF00,  // 0xE0
        0xF000, 0xF100, 0xF200, 0xF300, 0xF400, 0xF500, 0xF600, 0xF700, 0xF800, 0xF900, 0xFA00, 0xFB00, 0xFC00, 0xFD00, 0xFE00, 0xFF00,  // 0xF0
    ];
}
