using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Moderato.Analyzers.Layout;

/// <summary>
/// MOD0902: a guard clause (an <c>if</c> without <c>else</c> whose statement is a <c>return</c>, <c>throw</c>,
/// <c>break</c>, <c>continue</c> or <c>yield break</c>) is followed by a blank line before the next statement.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class GuardClauseLayoutAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.GuardClauseLayout);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.Block, SyntaxKind.SwitchSection);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var statements = context.Node switch
        {
            BlockSyntax block => block.Statements,
            SwitchSectionSyntax section => section.Statements,
            _ => default,
        };

        for (var i = 0; i + 1 < statements.Count; i++)
        {
            if (IsGuard(statements[i]) && !StartsAfterBlankLine(statements[i + 1]))
                context.ReportDiagnostic(
                    Diagnostic.Create(Descriptors.GuardClauseLayout, statements[i + 1].GetLocation()));
        }
    }

    private static bool IsGuard(StatementSyntax statement) =>
        statement is IfStatementSyntax { Else: null } guard
        && guard.Statement.Kind() is SyntaxKind.ReturnStatement or SyntaxKind.ThrowStatement
        or SyntaxKind.BreakStatement
            or SyntaxKind.ContinueStatement or SyntaxKind.YieldBreakStatement;

    private static bool StartsAfterBlankLine(StatementSyntax statement)
    {
        foreach (var trivia in statement.GetLeadingTrivia())
        {
            if (trivia.IsKind(SyntaxKind.EndOfLineTrivia))
                return true;

            if (!trivia.IsKind(SyntaxKind.WhitespaceTrivia))
                return false;
        }

        return false;
    }
}
