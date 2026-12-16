using System.Reflection;
using System.Runtime.Loader;

namespace Moderato.Testing.Architecture;

/// <summary>Convention tests of the app's host.</summary>
public static class HostConventions
{
    private const string MigrationsRule =
        "The host loads no migrations: FluentMigrator and the *.Migrations assemblies run in the app's Migrator (ADR-0005).";

    /// <summary>
    /// Rule: no assembly the host loads, directly or through a module, is FluentMigrator (<c>FluentMigrator*</c>) or a migrations
    /// assembly (<c>*.Migrations</c>: <c>&lt;M&gt;.Database.Migrations</c>, <c>Moderato.Migrations</c>). Each offender shows the
    /// reference path from the host.
    /// </summary>
    /// <param name="hostAssembly">The host (<c>typeof(Program).Assembly</c>).</param>
    public static void HostLoadsNoMigrations(Assembly hostAssembly)
    {
        ArgumentNullException.ThrowIfNull(hostAssembly);
        var context = AssemblyLoadContext.GetLoadContext(hostAssembly) ?? AssemblyLoadContext.Default;
        var root = hostAssembly.GetName().Name!;
        var paths = new Dictionary<string, string>(StringComparer.Ordinal) { [root] = root };
        var queue = new Queue<Assembly>([hostAssembly]);
        var offenders = new List<string>();

        while (queue.TryDequeue(out var assembly))
        {
            var path = paths[assembly.GetName().Name!];
            foreach (var reference in assembly.GetReferencedAssemblies())
            {
                var name = reference.Name;
                if (name is null || paths.ContainsKey(name)) continue;

                var referencePath = $"{path} -> {name}";
                paths[name] = referencePath;
                if (IsMigrations(name)) offenders.Add(referencePath);
                if (IsPlatform(name)) continue;

                var loaded = TryLoad(context, reference);
                if (loaded is not null) queue.Enqueue(loaded);
            }
        }

        Convention.Require(MigrationsRule, offenders);
    }

    private static bool IsMigrations(string name) =>
        name.StartsWith("FluentMigrator", StringComparison.Ordinal) || name.EndsWith(".Migrations", StringComparison.Ordinal);

    private static bool IsPlatform(string name) =>
        name is "mscorlib" or "netstandard"
        || name.StartsWith("System", StringComparison.Ordinal)
        || name.StartsWith("Microsoft.", StringComparison.Ordinal);

    private static Assembly? TryLoad(AssemblyLoadContext context, AssemblyName reference)
    {
        try
        {
            return context.LoadFromAssemblyName(reference);
        }
        catch (FileNotFoundException)
        {
            return null;   // not deployed with the host: it cannot load it either
        }
    }
}
