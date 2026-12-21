namespace Moderato.Cli.Tests;

/// <summary>
/// Files of the framework repository the CLI must stay in step with (the test output lives under artifacts/).
/// </summary>
internal static class Repo
{
    public static string Root { get; } = FindRoot();

    public static string Read(params string[] path) => File.ReadAllText(Path.Combine([Root, .. path]));

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Moderato.slnx")))
                return dir.FullName;
        }

        throw new InvalidOperationException("Moderato.slnx not found above the test output.");
    }
}
