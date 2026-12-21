using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Moderato.Analyzers.Layout;

/// <summary>
/// MOD0903: a line is at most <c>max_line_length</c> characters (.editorconfig; default 120, <c>off</c> turns it off).
/// The content lines of a multi-line string are data and not checked.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LineLengthAnalyzer : DiagnosticAnalyzer
{
    private const int DefaultMaximum = 120;
    private const string OptionKey = "max_line_length";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LineLength);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterSyntaxTreeAction(Analyze);
    }

    private static void Analyze(SyntaxTreeAnalysisContext context)
    {
        var maximum = Maximum(context.Options.AnalyzerConfigOptionsProvider.GetOptions(context.Tree));
        if (maximum is null)
            return;

        var max = maximum.Value;

        var text = context.Tree.GetText(context.CancellationToken);
        SyntaxNode? root = null;
        foreach (var line in text.Lines)
        {
            var length = line.End - line.Start;
            if (length <= max)
                continue;

            root ??= context.Tree.GetRoot(context.CancellationToken);
            if (IsStringContent(root, line.Start))
                continue;

            var overflow = Location.Create(context.Tree, TextSpan.FromBounds(line.Start + max, line.End));
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LineLength, overflow, length, max));
        }
    }

    private static int? Maximum(AnalyzerConfigOptions options)
    {
        if (!options.TryGetValue(OptionKey, out var value))
            return DefaultMaximum;

        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var maximum) && maximum > 0
            ? maximum
            : null;
    }

    private static bool IsStringContent(SyntaxNode root, int lineStart) =>
        root.FindToken(lineStart).Parent?.AncestorsAndSelf().Any(node =>
            node is LiteralExpressionSyntax or InterpolatedStringExpressionSyntax && node.SpanStart < lineStart) == true;
}
