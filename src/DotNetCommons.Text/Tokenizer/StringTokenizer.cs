using System.Text;

namespace DotNetCommons.Text.Tokenizer;

/// <summary>
/// Divides a source string into tokens. Separate calls can scan concurrently when matching rules are stable.
/// </summary>
public class StringTokenizer<T> where T : struct, Enum
{
    private record LiteralMatch(string Text, Definition<T> Definition);

    private readonly record struct SectionEnd(StringDefinitions? Legacy, string? Literal, bool LineComment)
    {
        public bool AllowsEndOfInput => LineComment || Legacy is { EndOfLine: true, Strings.Count: 0 };
    }

    private readonly Definition<T>[] _characters;
    private readonly HashSet<char> _escapeChars;
    private readonly ILookup<char, LiteralMatch> _literals;
    private readonly StringDefinitions _lineEndings;
    private readonly ILookup<char, string> _customLineEndings;
    private readonly Dictionary<string, Definition<T>>? _keywords;

    /// <summary>
    /// Creates a tokenizer from legacy definitions in registration order.
    /// </summary>
    public StringTokenizer(params Definition<T>[] definitions) : this(definitions, null)
    {
    }

    internal StringTokenizer(Definition<T>[] definitions, Dictionary<string, Definition<T>>? keywords)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        _keywords = keywords;
        _characters = definitions.Where(d => d is Characters<T> or CharacterRule<T>).ToArray();
        _escapeChars = definitions.OfType<Escape<T>>().Select(d => d.EscapeChar).ToHashSet();
        _literals = definitions.SelectMany<Definition<T>, LiteralMatch>(d => d switch
            {
                Strings<T> strings => strings.Texts.Strings.Select(s => new LiteralMatch(s, d)),
                LiteralRule<T> literal => [new LiteralMatch(literal.Text, d)],
                null => throw new ArgumentException("A token definition cannot be null.", nameof(definitions)),
                _ => []
            })
            .OrderByDescending(match => match.Text?.Length)
            .ToLookup(match => string.IsNullOrEmpty(match.Text)
                ? throw new ArgumentException("A token literal cannot be empty.", nameof(definitions))
                : match.Text[0]);

