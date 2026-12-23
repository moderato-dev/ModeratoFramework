using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Moderato.Analyzers.Architecture;

namespace Moderato.Analyzers.Layout;

/// <summary>
/// MOD0904: a comment of more than two lines. MOD0905: an XML doc outside the API contract
/// (<c>&lt;M&gt;.Application.Contracts</c> and the enums of <c>&lt;M&gt;.Domain.Shared</c>). Not in the framework's own
/// packages (<c>Moderato.*</c>): they document a public API.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CommentAnalyzer : DiagnosticAnalyzer
{
    private const int MaximumLines = 2;
    private const string WireUpNote = "// Wire-up, then delete this comment";
    private static readonly string[] RegionMarkers = ["// <snippet:", "// </snippet:"];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.CommentLength, Descriptors.XmlDocLocation);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var name = start.Compilation.AssemblyName;
            if (name is null || name == "Moderato" || name.StartsWith("Moderato.", StringComparison.Ordinal))
                return;

            var layer = ModuleAssembly.TryParse(name)?.Layer;
            start.RegisterSyntaxTreeAction(tree => Analyze(tree, layer));
        });
    }

    private static void Analyze(SyntaxTreeAnalysisContext context, ModuleLayer? layer)
    {
        var root = context.Tree.GetRoot(context.CancellationToken);
        var text = context.Tree.GetText(context.CancellationToken);
        var comment = new Block();
        var xmlDoc = new Block();
        foreach (var trivia in root.DescendantTrivia())
        {
            if (IsXmlDoc(trivia))
            {
                if (IsXmlDocAllowed(trivia, layer))
                    continue;

                var span = Trimmed(text, trivia.FullSpan);
                if (!xmlDoc.TryExtend(text, span))
                {
                    Report(context, Descriptors.XmlDocLocation, xmlDoc);
                    xmlDoc.Start(span);
                }
            }
            else if (trivia.IsKind(SyntaxKind.MultiLineCommentTrivia))
            {
                var block = new Block();
                block.Start(trivia.Span);
                ReportLong(context, text, block);
            }
            else if (trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) && StartsLine(text, trivia.SpanStart))
            {
                if (IsRegionMarker(trivia) || !comment.TryExtend(text, trivia.Span))
                {
                    ReportLong(context, text, comment);
                    comment = new Block();
                    if (!IsRegionMarker(trivia))
                        comment.Start(trivia.Span);
                }
            }
        }

        ReportLong(context, text, comment);
        Report(context, Descriptors.XmlDocLocation, xmlDoc);
    }

    // Without a documentation file the compiler parses `///` as an ordinary comment.
    private static bool IsXmlDoc(SyntaxTrivia trivia)
    {
        if (trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
            || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia))
            return true;

        if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia))
            return false;

        var text = trivia.ToString();
        return text.StartsWith("///", StringComparison.Ordinal)
            && !text.StartsWith("////", StringComparison.Ordinal);
    }

    private static bool IsXmlDocAllowed(SyntaxTrivia trivia, ModuleLayer? layer) =>
        layer == ModuleLayer.ApplicationContracts
        || (layer == ModuleLayer.DomainShared
            && trivia.Token.Parent?.AncestorsAndSelf().OfType<EnumDeclarationSyntax>().Any() == true);

    private static bool IsRegionMarker(SyntaxTrivia trivia)
    {
        var text = trivia.ToString();
        return Array.Exists(RegionMarkers, marker => text.StartsWith(marker, StringComparison.Ordinal));
    }

    private static bool StartsLine(SourceText text, int position)
    {
        var line = text.Lines.GetLineFromPosition(position);
        return string.IsNullOrWhiteSpace(text.ToString(TextSpan.FromBounds(line.Start, position)));
    }

    private static TextSpan Trimmed(SourceText text, TextSpan span)
    {
        var end = span.End;
        while (end > span.Start && char.IsWhiteSpace(text[end - 1]))
            end--;

        return TextSpan.FromBounds(span.Start, end);
    }

    private static void ReportLong(SyntaxTreeAnalysisContext context, SourceText text, Block block)
    {
        if (block.Span is not { } span)
            return;

        var lines = LineOf(text, span.End) - LineOf(text, span.Start) + 1;
        if (lines <= MaximumLines || text.ToString(span).StartsWith(WireUpNote, StringComparison.Ordinal))
            return;

        Report(context, Descriptors.CommentLength, block, lines, MaximumLines);
    }

    private static void Report(
        SyntaxTreeAnalysisContext context,
        DiagnosticDescriptor rule,
        Block block,
        params object[] arguments)
    {
        if (block.Span is { } span)
            context.ReportDiagnostic(Diagnostic.Create(rule, Location.Create(context.Tree, span), arguments));
    }

    private static int LineOf(SourceText text, int position) => text.Lines.GetLineFromPosition(position).LineNumber;

    /// <summary>Comments on consecutive lines, read as one.</summary>
    private sealed class Block
    {
        public TextSpan? Span { get; private set; }

        public void Start(TextSpan span) => Span = span;

        public bool TryExtend(SourceText text, TextSpan next)
        {
            if (Span is not { } span || LineOf(text, next.Start) != LineOf(text, span.End) + 1)
                return false;

            Span = TextSpan.FromBounds(span.Start, next.End);
            return true;
        }
    }
}
