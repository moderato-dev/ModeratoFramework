namespace Moderato.Cli;

/// <summary>
/// Where the app is generated. Empty = missing, or only what a freshly created repository holds: .git, README* and LICENSE*
/// (those are kept; the template's README is dropped). Anything else needs --force.
/// </summary>
internal static class TargetDirectory
{
    public static bool IsKept(string name) =>
        name == ".git"
        || name.StartsWith("README", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("LICENSE", StringComparison.OrdinalIgnoreCase);

    /// <summary>The entries that make the directory non-empty, in ordinal name order.</summary>
    public static IReadOnlyList<string> Blockers(string path) =>
        Directory.Exists(path)
            ? [.. Directory.EnumerateFileSystemEntries(path).Select(Path.GetFileName).OfType<string>().Where(n => !IsKept(n)).Order(StringComparer.Ordinal)]
            : [];

    /// <summary>Moves the generated entries up; an existing kept file wins, anything else is replaced (only reachable with --force).</summary>
    public static void MoveGenerated(string from, string to)
    {
        foreach (var source in Directory.EnumerateFileSystemEntries(from).Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(source);
            var target = Path.Combine(to, name);
            var exists = File.Exists(target) || Directory.Exists(target);
            if (exists && IsKept(name))
                continue;
            if (Directory.Exists(source))
                MoveDirectory(source, target);
            else
                File.Move(source, target, overwrite: true);
        }

        Directory.Delete(from, recursive: true);
    }

    private static void MoveDirectory(string source, string target)
    {
        if (!Directory.Exists(target))
        {
            Directory.Move(source, target);
            return;
        }

        foreach (var entry in Directory.EnumerateFileSystemEntries(source))
        {
            var next = Path.Combine(target, Path.GetFileName(entry));
            if (Directory.Exists(entry))
                MoveDirectory(entry, next);
            else
                File.Move(entry, next, overwrite: true);
        }
    }
}
