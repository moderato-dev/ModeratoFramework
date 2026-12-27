using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Moderato.Analyzers.Results;

/// <summary>
/// MOD0109: an error, or the <c>Failure</c> of another result, that becomes a <c>Result</c> whose error type does not
/// list it. It compiles and throws when it runs. MOD0110: the long form, a cast to the union or <c>Error</c> of the
/// other result, where the error itself or <c>Failure</c> is enough.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ReturnedErrorAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.UnlistedError, Descriptors.LongErrorReturn);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            if (CompilationKinds.IsResultsPackage(start.Compilation))
                return;

            var symbols = ResultSymbols.Create(start.Compilation);
            if (symbols.DomainError is null || symbols.Failure is null)
                return;

            start.RegisterOperationAction(c => Analyze(c, symbols), OperationKind.Conversion);
        });
    }

    private static void Analyze(OperationAnalysisContext context, ResultSymbols symbols)
    {
        var conversion = (IConversionOperation)context.Operation;
        if (conversion.OperatorMethod is not { Parameters.Length: 1 } method || !symbols.IsResult(method.ContainingType))
            return;

        var target = ErrorTypeOf(method.ContainingType);
        var from = method.OriginalDefinition.Parameters[0].Type;
        if (symbols.IsDomainError(from) || symbols.IsFailure(from))
        {
            foreach (var value in Branches(conversion.Operand))
                ReportUnlisted(context, symbols, value, target);
        }
        else if (SymbolEqualityComparer.Default.Equals(from, ErrorTypeOf(method.ContainingType.OriginalDefinition)))
        {
            foreach (var value in Branches(conversion.Operand))
                ReportLongForm(context, symbols, value, target);
        }
    }

    private static void ReportUnlisted(
        OperationAnalysisContext context,
        ResultSymbols symbols,
        IOperation value,
        ITypeSymbol target)
    {
        if (value.Type is null)
            return;

        var source = SourceOfFailure(value, symbols) ?? value.Type;
        var unlisted = Unlisted(source, target);
        if (unlisted.Count == 0)
            return;

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.UnlistedError,
            value.Syntax.GetLocation(),
            string.Join(", ", unlisted.Select(Display)),
            Display(target)));
    }

    private static void ReportLongForm(
        OperationAnalysisContext context,
        ResultSymbols symbols,
        IOperation value,
        ITypeSymbol target)
    {
        var error = value is IConversionOperation { IsImplicit: false } cast ? cast.Operand : value;
        if (error.Type is null || Unlisted(error.Type, target).Count > 0)
            return;

        if (IsErrorOfResult(error, symbols))
            Report("'Failure' of the result, not its 'Error'");
        else if (!ReferenceEquals(error, value) && value.Syntax is CastExpressionSyntax
            && symbols.DerivesFromDomainError(error.Type))
            Report("the error itself, without a cast");

        void Report(string shortForm) => context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LongErrorReturn,
            value.Syntax.GetLocation(),
            shortForm));
    }

    // The values that can come out of ?:, ?? and a switch expression, without the upcast that hides their type.
    private static IEnumerable<IOperation> Branches(IOperation value) => value switch
    {
        IConditionalOperation { WhenFalse: { } whenFalse } conditional =>
            Branches(conditional.WhenTrue).Concat(Branches(whenFalse)),
        ICoalesceOperation coalesce => Branches(coalesce.Value).Concat(Branches(coalesce.WhenNull)),
        ISwitchExpressionOperation switched => switched.Arms.SelectMany(arm => Branches(arm.Value)),
        IConversionOperation { OperatorMethod: null, Type: { } type, Operand: { Type: { } operandType } operand }
            when !type.IsUnion && Fits(operandType, type) => Branches(operand),
        IThrowOperation or IConversionOperation { Operand: IThrowOperation } => [],
        _ => [value],
    };

    private static ITypeSymbol? SourceOfFailure(IOperation value, ResultSymbols symbols) =>
        value is IPropertyReferenceOperation { Property.Name: ResultTypeNames.FailureProperty } property
        && symbols.IsResult(property.Property.ContainingType)
            ? ErrorTypeOf(property.Property.ContainingType)
            : null;

    private static bool IsErrorOfResult(IOperation value, ResultSymbols symbols) =>
        value is IPropertyReferenceOperation { Property.Name: ResultTypeNames.Error } property
        && symbols.IsResult(property.Property.ContainingType);

    private static List<ITypeSymbol> Unlisted(ITypeSymbol error, ITypeSymbol target)
    {
        if (Fits(error, target))
            return [];

        return error.IsUnion ? [.. error.UnionCaseTypes.SelectMany(type => Unlisted(type, target))] : [error];
    }

    private static bool Fits(ITypeSymbol error, ITypeSymbol target)
    {
        if (SymbolEqualityComparer.Default.Equals(error, target))
            return true;

        if (target.IsUnion)
            return target.UnionCaseTypes.Any(type => Fits(error, type));

        if (error is ITypeParameterSymbol parameter)
            return parameter.ConstraintTypes.Any(type => Fits(type, target));

        return error.BaseType is { } baseType && Fits(baseType, target);
    }

    private static ITypeSymbol ErrorTypeOf(INamedTypeSymbol result) =>
        result.TypeArguments[result.TypeArguments.Length - 1];

    private static string Display(ITypeSymbol type) =>
        type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
}
