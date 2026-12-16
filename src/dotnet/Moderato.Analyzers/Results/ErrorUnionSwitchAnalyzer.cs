using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Moderato.Analyzers.Results;

/// <summary>
/// MOD0103: an arm of a switch expression over an error union that can match more than one case (<c>_</c>, <c>var x</c>,
/// <c>DomainError e</c>, <c>{ }</c>, <c>not X</c>). MOD0104: a switch statement over an error union.
/// CS8509 checks exhaustiveness only for switch expressions without such arms. Exempt: a catch-all arm that only calls
/// <c>IProblemFactory.From</c> or <c>MessageOutcome.From</c>, which map every error by its kind (the override pattern).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ErrorUnionSwitchAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.CatchAllErrorArm, Descriptors.ErrorUnionSwitchStatement);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var symbols = ResultSymbols.Create(start.Compilation);
            if (symbols.DomainError is null)
                return;

            start.RegisterOperationAction(c => AnalyzeExpression(c, symbols), OperationKind.SwitchExpression);
            start.RegisterOperationAction(c => AnalyzeStatement(c, symbols), OperationKind.Switch);
        });
    }

    private static void AnalyzeExpression(OperationAnalysisContext context, ResultSymbols symbols)
    {
        var switchExpression = (ISwitchExpressionOperation)context.Operation;
        if (ErrorUnionOf(switchExpression.Value, symbols) is not { } union)
            return;

        foreach (var arm in switchExpression.Arms)
        {
            if (IsCatchAll(arm.Pattern, union) && !MapsByKind(arm.Value, symbols))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.CatchAllErrorArm, arm.Pattern.Syntax.GetLocation(), arm.Pattern.Syntax.ToString(), Display(union)));
            }
        }
    }

    private static void AnalyzeStatement(OperationAnalysisContext context, ResultSymbols symbols)
    {
        var switchStatement = (ISwitchOperation)context.Operation;
        if (ErrorUnionOf(switchStatement.Value, symbols) is not { } union)
            return;

        var location = switchStatement.Syntax is SwitchStatementSyntax syntax
            ? syntax.SwitchKeyword.GetLocation()
            : switchStatement.Syntax.GetLocation();
        context.ReportDiagnostic(Diagnostic.Create(Descriptors.ErrorUnionSwitchStatement, location, Display(union)));
    }

    private static bool MapsByKind(IOperation value, ResultSymbols symbols)
    {
        while (value is IConversionOperation conversion)
            value = conversion.Operand;

        return value is IInvocationOperation invocation && symbols.IsErrorKindMapper(invocation.TargetMethod);
    }

    private static ITypeSymbol? ErrorUnionOf(IOperation value, ResultSymbols symbols)
    {
        if (value is IConversionOperation { IsImplicit: true } conversion)
            value = conversion.Operand;
        var type = value.Type is null ? null : ResultSymbols.UnwrapNullable(value.Type);
        return symbols.IsErrorUnion(type) ? type : null;
    }

    private static bool IsCatchAll(IPatternOperation pattern, ITypeSymbol union) => pattern switch
    {
        IDiscardPatternOperation or INegatedPatternOperation => true,
        IDeclarationPatternOperation { MatchesNull: true } => true,
        IBinaryPatternOperation { OperatorKind: BinaryOperatorKind.Or } or =>
            IsCatchAll(or.LeftPattern, union) || IsCatchAll(or.RightPattern, union),
        IBinaryPatternOperation and => IsCatchAll(and.LeftPattern, union) && IsCatchAll(and.RightPattern, union),
        IConstantPatternOperation => false,
        _ => !NarrowsToOneCase(pattern.NarrowedType, union),
    };

    private static bool NarrowsToOneCase(ITypeSymbol narrowed, ITypeSymbol union)
    {
        foreach (var caseType in union.UnionCaseTypes)
        {
            for (ITypeSymbol? current = narrowed; current is not null; current = current.BaseType)
            {
                if (SymbolEqualityComparer.Default.Equals(current, caseType))
                    return true;
            }
        }

        return false;
    }

    private static string Display(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
}
