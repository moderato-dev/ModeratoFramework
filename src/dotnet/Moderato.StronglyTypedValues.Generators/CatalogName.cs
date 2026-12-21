using System.Text;
using Microsoft.CodeAnalysis.CSharp;

namespace Moderato.StronglyTypedValues.Generators;

/// <summary>
/// Names the catalog after the assembly: namespace = assembly name; class = module + <c>StronglyTypedValues</c>, where
/// module is the segment before the first layer segment, otherwise the last segment.
/// <c>Banking.Domain.Shared</c> becomes <c>Banking.Domain.Shared.BankingStronglyTypedValues</c>.
/// </summary>
internal static class CatalogName
{
    private static readonly HashSet<string> LayerSegments = new(
        ["Domain", "Contracts", "Application", "Infrastructure", "Api", "Host", "Primitives"],
        StringComparer.Ordinal);

    public static (string Namespace, string ClassName) For(string assemblyName)
    {
        var segments = assemblyName.Split('.');
        var layer = Array.FindIndex(segments, segment => LayerSegments.Contains(segment));
        var module = layer > 0 ? segments[layer - 1] : segments[segments.Length - 1];
        return (string.Join(".", segments.Select(NamespaceSegment)), Identifier(module + "StronglyTypedValues"));
    }

    private static string NamespaceSegment(string segment)
    {
        var identifier = Identifier(segment);
        return SyntaxFacts.GetKeywordKind(identifier) == SyntaxKind.None ? identifier : "@" + identifier;
    }

    private static string Identifier(string text)
    {
        var builder = new StringBuilder(text.Length + 1);
        foreach (var character in text)
        {
            _ = builder.Append(char.IsLetterOrDigit(character) || character == '_' ? character : '_');
        }

        if (builder.Length == 0 || char.IsDigit(builder[0]))
        {
            _ = builder.Insert(0, '_');
        }

        return builder.ToString();
    }
}
