using System.Text;

namespace DotNetCommons.Text.Misc;

public class FortuneCookieReader
{
    public List<string> Fortunes { get; } = [];

    public void Clear()
    {
        Fortunes.Clear();
    }

    public void Load(string filename)
    {
        using var file = new FileStream(filename, FileMode.Open, FileAccess.Read);
        Load(file);
    }

    public void Load(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8);

        var sb = new StringBuilder();
        while (reader.ReadLine() is { } line)
        {
            if (line != "%")
                sb.AppendLine(line);
            else
            {
                AddFortune(sb);
                sb.Clear();
            }
        }

        AddFortune(sb);
    }

    private void AddFortune(StringBuilder fortune)
    {
        var value = fortune.ToString().TrimEnd();
        if (!string.IsNullOrWhiteSpace(value))
            Fortunes.Add(value);
    }
}
