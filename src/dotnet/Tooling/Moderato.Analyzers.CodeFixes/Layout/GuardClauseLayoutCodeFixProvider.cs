using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Moderato.Analyzers.CodeFixes.Layout;

/// <summary>MOD0902 fix: a blank line after the guard clause.</summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(GuardClauseLayoutCodeFixProvider))]
public sealed class GuardClauseLayoutCodeFixProvider : CodeFixProvider
{
    private const string EquivalenceKey = "Moderato.GuardClauseLayout";

    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(
        DiagnosticIds.GuardClauseLayout);

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root?.FindNode(
            context.Span,
            getInnermostNodeForTie: true).FirstAncestorOrSelf<StatementSyntax>() is not { } statement)
            return;

        context.RegisterCodeFix(
            CodeAction.Create(
                "Add a blank line after the guard clause",
                cancellationToken => FixAsync(context.Document, root, statement, cancellationToken),
                EquivalenceKey),
            context.Diagnostics);
    }

    private static async Task<Document> FixAsync(
        Document document,
        SyntaxNode root,
        StatementSyntax statement,
        CancellationToken cancellationToken)
    {
        var text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        var newLine = text.ToString().Contains("\r\n") ? SyntaxFactory.CarriageReturnLineFeed : SyntaxFactory.LineFeed;
        var fixedStatement = statement.WithLeadingTrivia(statement.GetLeadingTrivia().Insert(0, newLine));
        return document.WithSyntaxRoot(root.ReplaceNode(statement, fixedStatement));
    }
}
