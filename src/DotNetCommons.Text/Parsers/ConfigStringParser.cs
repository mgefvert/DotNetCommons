using DotNetCommons.Text.Tokenizer;
using System.Text;

// ReSharper disable UnusedMember.Global

namespace DotNetCommons.Text.Parsers;

/// <summary>
/// Class that captures configuration strings on the format of "key=value; key=value", handles quoted strings as part of the value.
/// </summary>
public class ConfigStringParser
{
    private readonly bool _allowSingleKeywords;

    public enum Token
    {
        Whitespace,
        Text,
        Separator,
        Quote,
        Equal
    }

    private readonly StringTokenizer<Token> _tokenizer;

    public ConfigStringParser(string separator = ";", bool allowSingleKeywords = false, bool allowSpacesInKeywords = false)
    {
        _allowSingleKeywords = allowSingleKeywords;

        var builder = StringTokenizer<Token>.Configure()
            .Literal(Token.Separator, separator)
            .Characters(Token.Text, c => char.IsLetterOrDigit(c) || char.IsPunctuation(c) ||
                                         char.IsSymbol(c) || (allowSpacesInKeywords && char.IsWhiteSpace(c)));
        if (separator != "=")
            builder.Literal(Token.Equal, "=");
        if (separator != "\"")
            builder.Quoted(Token.Quote, '"');
        if (!allowSpacesInKeywords)
            builder.Characters(Token.Whitespace, c => c == ' ', discard: true);

        _tokenizer = builder.Build();
    }

    public Dictionary<string, string> Parse(string text)
    {
        var tokens = _tokenizer.Tokenize(text);

        var result = new Dictionary<string, string>();
        var items = tokens.Split(Token.Separator);
        foreach (var item in items)
        {
            if (item.Count == 0 ||
                (item.Count == 1 && item[0].Id == Token.Text && string.IsNullOrWhiteSpace(item[0].Text)))
                continue;

            var key = item.Consume(false, Token.Text);
            if (key == null)
                continue;

            if (!item.Any())
            {
                if (_allowSingleKeywords && key.Text.IsSet())
                    result[key.Text] = "true";
                else if (!_allowSingleKeywords)
                    throw new StringTokenizerException($"Invalid keyword in text at {key.Line}:{key.Column}");
                continue;
            }
            
            item.Consume(true, Token.Equal);

            var sb = new StringBuilder();
            foreach (var token in item.ConsumeAll(Token.Text, Token.Quote))
                sb.Append(token.InsideText);

            if (!string.IsNullOrEmpty(key.Text))
                result[key.Text] = sb.ToString();
        }

        return result;
    }
}
