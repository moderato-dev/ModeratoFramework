using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Moderato.Analyzers.CodeFixes.Layout;

/// <summary>
/// MOD0901 fix: one parameter per line, <c>)</c> on its own line, then <c>) : First,</c> and one base type per line.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(PrimaryConstructorLayoutCodeFixProvider))]
public sealed class PrimaryConstructorLayoutCodeFixProvider : CodeFixProvider
{
    private const string EquivalenceKey = "Moderato.PrimaryConstructorLayout";

    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(
        DiagnosticIds.PrimaryConstructorLayout);

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root?.FindToken(
            context.Span.Start).Parent is not TypeDeclarationSyntax { ParameterList: { } parameters } type)
            return;

        var end = type.BaseList is { } baseList ? baseList.Types.Last().Span.End : parameters.CloseParenToken.Span.End;
        var span = TextSpan.FromBounds(parameters.OpenParenToken.SpanStart, end);
        if (LayoutText.HasComments(type, span))
            return;

        context.RegisterCodeFix(
            CodeAction.Create(
                "Put each parameter on its own line",
                cancellationToken => FixAsync(context.Document, type, span, cancellationToken),
                EquivalenceKey),
            context.Diagnostics);
    }

    private static async Task<Document> FixAsync(
        Document document,
        TypeDeclarationSyntax type,
        TextSpan span,
        CancellationToken cancellationToken)
    {
        var text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        var parameters = type.ParameterList!;
        var layout = new LayoutText(text, parameters.OpenParenToken);
        layout.Append("(").Line();
        for (var i = 0; i < parameters.Parameters.Count; i++)
        {
            layout.Item(layout.Nested, string.Empty, parameters.Parameters[i]);
            if (i < parameters.Parameters.Count - 1)
                layout.Append(",");

            layout.Line();
        }

        layout.Append(layout.Indent).Append(")");
        if (type.BaseList is { } baseList)
        {
            layout.Append(" : ").Append(baseList.Types[0].ToString());
            for (var i = 1; i < baseList.Types.Count; i++)
                layout.Append(",").Line().Item(layout.Nested, string.Empty, baseList.Types[i]);
        }

        return document.WithText(text.WithChanges(new TextChange(span, layout.ToString())));
    }
}
