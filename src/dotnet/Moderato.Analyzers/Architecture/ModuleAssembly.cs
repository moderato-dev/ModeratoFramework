namespace Moderato.Analyzers.Architecture;

/// <summary>
/// A module project recognised by its assembly name: <c>&lt;Module&gt;.Domain.Shared</c>, <c>.Domain</c>,
/// <c>.Application.Contracts</c>, <c>.Application</c>, <c>.Infrastructure.&lt;Adapter&gt;</c> (one segment),
/// <c>.Api</c>, <c>.Module</c>. The module name is everything before the suffix (<c>Banking</c>,
/// <c>Moderato.Modules.Audit</c>). Framework packages (<c>Moderato</c>, <c>Moderato.*</c> except
/// <c>Moderato.Modules.*</c>), vendor packages whose names happen to end in a layer suffix (<c>Microsoft.*</c>,
/// <c>System.*</c>, <c>Azure.*</c>, <c>OpenTelemetry.*</c>, e.g.
/// <c>Microsoft.Extensions.AmbientMetadata.Application</c>, <c>OpenTelemetry.Api</c>) and every other name (tests,
/// hosts, tools) are not module projects.
/// </summary>
internal sealed class ModuleAssembly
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

    private static readonly string[] VendorPrefixes = ["Microsoft.", "System.", "Azure.", "OpenTelemetry."];

    private ModuleAssembly(string name, string module, ModuleLayer layer)
    {
        Name = name;
        Module = module;
        Layer = layer;
    }

    public string Name { get; }

    public string Module { get; }

    public ModuleLayer Layer { get; }

    public static ModuleAssembly? TryParse(string? name)
    {
        if (string.IsNullOrEmpty(name) || IsFramework(name!) || IsVendor(name!))
            return null;

        var infrastructure = name!.IndexOf(InfrastructureSegment, StringComparison.Ordinal);
        if (infrastructure > 0)
        {
            var adapter = name.Substring(infrastructure + InfrastructureSegment.Length);
            return adapter.Length > 0 && adapter.IndexOf('.') < 0
                ? new ModuleAssembly(name, name.Substring(0, infrastructure), ModuleLayer.Infrastructure)
                : null;
        }

        foreach (var (suffix, layer) in Suffixes)
        {
            if (name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.Ordinal))
                return new ModuleAssembly(name, name.Substring(0, name.Length - suffix.Length), layer);
        }

        return null;
    }

    private static bool IsVendor(string name)
    {
        foreach (var prefix in VendorPrefixes)
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool IsFramework(string name) =>
        name == "Moderato"
        || (name.StartsWith("Moderato.", StringComparison.Ordinal) && !name.StartsWith(
            "Moderato.Modules.",
            StringComparison.Ordinal));
}
