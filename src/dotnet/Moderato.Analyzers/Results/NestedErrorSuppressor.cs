using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Moderato.Analyzers.Results;

/// <summary>
/// Suppresses CA1034 (nested visible type) on a domain error nested in its aggregate's static
/// <c>&lt;Aggregate&gt;Errors</c> class.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NestedErrorSuppressor : DiagnosticSuppressor
{
    private static readonly SuppressionDescriptor NestedError = new(
        DiagnosticIds.NestedErrorSuppression,
        "CA1034",
        "Errors are bundled per aggregate: AccountErrors.NotFound, so names cannot clash across aggregates.");

    public override ImmutableArray<SuppressionDescriptor> SupportedSuppressions { get; } = ImmutableArray.Create(
        NestedError);

    public override void ReportSuppressions(SuppressionAnalysisContext context)
    {
        var symbols = ResultSymbols.Create(context.Compilation);
        foreach (var diagnostic in context.ReportedDiagnostics)
        {
            if (diagnostic.Location.SourceTree is not { } tree)
                continue;

            var model = context.GetSemanticModel(tree);
            var node = tree.GetRoot(context.CancellationToken).FindNode(
                diagnostic.Location.SourceSpan,
                getInnermostNodeForTie: true);
            if (model.GetDeclaredSymbol(node, context.CancellationToken) is INamedTypeSymbol type && IsBundledError(
                type,
                symbols))
                context.ReportSuppression(Suppression.Create(NestedError, diagnostic));
        }
    }

    private static bool IsBundledError(INamedTypeSymbol type, ResultSymbols symbols) =>
        type.ContainingType is { IsStatic: true } container
        && container.Name.EndsWith("Errors", StringComparison.Ordinal)
        && symbols.DerivesFromDomainError(type);
}
