using DotNetCommons.Text.Parsers;

namespace DotNetCommonTests.Text.Parsers;

[TestClass]
public class ApacheLogParserTest
{
    private readonly string[] _testData =
    {
        "::1 - - [13/Mar/2017:06:53:46 +0100] \"OPTIONS * HTTP/1.0\" 200 125 \"-\" \"Apache/2.4.7 (Ubuntu) PHP/5.5.9-1ubuntu4.5 (internal dummy connection)\"",
        "54.246.180.28 - - [13/Mar/2017:06:54:28 +0100] \"GET / HTTP/1.1\" 301 464 \"-\" \"Mozilla/5.0 (Windows NT 6.1; WOW64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/38.0.2125.104 Safari/537.36\"",
        "54.246.180.28 - - [13/Mar/2017:06:54:28 +0100] \"GET /login.php?referer=kund.bebetteronline.com%2F HTTP/1.1\" 200 2753 \"-\" \"Mozilla/5.0 (Windows NT 6.1; WOW64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/38.0.2125.104 Safari/537.36\"",
        "80.252.216.250 - - [13/Mar/2017:10:01:29 +0100] \"POST /ajax.php?type=editReport HTTP/1.1\" 200 416 \"http://kund.bebetteronline.com/editReport.php?siteId=1306&customerId=3689\" \"Mozilla/5.0 (Macintosh; Intel Mac OS X 10_11_6) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36\""
    };

    [TestMethod]
    public void Test()
    {
        var logs = _testData.Select(ApacheLogParser.Parse).ToList();

        Assert.HasCount(4, logs);
        var first = logs[0];
        Assert.IsNotNull(first);
        Assert.AreEqual("::1", first.IP.ToString());
        Assert.AreEqual("OPTIONS", first.Method);
        Assert.AreEqual("HTTP/1.0", first.Protocol);
        Assert.AreEqual("-", first.Referer);
        Assert.AreEqual(200, first.ResponseCode);
        Assert.AreEqual(125, first.ResponseLength);
        Assert.AreEqual("2017-03-13 05:53:46", first.Time?.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss"));
        Assert.AreEqual("*", first.Url);
        Assert.AreEqual("Apache/2.4.7 (Ubuntu) PHP/5.5.9-1ubuntu4.5 (internal dummy connection)", first.UserAgent);
        Assert.AreEqual("-", first.UserName);
    }

    [TestMethod]
    [DataRow("\"-\" 200 125 \"-\" \"Agent\"")]
    [DataRow("\"GET / HTTP/1.1\" abc 125 \"-\" \"Agent\"")]
    [DataRow("\"GET / HTTP/1.1\" 200 125 \"-\" \"Agent")]
    public void MalformedFields_ReturnNull(string fields)
    {
        var entry = ApacheLogParser.Parse("::1 - - [13/Mar/2017:06:53:46 +0100] " + fields);

        Assert.IsNull(entry);
    }

    [TestMethod]
    public void EscapedQuoteAndMissingResponseLength_AreParsed()
    {
        var entry = ApacheLogParser.Parse(
            """::1 - - [13/Mar/2017:06:53:46 +0100] "GET / HTTP/1.1" 200 - "" "An \"agent\"" """);

        Assert.IsNotNull(entry);
        Assert.AreEqual("An \"agent\"", entry.UserAgent);
        Assert.AreEqual("", entry.Referer);
        Assert.IsNull(entry.ResponseLength);
    }

    [TestMethod]
    public void SpeedTest()
    {
        var t0 = DateTime.Now;

        var c = 0;
        for (var i = 0; i < 5000; i++)
        {
            foreach (var line in _testData)
            {
                ApacheLogParser.Parse(line);
                c++;
            }
        }

        Console.WriteLine($"{c} lines analyzed in {(DateTime.Now - t0).TotalMilliseconds:N2} ms");
    }
}
