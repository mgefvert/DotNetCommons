using System.Text;

using System.Text.Unicode;

// Written by Mats Gefvert
// Distributed under MIT License: https://opensource.org/licenses/MIT
// ReSharper disable UnusedMember.Global

namespace DotNetCommons.Text;

public static class TextTools
{
    public static readonly Encoding Win1252 = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

    private static readonly string?[] HighBitsTranslate =
    [
        /* 0x80 */ null, null, "\'", "f",  "\"", "...", null, null, "^",  null,   "S",  "<", "OE",  null,  "Z",   null,
        /* 0x90 */ null, "\'", "\'", "\"", "\"", "*",   "-",  "-",  "~",  "(tm)", "s",  ">", "oe",  null,  "z",   "Y",
        /* 0xA0 */ " ",  "!",  "c",  null, "$",  null,  "|",  null, null, "(c)",  null, "<", null,  null,  "(r)", null,
        /* 0xB0 */ null, "+-", "^2", "^3", "\'", "u",   "pi", "*",  null, "^1",   null, ">", "1/4", "1/2", "3/4", "?",
        /* 0xC0 */ "A",  "A",  "A",  "A",  "AE", "A",   "AE", "C",  "E",  "E",    "E",  "E", "I",   "I",   "I",   "I",
        /* 0xD0 */ "DH", "N",  "O",  "O",  "O",  "O",   "OE", "x",  "O",  "U",    "U",  "U", "U",   "Y",   "TH",  "ss",
        /* 0xE0 */ "a",  "a",  "a",  "a",  "ae", "a",   "ae", "c",  "e",  "e",    "e",  "e", "i",   "i",   "i",   "i",
        /* 0xF0 */ "dh", "n",  "o",  "o",  "o",  "o",   "oe", "/",  "o",  "u",    "u",  "u", "u",   "y",   "th",  "y"
    ];

    /// <summary>
    /// Turn text into ASCII (7-bit), using some letter transformations as necessary. Handles ANSI and UTF8 gracefully.
    /// </summary>
    /// <param name="text"></param>
    /// <returns></returns>
    public static string Asciify(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        var textBuffer = Encoding.UTF8.GetBytes(text);
        if (textBuffer.All(x => x <= 127))
            return text;

        // First, convert the string down to ANSI.
        var resultBuffer = Encoding.Convert(Encoding.UTF8, Win1252, textBuffer);

        // Now translate all characters down to ASCII.
        var result = new StringBuilder(resultBuffer.Length);
        foreach (var c in resultBuffer)
        {
            if (c <= 127)
                result.Append((char)c);
            else
                result.Append(HighBitsTranslate[c - 128]);
        }

        return result.ToString();
    }

    /// <summary>
    /// Try to determine the encoding for text stored in a byte buffer. Differentiates
    /// between ASCII, ANSI and UTF8.
    /// </summary>
    /// <param name="buffer"></param>
    /// <returns></returns>
    public static Encoding DetermineEncoding(byte[] buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return DetermineEncoding(buffer, 0, buffer.Length);
    }

    /// <summary>
    /// Try to determine the encoding for text stored in a byte buffer. Differentiates
    /// between ASCII, Win1252 and UTF8.
    /// </summary>
    /// <param name="buffer"></param>
    /// <param name="offset"></param>
    /// <param name="length"></param>
    /// <returns></returns>
    public static Encoding DetermineEncoding(byte[] buffer, int offset, int length)
    {
        var bytes = GetByteRange(buffer, offset, length);
        foreach (var value in bytes)
            if (value >= 128)
                return Utf8.IsValid(bytes) ? Encoding.UTF8 : Win1252;

        return Encoding.ASCII;
    }

    /// <summary>
    /// Find a suitable word break in a string, given the maximum length of a single row of text.
    /// For instance, can break down text to fit on an 80-column wide screen.
    /// </summary>
    /// <param name="text"></param>
    /// <param name="maxLength"></param>
    /// <returns></returns>
    public static int FindWordBreak(string text, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfNegative(maxLength);
        if (text.Length <= maxLength)
            return text.Length;

        for (var i = maxLength; i > 0; i--)
            if (char.IsWhiteSpace(text[i]))
                return i;

        return maxLength;
    }

