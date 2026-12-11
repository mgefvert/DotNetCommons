using DotNetCommons.Commands;

namespace commons.Commands;

public class CleanEmptyDirsArgs
{
    [CommandLineOption('d', "directory", "Directory to clean, default '.'")]
    public string Directory { get; set; } = ".";

    [CommandLineOption("dry-run", "Don't actually delete anything")]
    public bool DryRun { get; set; }
}

[CommandAction(["clean", "emptydirs"], "Remove empty directories under a directory",
    [
        "Recursively removes all empty directories beneath a directory. A directory counts as empty when it contains no files and no subdirectories, or only subdirectories that are themselves removed, so whole empty trees disappear in one pass. The starting directory itself is never removed.",
        "Directories whose names start with a dot (such as .git or .idea) are skipped and never searched, since tools like git rely on empty directories inside them. Symbolic links and junctions are not followed and are never removed.",
        "Use --dry-run first to list the directories that would be removed without deleting anything. Use -d|--directory to choose the starting directory; the default is the current directory. Deleted directories cannot be recovered."
    ])]
public class CleanEmptyDirsCommand : CommandAction<CleanEmptyDirsArgs>
{
    public override int Execute()
    {
        var directory = new DirectoryInfo(Args.Directory);
        if (!directory.Exists)
        {
            Console.WriteLine($"Directory '{directory.FullName}' does not exist.");
            return 1;
        }

        Console.WriteLine(Args.DryRun ? "Candidates for deletion:" : "Deleting empty directories:");

        var count = 0;
        CleanDirectory(directory, ref count);

        if (count == 0)
            Console.WriteLine("No empty directories found.");
        else
            Console.WriteLine(Args.DryRun ? $"{count} empty directories found." : $"Deleted {count} empty directories.");

        return 0;
    }

    /// <summary>
    /// Removes empty directories below <paramref name="directory"/>. Returns true if the directory is
    /// empty afterwards (or would be, in dry-run mode).
    /// </summary>
    private bool CleanDirectory(DirectoryInfo directory, ref int count)
    {
        var empty = true;

        foreach (var file in directory.EnumerateFileSystemInfos().ToList())
        {
            if (file is not DirectoryInfo dir ||
                dir.Name.StartsWith('.') ||
                dir.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                empty = false;
                continue;
            }

            if (!CleanDirectory(dir, ref count))
            {
                empty = false;
                continue;
            }

            Console.WriteLine(dir.FullName);
            count++;

            if (!Args.DryRun)
                dir.Delete();
        }

        return empty;
    }
}