        var customLineEndings = definitions.OfType<EndOfLine<T>>()
            .SelectMany(d => d.Texts.Strings).Except(["\r\n", "\r", "\n"])
            .OrderByDescending(s => s.Length).ToArray();
        _lineEndings = new StringDefinitions().Add("\r\n", "\r", "\n").Add(customLineEndings);
        _customLineEndings = customLineEndings.ToLookup(s => s[0]);
    }

    public static StringTokenizerBuilder<T> Configure() => new();

    /// <summary>
    /// Parses a string into tokens. Lines and columns start at one and columns count UTF-16 code units.
    /// </summary>
    public TokenList<T> Tokenize(string text) =>
        string.IsNullOrEmpty(text) ? [] : new Scan(this, text).ReadTokens();

    private sealed class Scan(StringTokenizer<T> tokenizer, string source)
    {
        private int _position;
        private int _line = 1;
        private int _column = 1;
        private int _lineEndingEnd;

        public TokenList<T> ReadTokens() => ReadTokens(null);

        private TokenList<T> ReadTokens(SectionEnd? end)
        {
            var tokens = new TokenList<T>();
            while (_position < source.Length && (end == null || IsEscaped || MatchEnd(end.Value) == null))
            {
                var literal = IsEscaped ? null : MatchLiteral();
                if (literal != null)
                {
                    var token = ReadLiteral(literal);
                    if (!literal.Definition.Discard)
                        tokens.Add(token);
                    continue;
                }

                var character = PeekCharacter();
                var mode = tokenizer._characters.FirstOrDefault(d => Matches(d, character, false));
                if (mode == null)
                    throw Error($"Unexpected token '{character}'", _position, _line, _column);

                var run = ReadCharacters(mode, end);
                if (!mode.Discard)
                    tokens.Add(run);
            }
            return tokens;
        }

        private Token<T> ReadLiteral(LiteralMatch match)
        {
            var start = _position;
            var line = _line;
            var column = _column;
            Advance(match.Text.Length);

            SectionEnd end;
            bool takesTokens;
            char? escape = null;
            switch (match.Definition)
            {
                case Section<T> section:
                    end = new SectionEnd(section.EndTexts, null, false);
                    takesTokens = section.SectionTakesTokens;
                    break;
                case LiteralRule<T> { IsSection: true } literal:
                    end = new SectionEnd(null, literal.Close, literal.LineComment);
                    takesTokens = literal.TakesTokens;
                    escape = literal.Escape;
                    break;
                default:
                    return new Token<T>(match.Definition, line, column, match.Text);
            }

            var bodyStart = _position;
            TokenList<T>? children = null;
            string? decoded = null;
            if (takesTokens)
                children = ReadTokens(end);
            else
                decoded = ReadRawSection(end, escape, match.Definition is Section<T>);

            var bodyEnd = _position;
            var close = MatchEnd(end);
            if (close != null)
                Advance(close.Length);
            else if (!end.AllowsEndOfInput)
                throw Error($"Unterminated section '{match.Text}'", start, line, column);

            var token = new Token<T>(match.Definition, line, column);
            token.SetText(source[start.._position], decoded ?? source[bodyStart..bodyEnd]);
            if (children != null)
                token.Section.AddRange(children);
            return token;
        }

        private string? ReadRawSection(SectionEnd end, char? escape, bool legacy)
        {
            StringBuilder? decoded = null;
            var copyFrom = _position;
            while (_position < source.Length)
            {
                var character = source[_position];
                var escaped = legacy ? IsEscaped : character == escape;
                if (legacy && escaped && _position + 1 == source.Length)
                    throw Error("Incomplete escape sequence", _position, _line, _column);
                if (escaped && _position + 1 < source.Length &&
                    (legacy || source[_position + 1] == escape || MatchAt(end.Literal, _position + 1)))
                {
                    decoded ??= new StringBuilder();
                    decoded.Append(source.AsSpan(copyFrom, _position - copyFrom));
                    decoded.Append(source[_position + 1]);
                    Advance(2);
                    copyFrom = _position;
                    continue;
                }
                if (MatchEnd(end) != null)
                    break;

                Advance(1);
            }
            return decoded?.Append(source.AsSpan(copyFrom, _position - copyFrom)).ToString();
        }

        private Token<T> ReadCharacters(Definition<T> mode, SectionEnd? end)
        {
            var start = _position;
            var line = _line;
            var column = _column;
            var copyFrom = start;
            StringBuilder? decoded = null;
            AppendCharacter();
            while (_position < source.Length && (end == null || IsEscaped || MatchEnd(end.Value) == null))
            {
                if (!IsEscaped && MatchLiteral() is { } literal &&
                    (tokenizer._keywords != null || literal.Definition is EndOfLine<T>))
                    break;

                if (!Matches(mode, PeekCharacter(), true))
                    break;

                AppendCharacter();
            }

            var raw = source[start.._position];
            var value = decoded?.Append(source.AsSpan(copyFrom, _position - copyFrom)).ToString() ?? raw;
            var definition = mode;
            if (mode is CharacterRule<T> { IsIdentifier: true } &&
                tokenizer._keywords!.TryGetValue(value, out var keyword))
                definition = keyword;

            var token = new Token<T>(definition, line, column);
            token.SetText(raw, value);
            return token;

            void AppendCharacter()
            {
                if (IsEscaped)
                {
                    decoded ??= new StringBuilder();
                    decoded.Append(source.AsSpan(copyFrom, _position - copyFrom));
                    decoded.Append(source[_position + 1]);
                    Advance(2);
                    copyFrom = _position;
                }
                else
                    Advance(1);
            }
        }

        private static bool Matches(Definition<T> definition, char character, bool continuation) => definition switch
        {
            Characters<T> legacy => legacy.IsMode(character),
            CharacterRule<T> rule => continuation ? rule.Continue(character) : rule.Start(character),
            _ => false
        };

        private bool IsEscaped => tokenizer._escapeChars.Count != 0 &&
                                  tokenizer._escapeChars.Contains(source[_position]);

        private char PeekCharacter()
        {
            if (!IsEscaped)
                return source[_position];
            if (_position + 1 == source.Length)
                throw Error("Incomplete escape sequence", _position, _line, _column);

            return source[_position + 1];
        }

        private LiteralMatch? MatchLiteral()
        {
            foreach (var literal in tokenizer._literals[source[_position]])
            {
                if (MatchAt(literal.Text, _position))
                    return literal;
            }
            return null;
        }

        private string? MatchEnd(SectionEnd end)
        {
            if (end.Legacy != null)
                return end.Legacy.Match(source, _position, tokenizer._lineEndings)?.Match;
            if (end.LineComment)
                return _position < source.Length ? MatchLineEnding() : null;
            return MatchAt(end.Literal, _position) ? end.Literal : null;
        }

        private bool MatchAt(string? text, int position) =>
            text != null && source.AsSpan(position).StartsWith(text.AsSpan(), StringComparison.Ordinal);

        private string? MatchLineEnding()
        {
            var standard = source[_position] switch
            {
                '\r' when _position + 1 < source.Length && source[_position + 1] == '\n' => "\r\n",
                '\r' => "\r",
                '\n' => "\n",
                _ => null
            };

            foreach (var custom in tokenizer._customLineEndings[source[_position]])
            {
                if (standard != null && custom.Length <= standard.Length)
                    break;
                if (MatchAt(custom, _position))
                    return custom;
            }
            return standard;
        }

        private void Advance(int length)
        {
            var end = _position + length;
            while (_position < end)
            {
                if (_position >= _lineEndingEnd)
                {
                    var lineEnding = MatchLineEnding();
                    if (lineEnding == null)
                        _column++;
                    else
                    {
                        _lineEndingEnd = _position + lineEnding.Length;
                        _line++;
                        _column = 1;
                    }
                }
                _position++;
            }
        }

        private StringTokenizerException Error(string message, int position, int line, int column) =>
            new($"{message} at line {line}, column {column}", position, source)
            {
                Line = line,
                Column = column
            };
    }
}
