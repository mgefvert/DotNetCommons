using DotNetCommons.Commands;

namespace commons.Commands;

public class DevCleanArgs
{
    [CommandLineOption('d', "directory", "Directory to clean, default '.'")]
    public string Directory { get; set; } = ".";

    [CommandLineOption("dry-run", "Don't actually delete anything")]
    public bool DryRun { get; set; }
}

[CommandAction(["clean", "dev"], "Clean up development folders from a directory",
    [
        "Recursively removes build output folders (bin, obj and TestResults) beneath a directory, resetting a .NET solution to a fresh, " +
            "unbuilt state. Matching is case-insensitive.",
        "Folders whose names start with a dot (such as .git or .idea) and node_modules folders are skipped and never searched. " +
            "Use --dry-run first to list the folders that would be removed without deleting anything.",
        "Use -d|--directory to choose the starting directory; the default is the current directory. Deleted folders cannot be recovered."
    ])]
public class CleanDevCommand : CommandAction<DevCleanArgs>
{
    private static readonly HashSet<string> Ignore = new(StringComparer.InvariantCultureIgnoreCase) { "node_modules" };
    private static readonly HashSet<string> Include = new(StringComparer.InvariantCultureIgnoreCase) { "bin", "obj", "TestResults" };

    public override int Execute()
    {
        var directory = new DirectoryInfo(Args.Directory);
        if (!directory.Exists)
        {
            Console.WriteLine($"Directory '{directory.FullName}' does not exist.");
            return 1;
        }

        Console.WriteLine(Args.DryRun ? "Candidates for deletion:" : "Deleting folders:");

        var n = CleanDirectory(directory);

        Console.WriteLine(n > 0 ? $"Deleted {n} folders." : "No folders deleted.");

        return 0;
    }

    private int CleanDirectory(DirectoryInfo directory)
    {
        var dirs  = directory.EnumerateDirectories().ToList();
        var count = 0;

        foreach (var dir in dirs)
        {
            if (Include.Contains(dir.Name))
            {
                Console.WriteLine(dir.FullName);
                if (!Args.DryRun)
                {
                    dir.Delete(true);
                    count++;
                }
            }
            else if (!dir.Name.StartsWith('.') && !Ignore.Contains(dir.Name))
                count += CleanDirectory(dir);
        }

        return count;
    }
}