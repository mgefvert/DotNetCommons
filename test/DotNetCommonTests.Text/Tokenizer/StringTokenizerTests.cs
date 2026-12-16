using DotNetCommons.Text.Tokenizer;
using FluentAssertions;

namespace DotNetCommonTests.Text.Tokenizer;

[TestClass]
public class StringTokenizerTests
{
    private enum Token
    {
        None,
        Text,
        LongText,
        Equals,
        EndStatement,
        EndOfLine,
        OpenBrace,
        CloseBrace,
        Comment,
        Keyword
    }

    private StringTokenizer<Token> _tokenizer = null!;

    [TestInitialize]
    public void Setup()
    {
        _tokenizer = new StringTokenizer<Token>(
            new EndOfLine<Token>(Token.EndOfLine, new StringDefinitions().Add("\r\n", "\r", "\n"), true),
            new Characters<Token>(Token.Text, false).Add(TokenMode.Letter, TokenMode.Digit),
            new Characters<Token>(Token.None, true).Add(TokenMode.Whitespace),
            new Strings<Token>(Token.Keyword, "include", false),
            new Strings<Token>(Token.Keyword, "location", false),
            new Strings<Token>(Token.Keyword, "job", false),
            new Strings<Token>(Token.Keyword, "map", false),
            new Strings<Token>(Token.Keyword, "memory", false),
            new Strings<Token>(Token.Equals, "=", false),
            new Strings<Token>(Token.OpenBrace, "{", false),
            new Strings<Token>(Token.CloseBrace, "}", false),
            new Strings<Token>(Token.EndStatement, ";", false),
            new Section<Token>(Token.Text, "\"", new StringDefinitions().Add("\"").IncludeEOL(), false, false),
            new Section<Token>(Token.LongText, "\"\"\"", "\"\"\"", false, false),
            new Section<Token>(Token.Comment, "//", new StringDefinitions().IncludeEOL(), false, true),
            new Section<Token>(Token.Comment, "/*", "*/", false, true)
        );
    }

    private static void Verify(Token<Token> token, Token id, string? text, string? insideText, int line, int col)
    {
        token.Id.Should().Be(id);
        token.Text.Should().Be(text);
        if (insideText != null)
            token.InsideText.Should().Be(insideText);
        token.Line.Should().Be(line);
        token.Column.Should().Be(col);
    }

    [TestMethod]
    public void HelloWorld_Works()
    {
        var stream = _tokenizer.Tokenize("Hello world");

        stream.Count.Should().Be(2);
        Verify(stream[0], Token.Text, "Hello", "Hello", 1, 1);
        Verify(stream[1], Token.Text, "world", "world", 1, 7);
    }

    [TestMethod]
    public void KeywordInMiddle_Works()
    {
        var stream = _tokenizer.Tokenize("testmap");

        stream.Count.Should().Be(1);
        Verify(stream[0], Token.Text, "testmap", "testmap", 1, 1);
    }

