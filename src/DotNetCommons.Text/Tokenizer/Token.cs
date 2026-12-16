namespace DotNetCommons.Text.Tokenizer;

/// <summary>
/// Encapsulates a specific token found in a stream.
/// </summary>
public class Token
{
    private static Token? _empty;

    /// <summary>
    /// Source text captured by this token, including delimiters and escape characters.
    /// </summary>
    public string? Text { get; set; }

    /// <summary>
    /// Text inside the delimiters, with escapes interpreted according to the capture rule.
    /// </summary>
    public string? InsideText { get; set; }

    /// <summary>
    /// Line number where this text was captured.
    /// </summary>
    public int Line { get; }

    /// <summary>
    /// Column number where this text was captured.
    /// </summary>
    public int Column { get; }

    /// <summary>
    /// Generic tag that can hold any object.
    /// </summary>
    public object? Tag { get; set; }

    /// <summary>
    /// Default Empty token.
    /// </summary>
    public static Token Empty => _empty ??= new(0, 0);

    public Token(int line, int column, string? text = null)
    {
        Line = line;
        Column = column;
        Text = InsideText = text;
    }

    public void SetText(string text)
    {
        Text = InsideText = text;
    }

    public void SetText(string text, string insideText)
    {
        Text = text;
        InsideText = insideText;
    }
}

public class Token<T> : Token where T : struct, Enum
{
    public Definition<T>? Definition { get; }
    public TokenList<T> Section { get; } = [];
    public T Id { get; set; }

    public Token(Definition<T> definition, int line, int column, string? text = null)
        : base(line, column, text)
    {
        Definition = definition;
        Id = definition.Id;
    }

    public override string ToString() => ToString(false);

    public string ToString(bool insideText)
    {
        return $"[{Id}:{(insideText ? InsideText : Text)}{(Section.Any() ? " " + Section : "")}]";
    }
}
