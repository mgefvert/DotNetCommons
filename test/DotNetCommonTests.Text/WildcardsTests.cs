using DotNetCommons.Text;

namespace DotNetCommonTests.Text;

[TestClass]
public class WildcardsTests
{
    [TestMethod]
    [DataRow("readme.txt", "readme.txt", true)]
    [DataRow("readme.txt", "readme.txt\n", false)]
    [DataRow("readme.*", "readme.txt\n", true)]
    [DataRow("readme.???", "readme.txt\n", false)]
    public void Match_RequiresTheEntireInput(string pattern, string input, bool expected)
    {
        Assert.AreEqual(expected, Wildcards.Match(pattern, input));
    }
}
