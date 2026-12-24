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

    /// <summary>The name in routes, permissions and the API client: <c>hrModule</c> → <c>hr-module</c>,
    /// <c>oAuth2Clients</c> → <c>o-auth-2-clients</c> (a run of digits is a word).</summary>
    /// <param name="name">The module name.</param>
    /// <returns>The name in kebab-case.</returns>
    public static string ToKebabCase(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return string.Concat(WordStart().Replace(name, "-").Select(char.ToLowerInvariant));
    }

    // \z instead of $: $ also matches before a trailing newline.
    [GeneratedRegex(@"^[a-z][a-zA-Z0-9]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex PatternRegex();

    // The kebabCase form of the dotnet new templates and `kebabOf` of @moderato-dev/generators spell it the same.
    [GeneratedRegex(
        "(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])|(?<=[A-Za-z])(?=[0-9])|(?<=[0-9])(?=[A-Za-z])",
        RegexOptions.CultureInvariant)]
    private static partial Regex WordStart();
}
