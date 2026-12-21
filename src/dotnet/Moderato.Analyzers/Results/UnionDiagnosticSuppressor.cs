using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Moderato.Analyzers.Results;

/// <summary>
/// Suppresses rules that do not fit a C# 15 <c>union</c> (a compiler-generated struct): CA1815 (override equality) on
/// the union, CA2225 (named alternate) on a conversion operator in its body, e.g. the widening operator (ADR-0018).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnionDiagnosticSuppressor : DiagnosticSuppressor
{
    private static readonly SuppressionDescriptor UnionEquality = new(
        DiagnosticIds.UnionEqualitySuppression,
        "CA1815",
        "A union is a compiler-generated struct; its equality is the case it holds.");

    private static readonly SuppressionDescriptor UnionOperator = new(
        DiagnosticIds.UnionOperatorSuppression,
        "CA2225",
        "A conversion operator in a union widens another union; the cast is the documented API (ADR-0018).");

    public override ImmutableArray<SuppressionDescriptor> SupportedSuppressions { get; } =
        ImmutableArray.Create(UnionEquality, UnionOperator);

    public override void ReportSuppressions(SuppressionAnalysisContext context)
    {
        foreach (var diagnostic in context.ReportedDiagnostics)
        {
            var descriptor = diagnostic.Id switch
            {
                "CA1815" => UnionEquality,
                "CA2225" => UnionOperator,
                _ => null,
            };
            if (descriptor is null || diagnostic.Location.SourceTree is not { } tree)
                continue;

            var model = context.GetSemanticModel(tree);
            var node = tree.GetRoot(context.CancellationToken).FindNode(
                diagnostic.Location.SourceSpan,
                getInnermostNodeForTie: true);
            if (IsInUnion(node, model, isOperatorRequired: descriptor == UnionOperator, context.CancellationToken))
                context.ReportSuppression(Suppression.Create(descriptor, diagnostic));
        }
    }

    /// <summary>
    /// The nearest declared type is a union; for CA2225 the diagnostic must sit on a conversion operator in it.
    /// </summary>
    private static bool IsInUnion(
        SyntaxNode node,
        SemanticModel model,
        bool isOperatorRequired,
        CancellationToken cancellationToken)
    {
        var isOperatorSeen = false;
        for (var current = node; current is not null; current = current.Parent)
        {
            switch (model.GetDeclaredSymbol(current, cancellationToken))
            {
                case IMethodSymbol { MethodKind: MethodKind.Conversion }:
                    isOperatorSeen = true;
                    break;
                case INamedTypeSymbol type:
                    return type.IsUnion && (isOperatorSeen || !isOperatorRequired);
            }
        }

        return false;
    }
}
