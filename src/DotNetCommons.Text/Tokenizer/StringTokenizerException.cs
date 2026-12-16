namespace DotNetCommons.Text.Tokenizer;

public class StringTokenizerException : Exception
{
    public string? SourceText { get; set; }
    public int? Position { get; set; }
    public int? Line { get; init; }
    public int? Column { get; init; }

    public StringTokenizerException(string message) : base(message)
    {
    }

    public StringTokenizerException(string message, int position, string sourceText) : base(message)
    {
        Position = position;
        SourceText = sourceText;
    }
}
