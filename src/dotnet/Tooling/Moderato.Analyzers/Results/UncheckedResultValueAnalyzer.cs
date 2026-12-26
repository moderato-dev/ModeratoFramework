using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Moderato.Analyzers.Results;

/// <summary>
/// MOD0102: <c>Value</c> of a <c>Result&lt;T, TError&gt;</c> read without a dominating success check in the same
/// method. The flow check and its limits: <see cref="ResultGuards"/>. Test projects and Moderato.Results are exempt.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UncheckedResultValueAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.UncheckedResultValue);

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
            if (symbols.ValueResult is null)
                return;

            start.RegisterOperationAction(c => Analyze(c, symbols), OperationKind.PropertyReference);
        });
    }

    private static void Analyze(OperationAnalysisContext context, ResultSymbols symbols)
    {
        var reference = (IPropertyReferenceOperation)context.Operation;
        if (reference.Property.Name != ResultTypeNames.Value
            || !symbols.IsValueResult(reference.Property.ContainingType)
            || reference.Instance is null or IInstanceReferenceOperation
            || reference.Syntax is not MemberAccessExpressionSyntax access
            || IsInNameOf(reference)
            || reference.SemanticModel is not { } model)
        {
            return;
        }

        if (!ResultGuards.IsGuarded(access, model, symbols, context.CancellationToken))
            context.ReportDiagnostic(
                Diagnostic.Create(Descriptors.UncheckedResultValue, access.GetLocation(), access.ToString()));
    }

    private static bool IsInNameOf(IOperation operation)
    {
        for (var current = operation.Parent; current is not null; current = current.Parent)
        {
            if (current is INameOfOperation)
                return true;
        }

        return false;
    }
}
