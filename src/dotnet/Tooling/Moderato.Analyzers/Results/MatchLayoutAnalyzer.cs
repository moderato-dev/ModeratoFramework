using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Moderato.Analyzers.Layout;

namespace Moderato.Analyzers.Results;

/// <summary>
/// MOD0108: <c>Match</c> on a <c>Result</c> names its arguments <c>success:</c> and <c>failure:</c>, each on its own
/// line, and closes with <c>)</c> on its own line.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MatchLayoutAnalyzer : DiagnosticAnalyzer
{
    private static readonly string[] Names = ["success", "failure"];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.MatchLayout);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var results = ResultSymbols.Create(start.Compilation);
            if (results.ValueResult is null && results.ErrorOnlyResult is null)
                return;

            start.RegisterSyntaxNodeAction(node => Analyze(node, results), SyntaxKind.InvocationExpression);
        });
    }

    public static bool IsLaidOut(ArgumentListSyntax arguments)
    {
        if (arguments.Arguments.Count != Names.Length || arguments.CloseParenToken.IsMissing)
            return false;

        for (var i = 0; i < Names.Length; i++)
        {
            var argument = arguments.Arguments[i];
            if (argument.NameColon?.Name.Identifier.ValueText != Names[i] || !Lines.StartsLine(
                argument.GetFirstToken()))
                return false;
        }

        return Lines.StartsLine(arguments.CloseParenToken);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context, ResultSymbols results)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (invocation.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Match" } access
            || invocation.ContainsDiagnostics
            || IsLaidOut(invocation.ArgumentList)
            || context.SemanticModel.GetSymbolInfo(
                invocation,
                context.CancellationToken).Symbol is not IMethodSymbol method
            || !IsResult(method.ContainingType.OriginalDefinition, results))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.MatchLayout, access.Name.GetLocation()));
    }

    private static bool IsResult(INamedTypeSymbol type, ResultSymbols results) =>
        SymbolEqualityComparer.Default.Equals(type, results.ValueResult)
        || SymbolEqualityComparer.Default.Equals(type, results.ErrorOnlyResult);
}
