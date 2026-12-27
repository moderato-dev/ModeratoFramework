using System.Reflection;

namespace Moderato.ServiceDefaults;

// The runtime's own list: a package that is referenced but never used is on it, but not among the loaded assemblies.
internal sealed class OptInPackages(
    IEnumerable<Assembly> assemblies
)
{
    public const string MetadataKey = "Moderato:OpensDoor";

    public IReadOnlyList<OptInPackage> All { get; } =
    [
        .. from assembly in assemblies
           from metadata in assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
           where metadata.Key == MetadataKey
           select new OptInPackage(assembly, metadata.Value ?? "of the package page"),
    ];

    public static IEnumerable<Assembly> FrameworkAssembliesInTheApp() =>
        ((AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string) ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .Where(name => name.StartsWith("Moderato.", StringComparison.Ordinal))
            .Select(name => Assembly.Load(new AssemblyName(name)));
}

internal sealed record OptInPackage(Assembly Assembly, string Line);
