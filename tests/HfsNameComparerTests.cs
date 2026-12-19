using MacTypes;

namespace HfsReader.Tests;

public class HfsNameComparerTests
{
    [Theory]
    // Case is ignored.
    [InlineData("Icon", "ICON", 0)]
    [InlineData("readme", "README", 0)]
    // Pairs that sample catalogs store in this order, which byte order reverses.
    [InlineData("app.c", "APPLMAIN.i", -1)]
    [InlineData("Installer", "IWEm", -1)]
    [InlineData("readme", "System Folder", -1)]
    [InlineData("Macintosh Easy Open", "MacTCP", -1)]
    [InlineData("SCSI Driver main", "SCSI Driver Mgmt", -1)]
    // A name sorts before a longer name it begins.
    [InlineData("Icon", "ICONS", -1)]
    [InlineData("", "a", -1)]
    // Accented letters sort after the unaccented letter and before the next one.
    [InlineData("e", "\u00E9", -1)]
    [InlineData("\u00E9", "f", -1)]
    [InlineData("E", "\u00C9", -1)]
    // The non-breaking space sorts the same as a space.
    [InlineData("a b", "a\u00A0b", 0)]
    public void Compare_ReturnsCatalogOrder(string x, string y, int expectedSign)
    {
        var a = Str31.FromString(x);
        var b = Str31.FromString(y);

        Assert.Equal(expectedSign, Math.Sign(HfsNameComparer.Instance.Compare(a, b)));
        Assert.Equal(-expectedSign, Math.Sign(HfsNameComparer.Instance.Compare(b, a)));
        Assert.Equal(expectedSign, Math.Sign(HfsNameComparer.Compare(a.Bytes, b.Bytes)));
        Assert.Equal(expectedSign == 0, HfsNameComparer.Instance.Equals(a, b));
        if (expectedSign == 0)
        {
            Assert.Equal(HfsNameComparer.Instance.GetHashCode(a), HfsNameComparer.Instance.GetHashCode(b));
        }
    }

    [Fact]
    public void Compare_Sort_PutsNamesInCatalogOrder()
    {
        var names = new[] { "MacTCP", "about", "Zebra", "\u00C4pfel", "Apple", "apple pie", "\u00E9t\u00E9", "Eta", "Ezra" };
        var sorted = names.Select(name => Str31.FromString(name)).Order(HfsNameComparer.Instance).Select(n => n.ToString()).ToArray();

        // "\u00E9t\u00E9" sorts after "Ezra" because its first letter is an accented E, which sorts after every unaccented E.
        Assert.Equal(["about", "Apple", "apple pie", "\u00C4pfel", "Eta", "Ezra", "\u00E9t\u00E9", "MacTCP", "Zebra"], sorted);
    }
}
