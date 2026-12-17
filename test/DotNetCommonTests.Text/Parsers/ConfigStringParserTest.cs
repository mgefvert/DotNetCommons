using DotNetCommons.Text.Parsers;

namespace DotNetCommonTests.Text.Parsers;

[TestClass]
public class ConfigStringParserTest
{
    [TestMethod]
    public void Parse_Works()
    {
        var cfg = new ConfigStringParser(allowSpacesInKeywords: true).Parse(
            "Data Source=MYSERVER;Initial Catalog=A_DATABASE;Provider=SQLNCLI11.1;Integrated Security=SSPI;Auto Translate=false;");

        Assert.HasCount(5, cfg);
        Assert.AreEqual("MYSERVER", cfg["Data Source"]);
        Assert.AreEqual("A_DATABASE", cfg["Initial Catalog"]);
        Assert.AreEqual("SQLNCLI11.1", cfg["Provider"]);
        Assert.AreEqual("SSPI", cfg["Integrated Security"]);
        Assert.AreEqual("false", cfg["Auto Translate"]);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Parse_SkipsEmptyEntriesAndKeepsQuotedSegments(bool allowSpaces)
    {
        var cfg = new ConfigStringParser(allowSpacesInKeywords: allowSpaces).Parse(
            """;;a=pre"one;two"post; ;b=2;""");

        Assert.HasCount(2, cfg);
        Assert.AreEqual("preone;twopost", cfg["a"]);
        Assert.AreEqual("2", cfg["b"]);
    }

    [TestMethod]
    public void Parse_MatchesCompleteCustomSeparator()
    {
        var cfg = new ConfigStringParser("||", allowSingleKeywords: true).Parse(
            """||a=x|y||b="x||y"||flag||""");

        Assert.HasCount(3, cfg);
        Assert.AreEqual("x|y", cfg["a"]);
        Assert.AreEqual("x||y", cfg["b"]);
        Assert.AreEqual("true", cfg["flag"]);
    }

    [TestMethod]
    public void Parse_WithQuotes_Works()
    {
        var cfg = new ConfigStringParser(allowSpacesInKeywords: true).Parse(
            "Data Source=MYSERVER\\Instance;Initial Catalog=MyDatabase;Integrated Security=True;Connect Timeout=30;" +
            "Application Name=\"SSIS-execute spRunBatchJob-{C7786B48-1383-1111-2222-22747007DC66}02\\Integration Daily\";");

        Assert.AreEqual("MYSERVER\\Instance", cfg["Data Source"]);
        Assert.AreEqual("MyDatabase", cfg["Initial Catalog"]);
        Assert.AreEqual("True", cfg["Integrated Security"]);
        Assert.AreEqual("30", cfg["Connect Timeout"]);
        Assert.AreEqual("SSIS-execute spRunBatchJob-{C7786B48-1383-1111-2222-22747007DC66}02\\Integration Daily", cfg["Application Name"]);
    }

    [TestMethod]
    public void Parse_WithQuotesAndSemicolons_Works()
    {
        var cfg = new ConfigStringParser(allowSpacesInKeywords: true).Parse(
            "Provider=Microsoft.Jet.OLEDB.4.0;Data Source=\\\\myserver\\temp\\exports.xls;Extended Properties=\"Excel 8.0;HDR=YES\";");

        Assert.AreEqual("Microsoft.Jet.OLEDB.4.0", cfg["Provider"]);
        Assert.AreEqual("\\\\myserver\\temp\\exports.xls", cfg["Data Source"]);
        Assert.AreEqual("Excel 8.0;HDR=YES", cfg["Extended Properties"]);
    }
}
