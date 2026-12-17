using DotNetCommons.Text;

namespace DotNetCommonTests.Text;

[TestClass]
public class NaturalSortComparerTests
{
    [TestMethod]
    [DataRow("file9223372036854775808", "file2", 1)]
    [DataRow("file184467440737095516161", "file184467440737095516162", -1)]
    [DataRow("file00001", "file1x", -1)]
    [DataRow("file\u0662", "file10", -1)]
    [DataRow("file\U0001D7D9", "file2", -1)]
    public void Compare_LongAndUnicodeNumbers(string left, string right, int expected)
    {
        var comparer = new NaturalSortComparer(true);

        Assert.AreEqual(expected, Math.Sign(comparer.Compare(left, right)));
        Assert.AreEqual(-expected, Math.Sign(comparer.Compare(right, left)));
    }

    [TestMethod]
    public void Compare_MixedDigitScriptsAndTextUseAConsistentOrder()
    {
        var comparer = new NaturalSortComparer(true);
        var sorted = new[] { "2000", "\u0661", "A" }.OrderBy(x => x, comparer).ToArray();

        CollectionAssert.AreEqual(new[] { "\u0661", "2000", "A" }, sorted);
        Assert.AreEqual(-1, Math.Sign(comparer.Compare("\u0661", "A")));
    }

    private readonly NaturalSortComparer _comparerIc = new(false);
    private readonly NaturalSortComparer _comparerCs = new(true);

    private static int Normalize(int x) => x == 0 ? 0 : (x > 0 ? 1 : -1);

    [TestMethod]
    [DataRow("file1", "file2", -1)]
    [DataRow("file10", "file2", 1)]
    [DataRow("file1", "file01", -1)] // Leading zeros, considered equal numerically, but file01 is longer
    [DataRow("File1", "file1", 0)]  // Case-insensitive
    [DataRow("a10", "a2", 1)]
    [DataRow("a", "a1", -1)]
    [DataRow("a1", "a", 1)]
    [DataRow("a1b", "a1B", 0)]      // Case-insensitive text block
    [DataRow("item20", "item3", 1)]
    [DataRow("img12.png", "img2.png", 1)]
    [DataRow("abc", "abc", 0)]
    [DataRow("", "", 0)]
    [DataRow(null, "a", -1)]
    [DataRow("a", null, 1)]
    [DataRow(null, null, 0)]
    public void Compare_CaseInsensitive(string a, string b, int expectedSign)
    {
        var result = _comparerIc.Compare(a, b);
        Assert.AreEqual(expectedSign, Normalize(result));
    }

    [TestMethod]
    [DataRow("file1", "file2", -1)]
    [DataRow("file10", "file2", 1)]
    [DataRow("file1", "file01", -1)] // Leading zeros, considered equal numerically, but file01 is longer
    [DataRow("File1", "file1", -1)]   // Case-sensitive
    [DataRow("a10", "a2", 1)]
    [DataRow("a", "a1", -1)]
    [DataRow("a1", "a", 1)]
    [DataRow("a1b", "a1B", 1)]      // Case-insensitive text block
    [DataRow("item20", "item3", 1)]
    [DataRow("img12.png", "img2.png", 1)]
    [DataRow("abc", "abc", 0)]
    [DataRow("", "", 0)]
    [DataRow(null, "a", -1)]
    [DataRow("a", null, 1)]
    [DataRow(null, null, 0)]
    public void Compare_CaseSensitive(string a, string b, int expectedSign)
    {
        var result = _comparerCs.Compare(a, b);
        Assert.AreEqual(expectedSign, Normalize(result));
    }

    [TestMethod]
    public void Sorts_List_CS_Correctly()
    {
        var list = new List<string>
        {
            "file1", "file10", "file2", "file20", "file11a", "file11", "File01b", "file01A"
        };

        list.Sort(_comparerCs);

        var expected = new List<string>
        {
            "File01b", "file1", "file01A", "file2", "file10", "file11", "file11a", "file20"
        };

        CollectionAssert.AreEqual(expected, list);
    }

    [TestMethod]
    public void Sorts_List_IC_Correctly()
    {
        var list = new List<string>
        {
            "file1", "file10", "file2", "file20", "file11a", "file11", "File01b", "file01A"
        };

        list.Sort(_comparerIc);

        var expected = new List<string>
        {
            "file1", "file01A", "File01b", "file2", "file10", "file11", "file11a", "file20"
        };

        CollectionAssert.AreEqual(expected, list);
    }
}
