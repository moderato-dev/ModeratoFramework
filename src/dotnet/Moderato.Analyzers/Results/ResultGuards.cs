using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Moderato.Analyzers.Results;

/// <summary>
/// Syntactic flow check for MOD0102: is <c>x.Value</c> dominated by a success check of the same <c>x</c>?
/// Recognised: guard clauses (<c>if (x.IsFailure) return/throw/break/continue;</c>) before the read in any enclosing
/// block, <c>if (x.IsSuccess)</c> / <c>else</c> of <c>if (x.IsFailure)</c>, ternaries, <c>&amp;&amp;</c> and <c>||</c>,
/// <c>while (x.IsSuccess)</c>, <c>x is { IsSuccess: true }</c>, comparisons with <c>true</c>/<c>false</c>, and the
/// success lambda of <c>x.Match</c>. Not tracked (so reported): checks stored in a bool local, assertions, switches on
/// <c>IsSuccess</c>. Not tracked (so silently accepted): reassignment of <c>x</c> between check and read.
/// </summary>
internal sealed class ResultGuards
{
    private readonly ExpressionSyntax _receiver;
    private readonly SemanticModel _model;
    private readonly ResultSymbols _symbols;
    private readonly CancellationToken _cancellationToken;

    private ResultGuards(
        ExpressionSyntax receiver,
        SemanticModel model,
        ResultSymbols symbols,
        CancellationToken cancellationToken)
    {
        _receiver = receiver;
        _model = model;
        _symbols = symbols;
        _cancellationToken = cancellationToken;
    }

    public static bool IsGuarded(
        MemberAccessExpressionSyntax access,
        SemanticModel model,
        ResultSymbols symbols,
        CancellationToken cancellationToken)
    {
        var guards = new ResultGuards(Strip(access.Expression), model, symbols, cancellationToken);
        return guards.IsStable(guards._receiver) && guards.IsDominated(access);
    }

    private bool IsDominated(SyntaxNode access)
    {
        var node = access;
        for (var parent = node.Parent; parent is not null; node = parent, parent = parent.Parent)
        {
            if (IsGuardedBy(parent, node))
                return true;

            if (parent is MemberDeclarationSyntax and not GlobalStatementSyntax)
                return false;
        }

        return false;
    }

    private bool IsGuardedBy(SyntaxNode parent, SyntaxNode child) => parent switch
    {
        IfStatementSyntax statement => child == statement.Statement && WhenSucceeds(statement.Condition, isTrue: true),
        ElseClauseSyntax { Parent: IfStatementSyntax statement } => WhenSucceeds(statement.Condition, isTrue: false),
        ConditionalExpressionSyntax conditional =>
            (child == conditional.WhenTrue && WhenSucceeds(conditional.Condition, isTrue: true))
            || (child == conditional.WhenFalse && WhenSucceeds(conditional.Condition, isTrue: false)),
        BinaryExpressionSyntax binary when child == binary.Right =>
            (binary.IsKind(SyntaxKind.LogicalAndExpression) && WhenSucceeds(binary.Left, isTrue: true))
            || (binary.IsKind(SyntaxKind.LogicalOrExpression) && WhenSucceeds(binary.Left, isTrue: false)),
        WhileStatementSyntax loop => child == loop.Statement && WhenSucceeds(loop.Condition, isTrue: true),
        BlockSyntax block when child is StatementSyntax statement => IsGuardedByPreceding(block.Statements, statement),
        SwitchSectionSyntax section when child is StatementSyntax statement => IsGuardedByPreceding(
            section.Statements,
            statement),
        ArgumentListSyntax arguments when child is ArgumentSyntax argument => IsSuccessBranchOfMatch(
            arguments,
            argument),
        _ => false,
    };

    private bool IsGuardedByPreceding(SyntaxList<StatementSyntax> statements, StatementSyntax current)
    {
        for (var index = statements.IndexOf(current) - 1; index >= 0; index--)
        {
            if (statements[index] is IfStatementSyntax guard && EnsuresSuccessAfter(guard))
                return true;
        }

        return false;
    }

    private bool EnsuresSuccessAfter(IfStatementSyntax statement)
    {
        var isThenExiting = Exits(statement.Statement);
        var isElseExiting = statement.Else is not null && Exits(statement.Else.Statement);
        if (isThenExiting && !isElseExiting)
            return WhenSucceeds(statement.Condition, isTrue: false);

        if (isElseExiting && !isThenExiting)
            return WhenSucceeds(statement.Condition, isTrue: true);

        return false;
    }

    private static bool Exits(StatementSyntax statement) => statement switch
    {
        ReturnStatementSyntax or ThrowStatementSyntax or BreakStatementSyntax or ContinueStatementSyntax
            or GotoStatementSyntax => true,
        YieldStatementSyntax yield => yield.IsKind(SyntaxKind.YieldBreakStatement),
        BlockSyntax block => block.Statements.Count > 0 && Exits(block.Statements[block.Statements.Count - 1]),
        IfStatementSyntax { Else: not null } branch => Exits(branch.Statement) && Exits(branch.Else.Statement),
        _ => false,
    };

