using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Moderato.Analyzers.DataAccess;

/// <summary>
/// MOD0404: an optional filter on a query without <c>WhereIf</c>: <c>if (…) q = q.Where(…);</c>,
/// <c>… ? q.Where(…) : q</c>, or a condition on the request inside the predicate (<c>x == null || r.X == x</c>). Only
/// where <c>Moderato.EntityFrameworkCore.Querying</c> is referenced.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class OptionalFilterAnalyzer : DiagnosticAnalyzer
{
    private const string WhereIfType = "Moderato.EntityFrameworkCore.Querying.QueryableExtensions";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.OptionalFilter);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var whereIf = start.Compilation.GetTypeByMetadataName(WhereIfType);
            var queryable = start.Compilation.GetTypeByMetadataName("System.Linq.Queryable");
            if (queryable is null
                || whereIf is null
                || SymbolEqualityComparer.Default.Equals(whereIf.ContainingAssembly, start.Compilation.Assembly))
                return;

            start.RegisterOperationAction(operation => Analyze(operation, queryable), OperationKind.Invocation);
        });
    }

    private static void Analyze(OperationAnalysisContext context, INamedTypeSymbol queryable)
    {
        var where = (IInvocationOperation)context.Operation;
        if (where.TargetMethod.Name != "Where"
            || !SymbolEqualityComparer.Default.Equals(where.TargetMethod.ContainingType, queryable)
            || where.Syntax is not InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax access,
            } call
            || IsInExpressionTree(where))
            return;

        if (!IsAddedInIf(call) && !IsAddedInConditional(call) && !HasConditionOnTheRequest(where))
            return;

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.OptionalFilter, access.Name.GetLocation()));
    }

    // A subquery is translated to SQL, where WhereIf does not exist.
    private static bool IsInExpressionTree(IOperation operation)
    {
        for (var parent = operation.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is IAnonymousFunctionOperation { Parent: IConversionOperation or IDelegateCreationOperation } lambda
                && IsExpression(lambda.Parent!.Type))
                return true;
        }

        return false;
    }

    private static bool IsExpression(ITypeSymbol? type) =>
        type is INamedTypeSymbol { Name: "Expression", IsGenericType: true };

    private static bool IsAddedInIf(InvocationExpressionSyntax call)
    {
        var outer = OuterWhere(call);
        if (outer.Parent is not AssignmentExpressionSyntax { Parent: ExpressionStatementSyntax statement } assignment
            || !IsFilterOf(assignment))
            return false;

        var body = statement.Parent is BlockSyntax block ? (StatementSyntax)block : statement;
        return body.Parent is IfStatementSyntax { Else: null, Parent: not ElseClauseSyntax }
            && (body is not BlockSyntax { Statements: var statements } || statements.All(IsFilterStatement));
    }

    private static bool IsFilterStatement(StatementSyntax statement) =>
        statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax assignment }
        && IsFilterOf(assignment);

    private static bool IsFilterOf(AssignmentExpressionSyntax assignment) =>
        assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
        && assignment.Right is InvocationExpressionSyntax filter
        && SyntaxFactory.AreEquivalent(assignment.Left, Source(filter));

    private static bool IsAddedInConditional(InvocationExpressionSyntax call)
    {
        ExpressionSyntax branch = OuterWhere(call);
        while (branch.Parent is ParenthesizedExpressionSyntax parenthesized)
            branch = parenthesized;

        if (branch.Parent is not ConditionalExpressionSyntax conditional || conditional.Condition == branch)
            return false;

        var other = conditional.WhenTrue == branch ? conditional.WhenFalse : conditional.WhenTrue;
        return SyntaxFactory.AreEquivalent(Unwrap(other), Source(call));
    }

    private static InvocationExpressionSyntax OuterWhere(InvocationExpressionSyntax call)
    {
        while (call.Parent is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Where" } access
            && access.Parent is InvocationExpressionSyntax outer)
            call = outer;

        return call;
    }

    private static ExpressionSyntax Source(InvocationExpressionSyntax call)
    {
        ExpressionSyntax source = call;
        while (source is InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Where" } access,
            })
            source = Unwrap(access.Expression);

        return source;
    }

    private static ExpressionSyntax Unwrap(ExpressionSyntax expression) =>
        expression is ParenthesizedExpressionSyntax parenthesized ? Unwrap(parenthesized.Expression) : expression;

    private static bool HasConditionOnTheRequest(IInvocationOperation where)
    {
        var lambda = where.Arguments.Select(argument => argument.Value)
            .SelectMany(value => value.DescendantsAndSelf())
            .OfType<IAnonymousFunctionOperation>()
            .FirstOrDefault(function => function.Syntax.Parent is ArgumentSyntax { Parent.Parent: var parent }
                && parent == where.Syntax);
        if (lambda?.Body.Operations.FirstOrDefault() is not IReturnOperation { ReturnedValue: { } predicate })
            return false;

        return Alternatives(predicate).Any(operand => !ReadsRow(operand, lambda.Symbol));
    }

    private static IEnumerable<IOperation> Alternatives(IOperation predicate)
    {
        if (predicate is not IBinaryOperation
            {
                OperatorKind: BinaryOperatorKind.ConditionalOr or BinaryOperatorKind.ConditionalAnd,
            } binary)
            return [];

        var nested = Alternatives(binary.LeftOperand).Concat(Alternatives(binary.RightOperand));
        return binary.OperatorKind == BinaryOperatorKind.ConditionalOr
            ? nested.Concat([binary.LeftOperand, binary.RightOperand])
            : nested;
    }

    private static bool ReadsRow(IOperation operand, IMethodSymbol lambda) =>
        operand.DescendantsAndSelf().OfType<IParameterReferenceOperation>().Any(
            reference => SymbolEqualityComparer.Default.Equals(reference.Parameter.ContainingSymbol, lambda));
}
