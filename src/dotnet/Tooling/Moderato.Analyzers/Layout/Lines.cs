using Microsoft.CodeAnalysis;

namespace Moderato.Analyzers.Layout;

internal static class Lines
{
    public static bool StartsLine(SyntaxToken token)
    {
        var previous = token.GetPreviousToken();
        return previous.RawKind == 0 || Line(previous, atEnd: true) < Line(token, atEnd: false);
    }

    public static bool OnSameLine(SyntaxToken first, SyntaxToken second) =>
        Line(first, atEnd: true) == Line(second, atEnd: false);

    private static int Line(SyntaxToken token, bool atEnd)
    {
        var span = token.GetLocation().GetLineSpan();
        return atEnd ? span.EndLinePosition.Line : span.StartLinePosition.Line;
    }
}