    /// <summary>
    /// Determine if a byte buffer is valid UTF8.
    /// </summary>
    /// <param name="data"></param>
    /// <returns></returns>
    public static bool IsUtf8Valid(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return Utf8.IsValid(data);
    }

    /// <summary>
    /// Determine if a byte buffer is valid UTF8.
    /// </summary>
    /// <param name="data"></param>
    /// <param name="offset"></param>
    /// <param name="length"></param>
    /// <returns></returns>
    public static bool IsUtf8Valid(byte[] data, int offset, int length)
    {
        return Utf8.IsValid(GetByteRange(data, offset, length));
    }

    /// <summary>
    /// Join strings together with a space while trimming spaces away from elements and getting rid of empty elements. Excellent for joining
    /// firstName and lastName together and ending up with a single, correctly formatted text.
    /// </summary>
    public static string JoinTrimmed(params string?[]? elements)
    {
        return JoinTrimmed(' ', elements);
    }

    /// <summary>
    /// Join strings together while trimming spaces away from elements and getting rid of empty elements. Excellent for joining
    /// firstName and lastName together and ending up with a single, correctly formatted text.
    /// </summary>
    public static string JoinTrimmed(char separator, params string?[]? elements)
    {
        if (elements is not { Length: > 0 })
            return "";

        var items = elements
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim())
            .ToList();

        return string.Join(separator, items).Trim();
    }

    /// <summary>
    /// Determine the levenshtein distance between two strings.
    /// From http://michalis.site/2013/12/levenshtein/
    /// </summary>
    /// <param name="a"></param>
    /// <param name="b"></param>
    /// <param name="ignoreCase"></param>
    /// <returns></returns>
    public static int Levenshtein(string? a, string? b, bool ignoreCase)
    {
        a ??= "";
        b ??= "";

        if (ignoreCase)
        {
            a = a.ToUpper();
            b = b.ToUpper();
        }

        if (a == b)
            return 0;

        if (a.Length == 0 || b.Length == 0)
            return a.Length + b.Length;

        var len = b.Length;
        var v0 = new int[len + 1];
        var v1 = new int[len + 1];
        for (var i = 0; i < len + 1; i++)
            v0[i] = i;

        for (var i = 0; i < a.Length; i++)
        {
            v1[0] = i + 1;
            for (var j = 0; j < len; j++)
            {
                var cost = a[i] == b[j] ? 0 : 1;
                v1[j + 1] = Math.Min(Math.Min(v1[+j] + 1, v0[j + 1] + 1), v0[j] + cost);
                v0[j] = v1[j];
            }
            v0[len] = v1[len];
        }

        return v1[len];
    }

    /// <summary>
    /// Split a string into lines using either \r\n, \r or \n as line breaks.
    /// </summary>
    public static string[] SplitIntoLines(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return [];

        return text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
    }

    /// <summary>
    /// Word wrap a certain text to fit the maximum width, optionally indenting the first row.
    /// </summary>
    /// <param name="text">Text to fit.</param>
    /// <param name="width">Maximum width of a single line.</param>
    /// <param name="indent">If more than zero, will indent subsequent lines but not the first line.
    ///     If less than 0, will only indent the first line.</param>
    /// <returns></returns>
    public static List<string> WordWrap(string? text, int width, int indent = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(Math.Abs((long)indent), width, nameof(indent));

        var indentFirst = indent < 0 ? new string(' ', -indent) : "";
        var indentNext = indent > 0 ? new string(' ', indent) : "";

        var maxLength = Math.Max(1, width - 1);
        if (string.IsNullOrEmpty(text) || text.Length + indentFirst.Length < maxLength)
            return [indentFirst + text];

        var result = new List<string>();
        while (text != "")
        {
            var indentString = result.Count == 0 ? indentFirst : indentNext;

            if (text.Length + indentString.Length < maxLength)
            {
                result.Add(indentString + text);
                break;
            }

            var n = FindWordBreak(text, Math.Max(1, maxLength - indentString.Length));
            result.Add(indentString + text.Mid(0, n).TrimEnd());
            text = text.Mid(n).TrimStart();
        }

        return result;
    }

    private static ReadOnlySpan<byte> GetByteRange(byte[] data, int offset, int length)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset, data.Length);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, data.Length - offset);
        return data.AsSpan(offset, length);
    }
}
