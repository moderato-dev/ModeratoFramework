using System.Text;
using Microsoft.CodeAnalysis.CSharp;

namespace Moderato.Localization.Generators;

/// <summary>
/// Names of the generated code. The class is named like the ID catalog of Moderato.StronglyTypedValues.Generators:
/// namespace = assembly name; class = module + <c>Messages</c>, where module is the segment before the first layer
/// segment, otherwise the last segment. <c>Banking.Domain.Shared</c> becomes
/// <c>Banking.Domain.Shared.BankingMessages</c>.
/// </summary>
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

    /// <summary>
    /// Key constant names: PascalCase of the key's words (<c>accounts.max-reached</c> → <c>AccountsMaxReached</c>);
    /// collisions get <c>_2</c>, <c>_3</c>… in ordinal key order.
    /// </summary>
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
