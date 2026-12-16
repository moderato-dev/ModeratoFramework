using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Moderato.StronglyTypedValues.Generators;

/// <summary>
/// Per <c>[StronglyTypedId]</c> type: <c>IId&lt;TSelf, TValue&gt;</c> with <c>IParsable</c>/<c>ISpanParsable</c> and an invariant
/// <c>ToString()</c>. Per assembly with at least one valid ID: one catalog (<see cref="CatalogName"/>).
/// Emits nothing in assemblies without IDs.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class IdGenerator : IIncrementalGenerator
{
    private const string StronglyTypedIdAttribute = "Moderato.StronglyTypedValues.StronglyTypedIdAttribute";

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var candidates = context.SyntaxProvider
            .ForAttributeWithMetadataName(StronglyTypedIdAttribute, static (node, _) => node is TypeDeclarationSyntax, IdParser.Parse)
            .WithTrackingName(TrackingNames.Ids);

        context.RegisterSourceOutput(candidates, static (output, candidate) =>
        {
            foreach (var diagnostic in candidate.Diagnostics)
            {
                output.ReportDiagnostic(diagnostic.ToDiagnostic());
            }

            if (candidate.Id is { } id)
            {
                output.AddSource(id.HintName, SourceWriter.Id(id));
            }
        });

        var assemblyName = context.CompilationProvider.Select(static (compilation, _) => compilation.AssemblyName ?? "Ids");
        var catalog = candidates
            .Where(static candidate => candidate.Id is not null)
            .Select(static (candidate, _) => candidate.Id!)
            .Collect()
            .Combine(assemblyName)
            .Select(static (input, _) => CreateCatalog(input.Right, input.Left))
            .WithTrackingName(TrackingNames.Catalog);

        context.RegisterSourceOutput(catalog, static (output, model) =>
        {
            if (model is not null)
            {
                output.AddSource(model.HintName, SourceWriter.Catalog(model));
            }
        });
    }

    private static CatalogModel? CreateCatalog(string assemblyName, IEnumerable<IdModel> ids)
    {
        var ordered = ids.OrderBy(id => id.FullyQualifiedName, StringComparer.Ordinal).ToList();
        if (ordered.Count == 0)
        {
            return null;
        }

        var (@namespace, className) = CatalogName.For(assemblyName);
        return new CatalogModel(@namespace, className, new EquatableArray<IdModel>(ordered));
    }

    /// <summary>Step names for incrementality tests.</summary>
    internal static class TrackingNames
    {
        public const string Ids = nameof(Ids);
        public const string Catalog = nameof(Catalog);
    }
}
