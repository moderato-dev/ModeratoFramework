namespace Moderato.Testing.Architecture;

internal enum ModuleLayer
{
    DomainShared,
    Domain,
    ApplicationContracts,
    Application,
    Infrastructure,
    Api,
    Module,
}

/// <summary>
/// A module project recognised by its assembly name, the same way <c>Moderato.Analyzers</c> does:
/// <c>&lt;Module&gt;.Domain.Shared</c>, <c>.Domain</c>, <c>.Application.Contracts</c>, <c>.Application</c>,
/// <c>.Infrastructure.&lt;Adapter&gt;</c>, <c>.Api</c>, <c>.Module</c>. Framework packages (<c>Moderato</c>,
/// <c>Moderato.*</c> except <c>Moderato.Modules.*</c>) and every other name are not module projects.
/// </summary>
internal sealed record ModuleAssemblyName(string Name, string Module, ModuleLayer Layer)
{
    private const string InfrastructureSegment = ".Infrastructure.";

    private static readonly (string Suffix, ModuleLayer Layer)[] Suffixes =
    [
        (".Domain.Shared", ModuleLayer.DomainShared),
        (".Domain", ModuleLayer.Domain),
        (".Application.Contracts", ModuleLayer.ApplicationContracts),
        (".Application", ModuleLayer.Application),
        (".Api", ModuleLayer.Api),
        (".Module", ModuleLayer.Module),
    ];

    public static ModuleAssemblyName? TryParse(string? name)
    {
        if (string.IsNullOrEmpty(name) || IsFramework(name))
            return null;

        var infrastructure = name.IndexOf(InfrastructureSegment, StringComparison.Ordinal);
        if (infrastructure > 0)
        {
            var adapter = name[(infrastructure + InfrastructureSegment.Length)..];
            return adapter.Length > 0 && !adapter.Contains('.', StringComparison.Ordinal)
                ? new ModuleAssemblyName(name, name[..infrastructure], ModuleLayer.Infrastructure)
                : null;
        }

        foreach (var (suffix, layer) in Suffixes)
        {
            if (name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.Ordinal))
                return new ModuleAssemblyName(name, name[..^suffix.Length], layer);
        }

        return null;
    }

    private static bool IsFramework(string name) =>
        name == "Moderato"
        || (name.StartsWith("Moderato.", StringComparison.Ordinal) && !name.StartsWith(
            "Moderato.Modules.",
            StringComparison.Ordinal));
}
