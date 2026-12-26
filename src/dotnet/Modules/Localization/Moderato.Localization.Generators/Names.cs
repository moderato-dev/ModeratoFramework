using System.Text;
using Microsoft.CodeAnalysis.CSharp;

namespace Moderato.Localization.Generators;

internal static class Names
{
    private static readonly HashSet<string> LayerSegments =
        new(["Domain", "Contracts", "Application", "Infrastructure", "Api", "Host"], StringComparer.Ordinal);

    public static (string Namespace, string ClassName) ForAssembly(string assemblyName)
    {
        var segments = assemblyName.Split('.');
        var layer = Array.FindIndex(segments, segment => LayerSegments.Contains(segment));
        var module = layer > 0 ? segments[layer - 1] : segments[segments.Length - 1];
        return (string.Join(".", segments.Select(NamespaceSegment)), Identifier(module + "Messages"));
    }

    public static IReadOnlyList<(string Identifier, string Key)> KeyIdentifiers(IEnumerable<string> keys)
    {
        var used = new HashSet<string>(StringComparer.Ordinal) { "Keys" };
        var result = new List<(string, string)>();
        foreach (var key in keys.OrderBy(key => key, StringComparer.Ordinal))
        {
            var baseName = Identifier(PascalCase(key));
            if (baseName == "Keys")
            {
                baseName = "Keys_";
            }

            var name = baseName;
            for (var suffix = 2; !used.Add(name); suffix++)
            {
                name = $"{baseName}_{suffix}";
            }

            result.Add((name, key));
        }

        return result;
    }

    private static string PascalCase(string key)
    {
        var builder = new StringBuilder(key.Length);
        var isWordStart = true;
        foreach (var character in key)
        {
            if (!char.IsLetterOrDigit(character))
            {
                isWordStart = true;
                continue;
            }

            _ = builder.Append(isWordStart ? char.ToUpperInvariant(character) : character);
            isWordStart = false;
        }

        return builder.ToString();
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
