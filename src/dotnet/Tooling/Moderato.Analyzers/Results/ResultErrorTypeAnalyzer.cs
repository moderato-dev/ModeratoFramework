using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Moderato.Analyzers.Results;

/// <summary>
/// MOD0105: <c>TError</c> written in <c>Result&lt;TError&gt;</c> or <c>Result&lt;T, TError&gt;</c> is not a
/// <c>DomainError</c>-derived type or a union of them. Open type parameters pass. Test projects and Moderato.Results
/// are exempt.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ResultErrorTypeAnalyzer : DiagnosticAnalyzer
{
    private const string ResultName = "Result";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.InvalidResultErrorType);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            if (CompilationKinds.IsResultsPackage(start.Compilation) || CompilationKinds.IsTestProject(
                start.Compilation))
                return;

            var symbols = ResultSymbols.Create(start.Compilation);
            if (symbols.DomainError is null || (symbols.ErrorOnlyResult is null && symbols.ValueResult is null))
                return;

            start.RegisterSyntaxNodeAction(c => Analyze(c, symbols), SyntaxKind.GenericName);
        });
    }

    private static void Analyze(SyntaxNodeAnalysisContext context, ResultSymbols symbols)
    {
        var name = (GenericNameSyntax)context.Node;
        if (name.Identifier.ValueText != ResultName || name.IsUnboundGenericName
            || name.TypeArgumentList.Arguments.Count == 0)
            return;

        if (context.SemanticModel.GetSymbolInfo(name, context.CancellationToken).Symbol is not INamedTypeSymbol type
            || !symbols.IsResult(type)
            || type.TypeArguments.IsDefaultOrEmpty)
        {
            return;
        }

        var error = type.TypeArguments[type.TypeArguments.Length - 1];
        if (symbols.IsValidErrorType(error))
            return;

        var arguments = name.TypeArgumentList.Arguments;
        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.InvalidResultErrorType,
            arguments[arguments.Count - 1].GetLocation(),
            error.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
    }
}