    [TestMethod]
    public void MultiLineComments_Work()
    {
        var stream = _tokenizer.Tokenize(@"hey /* Comment goes here
and ends here */ bonk");

        stream.Count.Should().Be(2);
        Verify(stream[0], Token.Text, "hey", "hey", 1, 1);
        Verify(stream[1], Token.Text, "bonk", "bonk", 2, 18);
    }

    [TestMethod]
    public void SingleLineComments_Work()
    {
        var stream = _tokenizer.Tokenize(@"hey // Comment goes here
bonk");

        stream.Count.Should().Be(2);
        Verify(stream[0], Token.Text, "hey", "hey", 1, 1);
        Verify(stream[1], Token.Text, "bonk", "bonk", 2, 1);
    }

    [TestMethod]
    public void VarAssignment_Works()
    {
        var stream = _tokenizer.Tokenize("user=\"Hello world!\"");

        stream.Count.Should().Be(3);
        Verify(stream[0], Token.Text, "user", "user", 1, 1);
        Verify(stream[1], Token.Equals, "=", "=", 1, 5);
        Verify(stream[2], Token.Text, "\"Hello world!\"", "Hello world!", 1, 6);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EmptySection_HasEmptyInsideText(bool takesTokens)
    {
        var tokenizer = new StringTokenizer<Token>(new Section<Token>(Token.Text, "[", "]", takesTokens, false));

        var token = tokenizer.Tokenize("[]").Should().ContainSingle().Subject;

        Verify(token, Token.Text, "[]", "", 1, 1);
        token.Section.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow("[", false)]
    [DataRow("[", true)]
    [DataRow("[abc", false)]
    [DataRow("[abc", true)]
    public void MissingSectionCloser_ReportsOpeningLocation(string section, bool takesTokens)
    {
        var tokenizer = new StringTokenizer<Token>(
            new Characters<Token>(Token.None, true).Add(TokenMode.Whitespace),
            new Characters<Token>(Token.Text, false).Add(TokenMode.Letter),
            new Section<Token>(Token.Text, "[", "]", takesTokens, false));
        var input = " \r\n  " + section;

        var error = Assert.ThrowsExactly<StringTokenizerException>(() => tokenizer.Tokenize(input));

        error.SourceText.Should().Be(input);
        error.Position.Should().Be(5);
        error.Line.Should().Be(2);
        error.Column.Should().Be(3);
        tokenizer.Tokenize("[]").Should().ContainSingle();
    }

    [TestMethod]
    [DataRow("\r\n")]
    [DataRow("\r")]
    [DataRow("\n")]
    [DataRow("<eol>")]
    public void ExplicitLineEndings_InterruptWhitespaceAndAdvanceLocations(string newline)
    {
        var tokenizer = new StringTokenizer<Token>(
            new Characters<Token>(Token.None, true).Add(TokenMode.Whitespace),
            new EndOfLine<Token>(Token.EndOfLine, newline, false),
            new Characters<Token>(Token.Text, false).Add(TokenMode.Letter));

        var stream = tokenizer.Tokenize("a " + newline + "b");

        stream.Should().HaveCount(3);
        Verify(stream[1], Token.EndOfLine, newline, newline, 1, 3);
        Verify(stream[2], Token.Text, "b", "b", 2, 1);
    }

    [TestMethod]
    public void LineComment_CanEndAtEof()
    {
        var stream = _tokenizer.Tokenize("hello // last line");

        Verify(stream.Should().ContainSingle().Subject, Token.Text, "hello", "hello", 1, 1);
    }

    [TestMethod]
    public void LegacyEscape_PreservesSourceTextAndCountsBothCharacters()
    {
        var tokenizer = new StringTokenizer<Token>(
            new Escape<Token>('\\'),
            new Section<Token>(Token.LongText, "[", "]", false, false),
            new Characters<Token>(Token.Text, false).Add(TokenMode.Letter),
            new Strings<Token>(Token.Equals, "=", false));

        var stream = tokenizer.Tokenize("""[a\]b]a\b=""");

        stream.Should().HaveCount(3);
        Verify(stream[0], Token.LongText, """[a\]b]""", "a]b", 1, 1);
        Verify(stream[1], Token.Text, """a\b""", "ab", 1, 7);
        Verify(stream[2], Token.Equals, "=", "=", 1, 10);
    }

    [TestMethod]
    public void LegacyCharacterRun_KeepsItsPrecedenceOverLiterals()
    {
        var tokenizer = new StringTokenizer<Token>(
            new Characters<Token>(Token.Text, false).Add(TokenMode.Letter, TokenMode.Symbols),
            new Strings<Token>(Token.Equals, "=", false));

        Verify(tokenizer.Tokenize("a=b").Should().ContainSingle().Subject, Token.Text, "a=b", "a=b", 1, 1);
    }

    [TestMethod]
    public void FluentRules_MatchWholeKeywordsLongestLiteralsAndEscapedQuotes()
    {
        var tokenizer = StringTokenizer<Token>.Configure()
            .SkipWhitespace()
            .Identifier(Token.Text, char.IsLetter, char.IsLetterOrDigit)
            .Keyword(Token.Keyword, "include")
            .Literal(Token.Equals, "=")
            .Literal(Token.EndStatement, "=>")
            .Quoted(Token.LongText, '"', escape: '\\')
            .SkipLineComment("//")
            .Build();

        var stream = tokenizer.Tokenize("include \"a\\\"b.conf\"=>includedFile // trailing comment\r\nnext");

        stream.Should().HaveCount(5);
        Verify(stream[0], Token.Keyword, "include", "include", 1, 1);
        Verify(stream[1], Token.LongText, "\"a\\\"b.conf\"", "a\"b.conf", 1, 9);
        Verify(stream[2], Token.EndStatement, "=>", "=>", 1, 20);
        Verify(stream[3], Token.Text, "includedFile", "includedFile", 1, 22);
        Verify(stream[4], Token.Text, "next", "next", 2, 1);
    }

    [TestMethod]
    public void FluentSections_CaptureChildrenAndTrackNewlines()
    {
        var tokenizer = StringTokenizer<Token>.Configure()
            .SkipWhitespace()
            .Characters(Token.Text, char.IsLetter)
            .TokenizedSection(Token.OpenBrace, "{", "}")
            .RawSection(Token.LongText, "[", "]")
            .Build();

        var token = tokenizer.Tokenize("{a{b}\r\n[c\nd]e}").Should().ContainSingle().Subject;

        Verify(token, Token.OpenBrace, "{a{b}\r\n[c\nd]e}", "a{b}\r\n[c\nd]e", 1, 1);
        token.Section.Should().HaveCount(4);
        Verify(token.Section[1].Section.Should().ContainSingle().Subject, Token.Text, "b", "b", 1, 4);
        Verify(token.Section[2], Token.LongText, "[c\nd]", "c\nd", 2, 1);
        Verify(token.Section[3], Token.Text, "e", "e", 3, 3);
    }

    [TestMethod]
    public void FluentBuild_SnapshotsRulesAndValidatesKeywordsAndLiterals()
    {
        var builder = StringTokenizer<Token>.Configure()
            .Identifier(Token.Text, char.IsLetter, char.IsLetterOrDigit);
        var before = builder.Build();
        var after = builder.Keyword(Token.Keyword, "map").Literal(Token.Equals, "=").Build();

        before.Tokenize("map").Should().ContainSingle().Which.Id.Should().Be(Token.Text);
        after.Tokenize("map").Should().ContainSingle().Which.Id.Should().Be(Token.Keyword);
        Assert.ThrowsExactly<ArgumentException>(() => builder.RawSection(Token.Text, "=", "]"));
        Assert.ThrowsExactly<ArgumentException>(() => builder.Literal(Token.Text, ""));
        Assert.ThrowsExactly<InvalidOperationException>(() => builder.Keyword(Token.Keyword, "1map").Build());
    }

    [TestMethod]
    public async Task ConcurrentCalls_KeepIndependentInputsAndPositions()
    {
        using var barrier = new Barrier(2);
        var tokenizer = StringTokenizer<Token>.Configure()
            .SkipWhitespace()
            .Identifier(Token.Text, c => char.IsLetter(c) && barrier.SignalAndWait(TimeSpan.FromSeconds(5)),
                char.IsLetter)
            .Build();

        var first = Task.Factory.StartNew(() => tokenizer.Tokenize("alpha"), TaskCreationOptions.LongRunning);
        var second = Task.Factory.StartNew(() => tokenizer.Tokenize("\r\n beta"), TaskCreationOptions.LongRunning);
        var results = await Task.WhenAll(first, second);

        Verify(results[0].Should().ContainSingle().Subject, Token.Text, "alpha", "alpha", 1, 1);
        Verify(results[1].Should().ContainSingle().Subject, Token.Text, "beta", "beta", 2, 2);
    }
}