    private bool IsSuccessBranchOfMatch(ArgumentListSyntax arguments, ArgumentSyntax argument) =>
        arguments.Arguments.Count > 0
        && arguments.Arguments[0] == argument
        && arguments.Parent is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member }
        && member.Name.Identifier.ValueText == ResultTypeNames.Match
        && IsSameTarget(member.Expression, _receiver);

    /// <summary>
    /// When <paramref name="condition"/> evaluates to <paramref name="isTrue"/>, the receiver is a success.
    /// </summary>
    private bool WhenSucceeds(ExpressionSyntax condition, bool isTrue)
    {
        switch (condition)
        {
            case ParenthesizedExpressionSyntax parenthesized:
                return WhenSucceeds(parenthesized.Expression, isTrue);
            case PrefixUnaryExpressionSyntax unary when unary.IsKind(SyntaxKind.LogicalNotExpression):
                return WhenSucceeds(unary.Operand, !isTrue);
            case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.LogicalAndExpression):
                return isTrue
                    ? WhenSucceeds(binary.Left, isTrue: true) || WhenSucceeds(binary.Right, isTrue: true)
                    : WhenSucceeds(binary.Left, isTrue: false) && WhenSucceeds(binary.Right, isTrue: false);
            case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.LogicalOrExpression):
                return isTrue
                    ? WhenSucceeds(binary.Left, isTrue: true) && WhenSucceeds(binary.Right, isTrue: true)
                    : WhenSucceeds(binary.Left, isTrue: false) || WhenSucceeds(binary.Right, isTrue: false);
            case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.EqualsExpression) || binary.IsKind(
                SyntaxKind.NotEqualsExpression):
                return WhenComparisonSucceeds(binary, isTrue);
            case IsPatternExpressionSyntax pattern:
                return WhenPatternSucceeds(pattern, isTrue);
            case MemberAccessExpressionSyntax member:
                return IsState(member, ResultTypeNames.IsSuccess) ? isTrue
                    : IsState(member, ResultTypeNames.IsFailure) && !isTrue;
            default:
                return false;
        }
    }

    private bool WhenComparisonSucceeds(BinaryExpressionSyntax binary, bool isTrue)
    {
        var isEquals = binary.IsKind(SyntaxKind.EqualsExpression);
        if (BoolLiteral(binary.Right) is { } right)
            return WhenSucceeds(binary.Left, isTrue == (isEquals == right));

        if (BoolLiteral(binary.Left) is { } left)
            return WhenSucceeds(binary.Right, isTrue == (isEquals == left));

        return false;
    }

    private bool WhenPatternSucceeds(IsPatternExpressionSyntax expression, bool isTrue)
    {
        switch (expression.Pattern)
        {
            case ConstantPatternSyntax constant when BoolLiteral(constant.Expression) is { } literal:
                return WhenSucceeds(expression.Expression, isTrue == literal);
            case RecursivePatternSyntax { PropertyPatternClause: { } clause } when isTrue && IsSameTarget(
                expression.Expression,
                _receiver):
                foreach (var subpattern in clause.Subpatterns)
                {
                    if (subpattern is not
                        {
                            NameColon.Name.Identifier.ValueText: { } name,
                            Pattern: ConstantPatternSyntax value
                        }
                        || BoolLiteral(value.Expression) is not { } expected)
                    {
                        continue;
                    }

                    if ((name == ResultTypeNames.IsSuccess && expected)
                        || (name == ResultTypeNames.IsFailure && !expected))
                        return true;
                }

                return false;
            default:
                return false;
        }
    }

    private bool IsState(MemberAccessExpressionSyntax member, string name) =>
        member.Name.Identifier.ValueText == name
        && _model.GetSymbolInfo(member, _cancellationToken).Symbol is IPropertySymbol property
        && _symbols.IsResult(property.ContainingType)
        && IsSameTarget(member.Expression, _receiver);

    /// <summary>A local, parameter, or a field/property chain on <c>this</c>, a local or a parameter.</summary>
    private bool IsStable(ExpressionSyntax expression) => IsSameTarget(expression, expression);

    private bool IsSameTarget(ExpressionSyntax left, ExpressionSyntax right)
    {
        left = Strip(left);
        right = Strip(right);
        var leftSymbol = _model.GetSymbolInfo(left, _cancellationToken).Symbol;
        var rightSymbol = _model.GetSymbolInfo(right, _cancellationToken).Symbol;
        if (leftSymbol is null || !SymbolEqualityComparer.Default.Equals(leftSymbol, rightSymbol))
            return false;

        switch (leftSymbol)
        {
            case ILocalSymbol or IParameterSymbol:
                return true;
            case IFieldSymbol or IPropertySymbol:
                if (leftSymbol.IsStatic)
                    return true;

                var leftInstance = InstanceOf(left);
                var rightInstance = InstanceOf(right);
                if (IsThis(leftInstance) && IsThis(rightInstance))
                    return true;

                return leftInstance is not null && rightInstance is not null && IsSameTarget(
                    leftInstance,
                    rightInstance);
            default:
                return false;
        }
    }

    private static ExpressionSyntax? InstanceOf(ExpressionSyntax expression) =>
        expression is MemberAccessExpressionSyntax member ? member.Expression : null;

    private static bool IsThis(ExpressionSyntax? instance) => instance is null or ThisExpressionSyntax;

    private static ExpressionSyntax Strip(ExpressionSyntax expression)
    {
        while (expression is ParenthesizedExpressionSyntax parenthesized)
            expression = parenthesized.Expression;
        return expression;
    }

    private static bool? BoolLiteral(ExpressionSyntax expression) =>
        expression.IsKind(SyntaxKind.TrueLiteralExpression) ? true
        : expression.IsKind(SyntaxKind.FalseLiteralExpression) ? false
        : null;
}
