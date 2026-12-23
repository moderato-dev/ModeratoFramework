namespace Moderato.Testing.Architecture;

public static partial class FrameworkConventions
{
    private const string ModuleFoldersRule =
        "Every project of a module, its tests included, lies in the module's folder src/<Module>/<Project>/ "
        + "(ADR-0012).";

    private const string ModuleSuffix = ".Module";

    private static readonly string[] AppProjects = ["Host", "Worker", "Migrator", "ConventionTests", "FlowTests"];

    /// <summary>
    /// Rule: every project of a module lies in the module's folder, its tests included:
    /// <c>src/Catalog/Catalog.Domain.Tests/Catalog.Domain.Tests.csproj</c>. A module is a <c>&lt;Module&gt;.Module</c>
    /// project; its projects are those named <c>&lt;Module&gt;.*</c>. In an app named like its module
    /// (<c>&lt;Module&gt;.Host</c> exists) the host, worker, migrator, convention and flow tests belong to the app.
    /// Build output, <c>node_modules</c> and folders that start with a dot are skipped.
    /// </summary>
    /// <param name="repositoryRoot">The folder that holds <c>src</c> and <c>tests</c>.</param>
    public static void ModulesKeepTheirProjectsTogether(string repositoryRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);
        var projects = FindProjects(repositoryRoot).ToDictionary(
            file => Path.GetRelativePath(repositoryRoot, file).Replace('\\', '/'),
            file => Path.GetFileNameWithoutExtension(file),
            StringComparer.Ordinal);
        if (projects.Count == 0)
        {
            Convention.Require(ModuleFoldersRule, [$"{repositoryRoot} has no project, so there is nothing to check"]);
            return;
        }

        var names = projects.Values.ToHashSet(StringComparer.Ordinal);
        var modules = names
            .Where(name => name.EndsWith(ModuleSuffix, StringComparison.Ordinal))
            .Select(name => name[..^ModuleSuffix.Length])
            .OrderByDescending(module => module.Length)
            .ToList();

        Convention.Require(
            ModuleFoldersRule,
            from project in projects
            let module = ModuleOf(project.Value, modules, names)
            where module is not null
            let folder = $"src/{module}/{project.Value}/"
            where project.Key != $"{folder}{project.Value}.csproj"
            select $"{project.Key}: belongs in {folder}");
    }

    private static string? ModuleOf(string project, List<string> modules, HashSet<string> projects)
    {
        var module = modules.Find(module => project.StartsWith($"{module}.", StringComparison.Ordinal));
        if (module is null)
            return null;

        var isAppProject = projects.Contains($"{module}.Host")
            && AppProjects.Contains(project[(module.Length + 1)..], StringComparer.Ordinal);
        return isAppProject ? null : module;
    }

    private static IEnumerable<string> FindProjects(string folder) =>
        Directory.EnumerateFiles(folder, "*.csproj").Concat(
            Directory.EnumerateDirectories(folder).Where(IsSourceFolder).SelectMany(FindProjects));

    private static bool IsSourceFolder(string folder)
    {
        var name = Path.GetFileName(folder);
        return name[0] != '.' && !SkippedFolders.Contains(name, StringComparer.Ordinal);
    }
}
