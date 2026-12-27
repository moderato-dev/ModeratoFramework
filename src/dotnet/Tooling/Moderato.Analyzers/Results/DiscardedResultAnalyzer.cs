using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Moderato.Analyzers.Results;

/// <summary>
/// MOD0101: a value of a <c>[MustUse]</c> type (also inside an awaited or un-awaited <c>Task</c>/<c>ValueTask</c>) is
/// discarded as a statement, with <c>_ =</c>, or stored in a local that is never read.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DiscardedResultAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.DiscardedResult);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            if (CompilationKinds.IsResultsPackage(start.Compilation))
                return;

            var symbols = ResultSymbols.Create(start.Compilation);
            if (symbols.MustUse is null)
                return;

            start.RegisterOperationAction(c => AnalyzeStatement(c, symbols), OperationKind.ExpressionStatement);
            start.RegisterOperationBlockAction(c => AnalyzeLocals(c, symbols));
        });
    }

    private static void AnalyzeStatement(OperationAnalysisContext context, ResultSymbols symbols)
    {
        var expression = ((IExpressionStatementOperation)context.Operation).Operation;
        switch (expression)
        {
            case ISimpleAssignmentOperation { Target: IDiscardOperation } discard:
                Report(context, discard.Value.Syntax, discard.Value.Type, symbols);
                return;
            case IAssignmentOperation or IIncrementOrDecrementOperation:
                return;
            default:
                Report(context, expression.Syntax, expression.Type, symbols);
                return;
        }
    }

    private static void Report(
        OperationAnalysisContext context,
        SyntaxNode syntax,
        ITypeSymbol? type,
        ResultSymbols symbols)
    {
        if (symbols.IsMustUseOrTaskOfMustUse(type))
            context.ReportDiagnostic(
                Diagnostic.Create(Descriptors.DiscardedResult, syntax.GetLocation(), Display(type!)));
    }

    private static void AnalyzeLocals(OperationBlockAnalysisContext context, ResultSymbols symbols)
    {
        Dictionary<ILocalSymbol, IVariableDeclaratorOperation>? declared = null;
        HashSet<ILocalSymbol>? read = null;

        foreach (var block in context.OperationBlocks)
        {
            foreach (var operation in block.DescendantsAndSelf())
            {
                if (operation is IVariableDeclaratorOperation declarator && symbols.IsMustUseOrTaskOfMustUse(
                    declarator.Symbol.Type))
                {
                    declared ??= new Dictionary<ILocalSymbol, IVariableDeclaratorOperation>(
                        SymbolEqualityComparer.Default);
                    declared[declarator.Symbol] = declarator;
                }
                else if (operation is ILocalReferenceOperation reference && IsRead(reference))
                {
                    read ??= new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default);
                    read.Add(reference.Local);
                }
            }
        }

        if (declared is null)
            return;

        foreach (var pair in declared)
        {
            if (read?.Contains(pair.Key) == true)
                continue;

            var syntax = pair.Value.Syntax;
            var location = syntax is VariableDeclaratorSyntax variable
                ? variable.Identifier.GetLocation()
                : syntax.GetLocation();
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.DiscardedResult, location, Display(pair.Key.Type)));
        }
    }

    private static bool IsRead(ILocalReferenceOperation reference) =>
        !reference.IsDeclaration
        && !(reference.Parent is ISimpleAssignmentOperation assignment && assignment.Target == reference);

    private static string Display(ITypeSymbol type) =>
        type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
}
