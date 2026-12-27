namespace Moderato.Analyzers.Architecture;

// Framework packages and vendor packages that happen to end in a layer suffix (OpenTelemetry.Api) are not module
// projects.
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
