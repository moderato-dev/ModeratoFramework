namespace Moderato.Cli;

/// <summary>
/// Where the app is generated. Empty = missing, or only what a freshly created repository holds: .git, README*,
/// LICENSE*, .gitignore, .gitattributes (and a staging folder left by an earlier run). Anything else needs --force.
/// </summary>
internal static class TargetDirectory
{
    private const string AttributesFile = ".gitattributes";

    /// <summary>
    /// Files a repository host creates with a new repository; their content is kept (ignore files: merged).
    /// </summary>
    private static readonly string[] MergedFiles = [".gitignore", AttributesFile];

    private static bool IsOwnedByTheRepository(string name) =>
        name == ".git"
        || name.StartsWith("README", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("LICENSE", StringComparison.OrdinalIgnoreCase);

    private static bool IsAllowed(string name) =>
        IsOwnedByTheRepository(name) || MergedFiles.Contains(name) || name == StartPlan.Staging;

    /// <summary>The entries that make the directory non-empty, in ordinal name order.</summary>
    public static IReadOnlyList<string> Blockers(string path) =>
        Directory.Exists(path)
            ? [
                .. Directory.EnumerateFileSystemEntries(path).Select(Path.GetFileName).OfType<string>().Where(
                    n => !IsAllowed(n)).Order(StringComparer.Ordinal)
            ]
            : [];

    /// <summary>
    /// Moves the generated entries up. An existing README or LICENSE in any form wins over the generated one; an
    /// existing .gitattributes keeps its own lines before the generated ones (the generated rules win), the ignore
    /// files keep theirs after them; anything else is replaced (only reachable with --force).
    /// </summary>
    public static void MoveGenerated(string from, string to)
    {
        var existing = Directory.EnumerateFileSystemEntries(to).Select(Path.GetFileName).OfType<string>().ToList();
        foreach (var source in Directory.EnumerateFileSystemEntries(from).Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(source);
            var target = Path.Combine(to, name);
            if (SameKind(existing, name, "README") || SameKind(existing, name, "LICENSE"))
                continue;

            if (MergedFiles.Contains(name) && File.Exists(target))
                File.WriteAllText(
                    target,
                    Merge(
                        File.ReadAllText(source),
                        File.ReadAllText(target),
                        isMineFirst: name.Equals(AttributesFile, StringComparison.Ordinal)));
            else if (Directory.Exists(source))
                MoveDirectory(source, target);
            else
                File.Move(source, target, overwrite: true);
        }

        Directory.Delete(from, recursive: true);
    }

    /// <summary>Removes a staging folder (an earlier run, or a failed one); nothing in it is the user's.</summary>
    public static void RemoveStaging(string root)
    {
        var staging = Path.Combine(root, StartPlan.Staging);
        if (Directory.Exists(staging))
            Directory.Delete(staging, recursive: true);
    }

    private static bool SameKind(List<string> existing, string name, string kind) =>
        name.StartsWith(kind, StringComparison.OrdinalIgnoreCase) && existing.Exists(
            e => e.StartsWith(kind, StringComparison.OrdinalIgnoreCase));

    // The user's own lines are kept once (a rerun merges again). In .gitattributes the last match wins, so the user's
    // lines go first and the generated rules win; in .gitignore they go after the generated ones.
    private static string Merge(string generated, string mine, bool isMineFirst)
    {
        var lines = generated.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Append(KeptHeader).ToHashSet(
            StringComparer.Ordinal);
        var kept = mine.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Where(
            l => l.Length > 0 && !lines.Contains(l)).ToList();
        if (kept.Count == 0)
            return generated;

        var block = $"{KeptHeader}\n{string.Join('\n', kept)}\n";
        return isMineFirst ? $"{block}\n{generated}" : $"{generated.TrimEnd('\n')}\n\n{block}";
    }

    private const string KeptHeader = "# Kept from the repository";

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
