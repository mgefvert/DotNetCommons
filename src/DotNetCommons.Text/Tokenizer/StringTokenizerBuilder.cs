namespace DotNetCommons.Text.Tokenizer;

/// <summary>
/// Defines token rules for a reusable tokenizer. Rules and keyword lookups are captured when built.
/// </summary>
public sealed class StringTokenizerBuilder<T> where T : struct, Enum
{
    private readonly List<Definition<T>> _definitions = [];
    private readonly HashSet<string> _literals = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Definition<T>> _keywords = new(StringComparer.Ordinal);
    private CharacterRule<T>? _identifier;

    public StringTokenizerBuilder<T> SkipWhitespace() =>
        Characters(default, char.IsWhiteSpace, discard: true);

    /// <summary>
    /// Matches a run of characters. If multiple rules can start a run, the first registered rule wins.
    /// A literal can interrupt a run.
    /// </summary>
    public StringTokenizerBuilder<T> Characters(T id, Func<char, bool> matches, bool discard = false)
    {
        ArgumentNullException.ThrowIfNull(matches);
        _definitions.Add(new CharacterRule<T>(id, discard, matches, matches));
        return this;
    }

    /// <summary>
    /// Defines how identifiers start and continue. Predicates must be safe to call from each scan.
    /// </summary>
    public StringTokenizerBuilder<T> Identifier(T id, Func<char, bool> start, Func<char, bool> continuation)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(continuation);
        if (_identifier != null)
            throw new InvalidOperationException("Only one identifier rule can be configured.");

        _identifier = new CharacterRule<T>(id, false, start, continuation, isIdentifier: true);
        _definitions.Add(_identifier);
        return this;
    }

    /// <summary>
    /// Classifies an entire identifier using an ordinal, case-sensitive comparison.
    /// </summary>
    public StringTokenizerBuilder<T> Keyword(T id, string text)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);
        if (!_keywords.TryAdd(text, new LiteralRule<T>(id, text)))
            throw new ArgumentException("The keyword is already defined.", nameof(text));

        return this;
    }

    /// <summary>
    /// Matches fixed text. Where literals overlap, the longest match wins.
    /// </summary>
    public StringTokenizerBuilder<T> Literal(T id, string text, bool discard = false) =>
        AddLiteral(new LiteralRule<T>(id, text, discard));

    /// <summary>
    /// Captures a required delimited section. The escape character can escape itself or the delimiter.
    /// </summary>
    public StringTokenizerBuilder<T> Quoted(T id, char delimiter, char? escape = null, bool discard = false)
    {
        if (escape == delimiter)
            throw new ArgumentException("The escape character must differ from the delimiter.", nameof(escape));

        var text = delimiter.ToString();
        return AddLiteral(new LiteralRule<T>(id, text, discard, close: text, escape: escape));
    }

    /// <summary>
    /// Captures text through a required closing delimiter.
    /// </summary>
    public StringTokenizerBuilder<T> RawSection(T id, string open, string close, bool discard = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(close);
        return AddLiteral(new LiteralRule<T>(id, open, discard, close: close));
    }

    /// <summary>
    /// Captures a required delimited section and tokenizes its contents using the same rules.
    /// </summary>
    public StringTokenizerBuilder<T> TokenizedSection(T id, string open, string close, bool discard = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(close);
        return AddLiteral(new LiteralRule<T>(id, open, discard, close: close, takesTokens: true));
    }

    /// <summary>
    /// Skips a comment through the next line break or the end of input.
    /// </summary>
    public StringTokenizerBuilder<T> SkipLineComment(string open) =>
        AddLiteral(new LiteralRule<T>(default, open, discard: true, lineComment: true));

    public StringTokenizer<T> Build()
    {
        foreach (var keyword in _keywords.Keys)
        {
            if (_identifier == null || !_identifier.Start(keyword[0]) ||
                !keyword.Skip(1).All(_identifier.Continue))
                throw new InvalidOperationException($"The keyword '{keyword}' does not match the identifier rule.");
        }

        return new StringTokenizer<T>(_definitions.ToArray(), new Dictionary<string, Definition<T>>(_keywords));
    }

    private StringTokenizerBuilder<T> AddLiteral(LiteralRule<T> rule)
    {
        ArgumentException.ThrowIfNullOrEmpty(rule.Text, "text");
        if (!_literals.Add(rule.Text))
            throw new ArgumentException("A literal with this opening text is already defined.", "text");

        _definitions.Add(rule);
        return this;
    }
}

internal sealed class CharacterRule<T>(
    T id, bool discard, Func<char, bool> start, Func<char, bool> continuation, bool isIdentifier = false)
    : Definition<T>(id, discard) where T : struct
{
    public Func<char, bool> Start { get; } = start;
    public Func<char, bool> Continue { get; } = continuation;
    public bool IsIdentifier { get; } = isIdentifier;
}

internal sealed class LiteralRule<T>(
    T id, string text, bool discard = false, string? close = null, bool takesTokens = false,
    char? escape = null, bool lineComment = false)
    : Definition<T>(id, discard) where T : struct
{
    public string Text { get; } = text;
    public string? Close { get; } = close;
    public bool TakesTokens { get; } = takesTokens;
    public char? Escape { get; } = escape;
    public bool LineComment { get; } = lineComment;
    public bool IsSection => Close != null || LineComment;
}
