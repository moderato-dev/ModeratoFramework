using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modularity;

namespace Moderato.AspNetCore.OpenApi;

// The modules with a document of their own, as they were when the host added the documents.
internal sealed class ModuleDocuments(
    IModuleRegistry registry
)
{
    private const string ModuleProjectSuffix = ".Module";

    public IReadOnlyList<ModuleDocument> All { get; } = [.. WithEndpoints(registry).Select(ModuleDocument.Of)];

    // False when a module was added after the documents: it would have none.
    public bool HasEveryModule => All.Count == WithEndpoints(registry).Count();

    // Two modules may use one schema name; a shared type (Problem Details, sort direction) belongs to no module.
    public string? Prefix(string? schemaName, Type type) =>
        schemaName is null ? null : OwnerOf(type)?.SchemaPrefix + schemaName;

    private ModuleDocument? OwnerOf(Type type) =>
        All.Where(document => document.Owns(type)).MaxBy(document => document.RootNamespace.Length)
        ?? type.GetGenericArguments().Select(OwnerOf).FirstOrDefault(owner => owner is not null);

    private static IEnumerable<IModule> WithEndpoints(IModuleRegistry registry) =>
        registry.Modules.Where(module => module is IModuleWithEndpoints);

    internal sealed record ModuleDocument(
        string Name,
        string ModuleName,
        string SchemaPrefix,
        string RootNamespace
    )
    {
        public static ModuleDocument Of(IModule module)
        {
            var moduleNamespace = module.GetType().Namespace ?? string.Empty;
            return new ModuleDocument(
                Moderato.Modularity.ModuleName.ToKebabCase(module.Name),
                module.Name,
                char.ToUpperInvariant(module.Name[0]) + module.Name[1..],
                moduleNamespace.EndsWith(ModuleProjectSuffix, StringComparison.Ordinal)
                    ? moduleNamespace[..^ModuleProjectSuffix.Length]
                    : moduleNamespace);
        }

        public bool Has(ApiDescription operation) =>
            operation.ActionDescriptor.EndpointMetadata.OfType<ModuleEndpointMetadata>()
                .Any(metadata => metadata.ModuleName == ModuleName);

        public bool Owns(Type type) =>
            RootNamespace.Length > 0 && type.Namespace is { } typeNamespace
            && (typeNamespace == RootNamespace
                || typeNamespace.StartsWith(RootNamespace + ".", StringComparison.Ordinal));
    }
}
