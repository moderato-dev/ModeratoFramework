using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Moderato.Analyzers.CodeFixes.Results;

/// <summary>
/// MOD0110 fix: <c>(MyUnion)new MyError()</c> → <c>new MyError()</c>, <c>(MyUnion)saved.Error</c> →
/// <c>saved.Failure</c>.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ReturnedErrorCodeFixProvider))]
public sealed class ReturnedErrorCodeFixProvider : CodeFixProvider
{
    private const string EquivalenceKey = "Moderato.ReturnedError";

    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(
        DiagnosticIds.LongErrorReturn);

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root?.FindNode(context.Span, getInnermostNodeForTie: true) is not ExpressionSyntax expression)
            return;

        context.RegisterCodeFix(
            CodeAction.Create(
                "Return the error without a cast",
                _ => Task.FromResult(
                    context.Document.WithSyntaxRoot(root.ReplaceNode(expression, ShortForm(expression)))),
                EquivalenceKey),
            context.Diagnostics);
    }

    private static ExpressionSyntax ShortForm(ExpressionSyntax expression)
    {
        var error = expression is CastExpressionSyntax cast ? cast.Expression : expression;
        if (error is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Error" } member)
            error = member.WithName(SyntaxFactory.IdentifierName("Failure"));

        return error.WithTriviaFrom(expression);
    }
}
