using System.Text.RegularExpressions;

namespace Moderato.Modularity;

/// <summary>
/// The rule for <see cref="IModule.Name"/>: camelCase, ASCII letters and digits, starting with a lowercase letter.
/// </summary>
public static partial class ModuleName
{
    /// <summary>The pattern a module name matches.</summary>
    public const string Pattern = "^[a-z][a-zA-Z0-9]*$";

    /// <summary>Checks a module name.</summary>
    /// <param name="name">The name to check.</param>
    /// <returns><see langword="true"/> when <paramref name="name"/> is a valid module name.</returns>
    public static bool IsValid(string? name) => name is not null && PatternRegex().IsMatch(name);

    // \z instead of $: $ also matches before a trailing newline.
    [GeneratedRegex(@"^[a-z][a-zA-Z0-9]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex PatternRegex();
}
