using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Moderato.StronglyTypedValues.Generators;

/// <summary>
/// Per <c>[StronglyTypedId]</c> type: <c>IId&lt;TSelf, TValue&gt;</c> with <c>IParsable</c>/<c>ISpanParsable</c>, an
/// invariant <c>ToString()</c> and a <c>[JsonConverter]</c>. Per <c>[ValueObject&lt;TValue&gt;]</c> type:
/// <c>IValueObject&lt;TSelf, TValue&gt;</c>
/// with <c>Create</c>, <c>TryCreate</c>, <c>From</c>, parsing and a validating <c>[JsonConverter]</c>. Per assembly
/// with at least one valid type: one catalog (<see cref="CatalogName"/>). Emits nothing in assemblies without them.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class StronglyTypedValueGenerator : IIncrementalGenerator
{
    private const string StronglyTypedIdAttribute = "Moderato.StronglyTypedValues.StronglyTypedIdAttribute";
    private const string ValueObjectAttribute = "Moderato.StronglyTypedValues.ValueObjectAttribute`1";

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var candidates = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                StronglyTypedIdAttribute,
                static (node, _) => node is TypeDeclarationSyntax,
                IdParser.Parse)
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

        var valueObjects = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                ValueObjectAttribute,
                static (node, _) => node is TypeDeclarationSyntax,
                ValueObjectParser.Parse)
            .WithTrackingName(TrackingNames.ValueObjects);

        context.RegisterSourceOutput(valueObjects, static (output, candidate) =>
        {
            foreach (var diagnostic in candidate.Diagnostics)
            {
                output.ReportDiagnostic(diagnostic.ToDiagnostic());
            }

            if (candidate.ValueObject is { } valueObject)
            {
                output.AddSource(valueObject.HintName, SourceWriter.ValueObject(valueObject));
            }
        });

        var idEntries = candidates
            .Where(static candidate => candidate.Id is not null)
            .Select(
                static (candidate, _) => new CatalogEntry(
                    candidate.Id!.FullyQualifiedName,
                    candidate.Id.Kind,
                    candidate.Id.Owner,
                    IsValueObject: false))
            .Collect();
        var valueObjectEntries = valueObjects
            .Where(static candidate => candidate.ValueObject is not null)
            .Select(
                static (candidate, _) => new CatalogEntry(
                    candidate.ValueObject!.FullyQualifiedName,
                    candidate.ValueObject.Kind,
                    Owner: null,
                    IsValueObject: true))
            .Collect();
        var assemblyName = context.CompilationProvider.Select(
            static (compilation, _) => compilation.AssemblyName ?? "StronglyTypedValues");
        var catalog = idEntries
            .Combine(valueObjectEntries)
            .Combine(assemblyName)
            .Select(static (input, _) => CreateCatalog(input.Right, input.Left.Left.Concat(input.Left.Right)))
            .WithTrackingName(TrackingNames.Catalog);

        context.RegisterSourceOutput(catalog, static (output, model) =>
        {
            if (model is not null)
            {
                output.AddSource(model.HintName, SourceWriter.Catalog(model));
            }
        });
    }

    private static CatalogModel? CreateCatalog(string assemblyName, IEnumerable<CatalogEntry> entries)
    {
        var ordered = entries.OrderBy(entry => entry.FullyQualifiedName, StringComparer.Ordinal).ToList();
        if (ordered.Count == 0)
        {
            return null;
        }

        var (@namespace, className) = CatalogName.For(assemblyName);
        return new CatalogModel(@namespace, className, new EquatableArray<CatalogEntry>(ordered));
    }

    /// <summary>Step names for incrementality tests.</summary>
    internal static class TrackingNames
    {
        public const string Ids = nameof(Ids);
        public const string ValueObjects = nameof(ValueObjects);
        public const string Catalog = nameof(Catalog);
    }
}
