#nullable disable
using System.Globalization;
using System.Net;
using DotNetCommons.Text.Tokenizer;

// ReSharper disable UnusedMember.Global

namespace DotNetCommons.Text.Parsers;

public class ApacheLogEntry
{
    public IPAddress IP { get; set; }
    public DateTime? Time { get; set; }
    public string Method { get; set; }
    public string Url { get; set; }
    public string Protocol { get; set; }
    public int? ResponseCode { get; set; }
    public int? ResponseLength { get; set; }
    public string UserAgent { get; set; }
    public string UserName { get; set; }
    public string Referer { get; set; }
}

#nullable restore

/// <summary>
/// Parses combined access-log lines with a three-part request field.
/// </summary>
public class ApacheLogParser
{
    private enum LogToken
    {
        Data,
        Timestamp,
        Quoted
    }

    private static readonly StringTokenizer<LogToken> Tokenizer = StringTokenizer<LogToken>.Configure()
        .SkipWhitespace()
        .Characters(LogToken.Data, c => !char.IsWhiteSpace(c))
        .Quoted(LogToken.Quoted, '"', escape: '\\')
        .RawSection(LogToken.Timestamp, "[", "]")
        .Build();

    /// <summary>
    /// Returns the parsed entry, or null if the line does not match the expected format.
    /// </summary>
    public static ApacheLogEntry? Parse(string line)
    {
        TokenList<LogToken> fields;
        try
        {
            fields = Tokenizer.Tokenize(line);
        }
        catch (StringTokenizerException)
        {
            return null;
        }

        if (fields.Count < 9 ||
            !fields.IsToken(0, LogToken.Data) || !fields.IsToken(1, LogToken.Data) ||
            !fields.IsToken(2, LogToken.Data) || !fields.IsToken(3, LogToken.Timestamp) ||
            !fields.IsToken(4, LogToken.Quoted) || !fields.IsToken(5, LogToken.Data) ||
            !fields.IsToken(6, LogToken.Data) || !fields.IsToken(7, LogToken.Quoted) ||
            !fields.IsToken(8, LogToken.Quoted))
            return null;

        var request = fields[4].InsideText!.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (request.Length != 3 ||
            !IPAddress.TryParse(fields[0].InsideText, out var ip) ||
            !DateTime.TryParseExact(fields[3].InsideText, "dd/MMM/yyyy:HH:mm:ss zzz",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ||
            !int.TryParse(fields[5].InsideText, NumberStyles.None, CultureInfo.InvariantCulture, out var responseCode))
            return null;

        int? responseLength = null;
        if (fields[6].InsideText != "-")
        {
            if (!int.TryParse(fields[6].InsideText, NumberStyles.None, CultureInfo.InvariantCulture, out var length))
                return null;
            responseLength = length;
        }

        return new ApacheLogEntry
        {
            IP = ip,
            UserName = fields[2].InsideText!,
            Time = time,
            Method = request[0],
            Url = request[1],
            Protocol = request[2],
            ResponseCode = responseCode,
            ResponseLength = responseLength,
            Referer = fields[7].InsideText!,
            UserAgent = fields[8].InsideText!
        };
    }
}
