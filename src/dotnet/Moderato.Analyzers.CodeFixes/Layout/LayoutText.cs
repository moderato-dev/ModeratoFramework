using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Moderato.Analyzers.CodeFixes.Layout;

/// <summary>
/// Builds the replacement text of a layout fix: one item per line, indented one level below the opening line.
/// </summary>
internal sealed class LayoutText
{
    private const string Level = "    ";

    private readonly SourceText _text;
    private readonly StringBuilder _builder = new();

    public LayoutText(SourceText text, SyntaxToken openingToken)
    {
        _text = text;
        NewLine = text.ToString().Contains("\r\n") ? "\r\n" : "\n";
        Indent = IndentOf(text, openingToken.SpanStart);
    }

    public string NewLine { get; }

    public string Indent { get; }

    public static bool HasComments(SyntaxNode node, TextSpan span) =>
        node.DescendantTrivia(span).Any(trivia =>
            trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)
            || trivia.IsDirective || trivia.IsKind(SyntaxKind.DisabledTextTrivia));

    public LayoutText Append(string value)
    {
        _builder.Append(value);
        return this;
    }

    public LayoutText Line() => Append(NewLine);

    /// <summary>
    /// Appends <paramref name="node"/> at <paramref name="indent"/>; its further lines move by the same amount.
    /// </summary>
    public LayoutText Item(string indent, string prefix, SyntaxNode node)
    {
        var shift = indent.Length - IndentOf(_text, node.SpanStart).Length;
        var lines = node.ToString().Split('\n');
        _builder.Append(indent).Append(prefix).Append(lines[0].TrimEnd('\r'));
        for (var i = 1; i < lines.Length; i++)
            _builder.Append(NewLine).Append(Shift(lines[i].TrimEnd('\r'), shift));

        return this;
    }

    public string Nested => Indent + Level;

    public override string ToString() => _builder.ToString();

    private static string Shift(string line, int shift)
    {
        if (shift >= 0)
            return new string(' ', shift) + line;

        var removable = 0;
        while (removable < -shift && removable < line.Length && line[removable] == ' ')
            removable++;

        return line.Substring(removable);
    }

    private static string IndentOf(SourceText text, int position)
    {
        var line = text.Lines.GetLineFromPosition(position);
        var end = line.Start;
        while (end < line.End && text[end] is ' ' or '\t')
            end++;

        return text.ToString(TextSpan.FromBounds(line.Start, end));
    }
}
