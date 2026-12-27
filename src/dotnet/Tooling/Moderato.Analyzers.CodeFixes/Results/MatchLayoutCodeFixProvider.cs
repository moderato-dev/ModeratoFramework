using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Moderato.Analyzers.CodeFixes.Layout;

namespace Moderato.Analyzers.CodeFixes.Results;

/// <summary>
/// MOD0108 fix: <c>Match(</c>, <c>success: …,</c> and <c>failure: …</c> on their own lines, then <c>)</c>.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MatchLayoutCodeFixProvider))]
public sealed class MatchLayoutCodeFixProvider : CodeFixProvider
{
    private const string EquivalenceKey = "Moderato.MatchLayout";

    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(
        DiagnosticIds.MatchLayout);

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root?.FindNode(
            context.Span,
            getInnermostNodeForTie: true).FirstAncestorOrSelf<InvocationExpressionSyntax>() is not
            { ArgumentList: { Arguments.Count: 2 } arguments }
            || LayoutText.HasComments(arguments, arguments.Span))
        {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                "Name the arguments and put each on its own line",
                cancellationToken => FixAsync(context.Document, arguments, cancellationToken),
                EquivalenceKey),
            context.Diagnostics);
    }

    private static async Task<Document> FixAsync(
        Document document,
        ArgumentListSyntax arguments,
        CancellationToken cancellationToken)
    {
        var text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        var success = Find(arguments, "success", 0);
        var failure = Find(arguments, "failure", 1);
        var layout = new LayoutText(text, arguments.OpenParenToken);
        layout.Append("(").Line()
            .Item(layout.Nested, "success: ", success.Expression).Append(",").Line()
            .Item(layout.Nested, "failure: ", failure.Expression).Line()
            .Append(layout.Indent).Append(")");
        return document.WithText(text.WithChanges(new TextChange(arguments.Span, layout.ToString())));
    }

    private static ArgumentSyntax Find(ArgumentListSyntax arguments, string name, int position) =>
        arguments.Arguments.FirstOrDefault(argument => argument.NameColon?.Name.Identifier.ValueText == name)
        ?? arguments.Arguments.First(
            argument => argument.NameColon is null && arguments.Arguments.IndexOf(argument) == position);
}
