using System.Text.RegularExpressions;
using Moderato.StronglyTypedValues;

namespace Moderato.Units.Primitives;

/// <summary>The readable name of a unit in URLs (<c>core</c>): lowercase ASCII letters, digits and inner hyphens, 1 to
/// 63 characters, as a tenant slug. It can change, so rows, links and messages hold the <see cref="UnitId"/>.</summary>
[ValueObject<string>]
public readonly partial record struct UnitSlug
{
    /// <summary>The pattern a slug matches.</summary>
    public const string Pattern = "^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$";

    private static InvalidUnitSlugError? Validate(string value) =>
        PatternRegex().IsMatch(value) ? null : new InvalidUnitSlugError();

    // \z instead of $: $ also matches before a trailing newline. Pattern keeps $ for data annotations and OpenAPI.
    [GeneratedRegex(@"^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\z", RegexOptions.CultureInvariant)]
    private static partial Regex PatternRegex();
}
