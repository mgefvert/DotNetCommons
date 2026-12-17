using System.Globalization;
using System.Reflection;

namespace DotNetCommons.Text.DataReading;

/// <summary>
/// Loads named data sections from Markdown. Headings name sections, backtick fences define defaults,
/// and pipe tables supply rows. A section can inherit defaults using @InheritsFrom.
/// </summary>
/// <remarks>
/// Local defaults override inherited defaults, and nonempty cells override both. Use @null
/// for an explicit null and @empty for an empty string.
/// </remarks>
public class MarkDownDataReader
{
    private readonly record struct SourceLine(int Number, string Text);
    private readonly record struct Cell(string Text, int Line);

    private sealed class Section
    {
        public Dictionary<string, Cell> Defaults { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<Dictionary<string, Cell>> Rows { get; } = [];
        public Cell? Parent { get; set; }
        public Dictionary<string, Cell>? EffectiveDefaults { get; set; }
    }

    private readonly TimeProvider _timeProvider;
    private Dictionary<string, Section> _sections = new(StringComparer.OrdinalIgnoreCase);

    public MarkDownDataReader() : this(TimeProvider.System)
    {
    }

    public MarkDownDataReader(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        _timeProvider = timeProvider;
    }

    /// <summary>Loads a document and replaces the previously loaded data on success.</summary>
    public void Load(string filename)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filename);
        using var stream = File.OpenRead(filename);
        Load(stream);
    }

    /// <summary>Loads a document from the current stream position and leaves the stream open.</summary>
    public void Load(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var reader = new StreamReader(stream, leaveOpen: true);
        var lines = new List<SourceLine>();
        while (reader.ReadLine() is { } line)
            lines.Add(new SourceLine(lines.Count + 1, line.Trim()));

        var sections = ParseSections(lines);
        ResolveDefaults(sections);
        _sections = sections;
    }

    /// <summary>Returns the rows from the section named after the CLR type.</summary>
    public List<T> Fetch<T>() where T : class, new() => Fetch<T>(typeof(T).Name);

    /// <summary>Returns the rows from a named section, matching section and property names case-insensitively.</summary>
    public List<T> Fetch<T>(string sectionName) where T : class, new()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sectionName);
        if (!_sections.TryGetValue(sectionName, out var section) || section.Rows.Count == 0)
            return [];

        var properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.CanWrite && property.GetIndexParameters().Length == 0)
            .ToDictionary(property => property.Name, StringComparer.OrdinalIgnoreCase);

        var now = _timeProvider.GetUtcNow();
        var timeZone = _timeProvider.LocalTimeZone;
        var localNow = TimeZoneInfo.ConvertTime(now, timeZone);
        var localKind = timeZone.Equals(TimeZoneInfo.Local) ? DateTimeKind.Local : DateTimeKind.Unspecified;
        var result = new List<T>(section.Rows.Count);

        foreach (var row in section.Rows)
        {
            var item = new T();
            foreach (var entry in section.EffectiveDefaults!)
                if (!row.ContainsKey(entry.Key))
                    AssignValue(item, entry.Key, entry.Value);

            foreach (var entry in row)
                AssignValue(item, entry.Key, entry.Value);

            result.Add(item);
        }

        return result;

        void AssignValue(T item, string name, Cell cell)
        {
            if (!properties.TryGetValue(name, out var property))
                return;

            try
            {
                if (cell.Text.Equals("@null", StringComparison.OrdinalIgnoreCase))
                {
                    if (property.PropertyType.IsValueType && Nullable.GetUnderlyingType(property.PropertyType) == null)
                        throw new InvalidOperationException("The property cannot be assigned null.");

                    property.SetValue(item, null);
                    return;
                }

                var targetType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
                object value = cell.Text.ToLowerInvariant() switch
                {
                    "@empty" => string.Empty,
                    "@today" => DateTime.SpecifyKind(localNow.Date, localKind),
                    "@now" => targetType == typeof(DateTimeOffset)
                        ? (object)localNow
                        : DateTime.SpecifyKind(localNow.DateTime, localKind),
                    "@utcnow" => targetType == typeof(DateTimeOffset) ? (object)now : now.UtcDateTime,
                    "@uuid" => Guid.NewGuid(),
                    _ => cell.Text
                };
                property.SetPropertyValue(item, value, CultureInfo.InvariantCulture);
            }
            catch (Exception error) when (error is FormatException or ArgumentException or InvalidCastException or
                                          OverflowException or InvalidOperationException or TargetInvocationException)
            {
                throw new InvalidDataException(
                    $"Line {cell.Line}: Cannot assign '{sectionName}.{property.Name}'. {error.Message}", error);
            }
        }
    }

    private static Dictionary<string, Section> ParseSections(IReadOnlyList<SourceLine> lines)
    {
        var sections = new Dictionary<string, Section>(StringComparer.OrdinalIgnoreCase);
        Section? section = null;

        for (var i = 0; i < lines.Count; i++)
        {
            var text = lines[i].Text;
            if (GetSectionName(text) is { } name)
            {
                if (!sections.TryGetValue(name, out section))
                {
                    section = new Section();
                    sections.Add(name, section);
                }
                continue;
            }

            var fence = CountPrefix(text, '`');
            if (fence >= 3)
                i = ReadDefaults(lines, i, fence, section);
            else if (section != null && i + 1 < lines.Count && text.Contains('|') &&
                     lines[i + 1].Text.Contains('|'))
            {
                var separator = SplitRow(lines[i + 1].Text);
                if (separator.All(IsSeparatorCell))
                    i = ReadTable(lines, i, separator.Length, section);
            }
        }

        return sections;
    }

    private static int ReadDefaults(IReadOnlyList<SourceLine> lines, int start, int fence, Section? section)
    {
        for (var i = start + 1; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.Text.Length >= fence && CountPrefix(line.Text, '`') == line.Text.Length)
                return i;

            if (section == null || line.Text.Length == 0)
                continue;

            var equals = line.Text.IndexOf('=');
            if (equals <= 0)
                throw InvalidData(line, "Expected 'name = value' in the defaults block.");

            var name = line.Text[..equals].TrimEnd();
            var value = line.Text[(equals + 1)..].TrimStart();
            if (name.Equals("@InheritsFrom", StringComparison.OrdinalIgnoreCase))
            {
                if (value.Length == 0 || section.Parent != null)
                    throw InvalidData(line, "@InheritsFrom requires one parent section name and may appear once.");
                section.Parent = new Cell(value, line.Number);
            }
            else if (name.StartsWith('@'))
                throw InvalidData(line, $"Unknown directive '{name}'.");
            else if (value.Length > 0)
                section.Defaults[name] = new Cell(value, line.Number);
        }

        throw InvalidData(lines[start], "Unterminated defaults block.");
    }

    private static int ReadTable(IReadOnlyList<SourceLine> lines, int start, int width, Section section)
    {
        var headers = SplitRow(lines[start].Text);
        if (headers.Length != width)
            throw InvalidData(lines[start + 1], "The table header and separator have different column counts.");
        if (headers.Any(string.IsNullOrEmpty) || headers.Distinct(StringComparer.OrdinalIgnoreCase).Count() != width)
            throw InvalidData(lines[start], "Table columns must have distinct, nonempty names.");

        var i = start + 2;
        for (; i < lines.Count; i++)
        {
            var line = lines[i];
            if (!line.Text.Contains('|') || GetSectionName(line.Text) != null || CountPrefix(line.Text, '`') >= 3)
                break;

            var cells = SplitRow(line.Text);
            if (cells.Length > width)
                throw InvalidData(line, "The data row has more cells than the table header.");

            var row = new Dictionary<string, Cell>(StringComparer.OrdinalIgnoreCase);
            for (var c = 0; c < cells.Length; c++)
                if (cells[c].Length != 0)
                    row.Add(headers[c], new Cell(cells[c], line.Number));

            section.Rows.Add(row);
        }

        return i - 1;
    }

    private static string[] SplitRow(string text)
    {
        if (text.StartsWith('|'))
            text = text[1..];
        if (text.EndsWith('|'))
            text = text[..^1];
        return text.Split('|', StringSplitOptions.TrimEntries);
    }

    private static bool IsSeparatorCell(string text)
    {
        var dashes = text.Trim(':');
        return dashes.Length > 0 && CountPrefix(dashes, '-') == dashes.Length;
    }

    private static string? GetSectionName(string text)
    {
        var hashes = CountPrefix(text, '#');
        return hashes is > 0 and <= 6 && hashes < text.Length && char.IsWhiteSpace(text[hashes])
            ? text[hashes..].TrimStart()
            : null;
    }

    private static int CountPrefix(string text, char character)
    {
        var length = 0;
        while (length < text.Length && text[length] == character)
            length++;
        return length;
    }

    private static void ResolveDefaults(Dictionary<string, Section> sections)
    {
        foreach (var section in sections.Values)
        {
            if (section.EffectiveDefaults != null)
                continue;

            var path = new Stack<Section>();
            var visited = new HashSet<Section>();
            var current = section;
            while (current.EffectiveDefaults == null)
            {
                path.Push(current);
                visited.Add(current);
                if (current.Parent is not { } parent)
                    break;
                if (!sections.TryGetValue(parent.Text, out var next))
                    throw new InvalidDataException($"Line {parent.Line}: Unknown parent section '{parent.Text}'.");
                if (visited.Contains(next))
                    throw new InvalidDataException($"Line {parent.Line}: Inheritance cycle through '{parent.Text}'.");

                current = next;
            }

            while (path.TryPop(out var child))
            {
                var defaults = child.Parent is { } parent
                    ? new Dictionary<string, Cell>(sections[parent.Text].EffectiveDefaults!, StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, Cell>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in child.Defaults)
                    defaults[entry.Key] = entry.Value;

                child.EffectiveDefaults = defaults;
            }
        }
    }

    private static InvalidDataException InvalidData(SourceLine line, string message) =>
        new($"Line {line.Number}: {message}");
}
