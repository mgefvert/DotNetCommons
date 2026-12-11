using DotNetCommons.Commands;
using DotNetCommons.Security;
using BCrypter = BCrypt.Net.BCrypt;

namespace commons.Commands;

public class GenPwArgs
{
    [CommandLineOption('f', "format", "Password format, default F4-F4-F4")]
    public string Format { get; set; } = "F4-F4-F4";

    [CommandLineOption('c', "count", "Generate count password, default 1")]
    public int Count { get; set; } = 1;
}

[CommandAction(["gen", "pw"], "Generate a new password",
    [
        "Generates one or more random passwords and prints each one next to its BCrypt hash, in the form 'password : hash'. The " +
            "count of generated passwords is reported on stderr, so stdout can be piped cleanly.",
        "The -f|--format option controls the password layout and defaults to F4-F4-F4. Each letter is a character class: A mixed-case " +
            "letters, C uppercase, c lowercase, F friendly (unambiguous) characters, H or h hex digits, N digits, X full alphabet, " +
            "p punctuation, Z any character. A following number repeats the class (F4 is four friendly characters), and - or _ is a " +
            "literal separator. Use -c|--count to generate several passwords at once."
    ])]
public class GenPwCommand : CommandAction<GenPwArgs>
{
    public override int Execute()
    {
        var result = new List<(string Pw, string Hash)>();

        for (var i = 0; i < Args.Count; i++)
        {
            var pw   = Passwords.GeneratePassword(Args.Format);
            var hash = BCrypter.HashPassword(pw);
            result.Add((pw, hash));
        }

        var pwlen = result.Max(x => x.Pw.Length);
        foreach (var (pw, hash) in result)
            Console.WriteLine($"{pw.PadRight(pwlen)} : {hash}");

        Console.Error.WriteLine($"{result.Count} password generated");
        return 0;
    }
}